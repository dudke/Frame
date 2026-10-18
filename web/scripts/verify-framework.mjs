// Requires an isolated server; creates an organization and exercises real database and storage paths.
import assert from 'node:assert/strict'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'

const base = process.env.FRAME_TEST_API
if (!base) throw new Error('Set FRAME_TEST_API to an isolated test server. This test writes data.')
const stamp = Date.now().toString(36), password = 'Verify12345!', pause = ms => new Promise(resolve => setTimeout(resolve, ms))
async function request(path, token, method = 'GET', body, status = 200, organization) {
  const response = await fetch(base + '/api' + path, { method, headers: {
    ...(token ? { Authorization: 'Bearer ' + token } : {}),
    ...(organization ? { 'X-Organization-Id': organization } : {}),
    ...(body && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
  }, body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined, signal: AbortSignal.timeout(30000) })
  assert.equal(response.status, status, path + ': ' + (response.status === status ? '' : await response.text()))
  return response
}
async function api(...args) { return (await (await request(...args)).json()).data }
const login = (name, pass, org) => api('/auth/login', null, 'POST', { userName: name, password: pass, organizationId: org })
const originalOrg = (await api('/auth/organizations'))[0].id
const userName = 'framework_' + stamp
const org = await api('/auth/register', null, 'POST', { userName, password, displayName: '框架回归账号', organizationName: '框架回归 ' + stamp, organizationCode: 'framework_' + stamp })
const member = await login(userName, password, org.id)
const admin = await login(process.env.FRAME_TEST_ADMIN || 'admin', process.env.FRAME_TEST_PASSWORD || 'admin', org.id)
const token = admin.accessToken, memberToken = member.accessToken
const claims = JSON.parse(Buffer.from(memberToken.split('.')[1], 'base64url').toString())
const hubs = [], keys = []
try {
  const choices = await api('/auth/managed-organizations?resource=positions', memberToken)
  assert.deepEqual(choices.map(row => row.id), [org.id])
  assert.equal(Number((await api('/dashboard', token)).organizations), 1)
  await api('/positions', memberToken, 'GET', null, 403, originalOrg)
  console.log('PASS: organization selector excludes unauthorized organizations and rejects cross-organization reads')
  // Shared policy must take effect on the next authenticated AND anonymous request.
  const saved = await api('/security-policy', token)
  const policy = Object.fromEntries(['passwordMinLength', 'passwordMaxLength', 'lockoutAttempts', 'lockoutMinutes', 'requireDigit', 'requireUppercase', 'requireLowercase', 'requireNonAlphanumeric'].map(key => [key, saved[key]]))
  const before = (await request('/auth/settings', token)).headers.get('X-Security-Policy-Version')
  try {
    await api('/security-policy', token, 'PUT', { ...policy, passwordMinLength: 18, passwordMaxLength: Math.max(policy.passwordMaxLength, 18) })
    const response = await request('/auth/settings', token)
    assert.notEqual(response.headers.get('X-Security-Policy-Version'), before)
    assert.equal((await response.json()).data.passwordMinLength, 18)
    assert.equal((await api('/auth/settings', memberToken)).passwordMinLength, 18)
    await api('/auth/register', null, 'POST', { userName: 'short_' + stamp, password, displayName: '短密码拒绝', organizationName: '禁止创建', organizationCode: 'short_' + stamp }, 400)
    await api('/security-policy', memberToken, 'GET', null, 403)
  } finally { await api('/security-policy', token, 'PUT', policy) }
  console.log('PASS: shared security policy, request snapshot, version headers, anonymous password enforcement and permission checks')

  // Same JSON writes cannot race into duplicate records; failed validation releases the guard.
  const input = { name: '性能回归岗位', code: 'review_' + stamp, enabled: true }
  const create = () => fetch(base + '/api/positions', { method: 'POST', headers: { Authorization: 'Bearer ' + token, 'Content-Type': 'application/json' }, body: JSON.stringify(input) })
  const writes = await Promise.all([create(), create()])
  assert.deepEqual(writes.map(response => response.status).sort(), [201, 409])
  const row = (await writes.find(response => response.status === 201).json()).data
  assert.equal((await api('/positions/' + row.id, token)).code, input.code)
  await api('/positions/' + row.id, token, 'GET', null, 404, originalOrg)
  await api('/notifications', memberToken, 'POST', { userId: claims.sub, title: '拒绝无权限写入', content: '验证' }, 403)
  await api('/positions?page=2147483647&pageSize=2', token, 'GET', null, 400)
  await api('/positions?filters=' + encodeURIComponent(JSON.stringify([{ field: 'not_a_column', operator: 'eq', value: 'x' }])), token, 'GET', null, 400)
  const workbook = await request('/positions/export', token)
  assert.match(workbook.headers.get('Content-Type'), /spreadsheetml/)
  const form = new FormData(); form.set('file', new Blob([await workbook.arrayBuffer()]), 'positions.xlsx')
  const preview = await api('/positions/import-preview', token, 'POST', form)
  assert.ok(preview.columns.length > 0)
  await api('/positions/' + row.id, token, 'DELETE')
  console.log('PASS: concurrent duplicate submission, CRUD, tenant boundaries, permission denial, invalid filters/pagination, Excel export and import preview')

  const bytes = new TextEncoder().encode('私有文件内容 ' + stamp)
  for (const [extension, category] of [['PNG', '图片'], ['mp4', '视频'], ['xlsx', 'excel'], ['pdf', 'pdf'], ['docx', 'word'], ['zip', '其他文件']]) {
    const form = new FormData(); form.set('file', new Blob([bytes]), '回归.' + extension)
    const stored = await api('/files', token, 'POST', form)
    keys.push(stored.key)
    const segments = stored.key.split('/')
    assert.equal(segments[0], org.id); assert.equal(segments[4], category)
    assert.equal(segments.slice(1, 4).join('-'), new Date().toISOString().slice(0, 10))
    assert.match(segments[5], new RegExp('^[a-f0-9]{32}\\.' + extension.toLowerCase() + '$'))
    assert.equal(Number(stored.length), bytes.length)
    const downloaded = await request('/files?key=' + encodeURIComponent(stored.key), token)
    assert.deepEqual(new Uint8Array(await downloaded.arrayBuffer()), bytes)
    await api('/files?key=' + encodeURIComponent(stored.key), token, 'GET', null, 404, originalOrg)
  }
  for (const key of [org.id + '/../appsettings.json', keys[0].replace(/\/\d{4}\/\d{2}\/\d{2}\//, '/2026/02/30/'), keys[0].replace('/图片/', '/未知/')])
    await api('/files?key=' + encodeURIComponent(key), token, 'GET', null, 404)
  const empty = new FormData(); empty.set('file', new Blob([]), 'empty.pdf')
  await api('/files', token, 'POST', empty, 413)
  const settings = await api('/auth/settings', token)
  const oversized = new FormData(); oversized.set('file', new Blob([new Uint8Array(Number(settings.maxUploadBytes) + 1)]), 'oversized.pdf')
  await api('/files', token, 'POST', oversized, 413)
  console.log('PASS: all six storage categories, UTC directories, random names, byte roundtrip, cross-organization/path/date checks and upload limits')

  const spans = async () => (await api('/login-logs?pageSize=100', token)).items.filter(row => row.sessionId === claims.sid && row.recordType !== '登录')
  const connect = async () => {
    const hub = new HubConnectionBuilder().withUrl(base + '/hubs/notifications', { accessTokenFactory: () => memberToken }).configureLogging(LogLevel.None).build()
    hubs.push(hub); await hub.start(); await hub.invoke('Heartbeat'); return hub
  }
  const one = await connect(), two = await connect()
  const firstSpan = (await spans())[0]
  assert.equal((await spans()).length, 1)
  const snapshot = await api('/dashboard/presence', token)
  assert.equal(snapshot.online.filter(row => row.userId === claims.sub).length, 1)
  assert.equal(snapshot.sessions, 1)
  await pause(2200); await two.invoke('Heartbeat')
  assert.ok(Number((await spans())[0].onlineSeconds) >= 2)
  await one.stop(); await two.invoke('Heartbeat')
  assert.equal((await api('/dashboard/presence', token)).count, 1)
  await two.stop(); await two.start(); await two.invoke('Heartbeat')
  assert.equal((await spans())[0].id, firstSpan.id, 'reconnect inside grace must keep the same span')
  await two.stop()
  for (let i = 0; i < 22 && (await spans())[0].recordType !== '断开连接'; i++) await pause(1000)
  const closed = (await spans())[0]
  assert.equal(closed.recordType, '断开连接'); assert.ok(Number(closed.onlineSeconds) >= 2)
  assert.ok(Date.parse(closed.disconnectedAt) > Date.parse(closed.connectedAt))
  assert.equal((await api('/dashboard/presence', token)).count, 0)
  console.log('PASS: multi-tab deduplication, persisted online duration, reconnect grace, disconnect finalization and dashboard counts')

  const silent = await connect()
  assert.notEqual((await spans())[0].id, firstSpan.id)
  for (let i = 0; i < 52 && (await api('/dashboard/presence', token)).count; i++) await pause(1000)
  assert.equal((await api('/dashboard/presence', token)).count, 0, 'a socket without application heartbeats must expire')
  for (let i = 0; i < 6 && (await spans())[0].recordType !== '断开连接'; i++) await pause(1000)
  assert.equal((await spans())[0].recordType, '断开连接')
  assert.ok(Number((await spans())[0].onlineSeconds) <= 46)
  await silent.stop()
  console.log('PASS: missing-heartbeat expiration and bounded final online duration')

  await api('/auth/logout', null, 'POST', { refreshToken: member.refreshToken })
  await api('/auth/me', memberToken, 'GET', null, 401)
  console.log('PASS: immediate session revocation after logout')
} finally {
  await Promise.all(hubs.map(hub => hub.stop()))
  for (const key of keys) await api('/files?key=' + encodeURIComponent(key), token, 'DELETE')
}
