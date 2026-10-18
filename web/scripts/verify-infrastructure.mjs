// Run against an isolated test database: FRAME_TEST_API=http://localhost:6663 node scripts/verify-infrastructure.mjs
import assert from 'node:assert/strict'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
const base = process.env.FRAME_TEST_API
if (!base) throw new Error('Set FRAME_TEST_API to an isolated test server; this test creates users and organizations.')
async function api(path, token, method = 'GET', body, organization, status = 200) {
  const response = await fetch(base + '/api' + path, { method, headers: {
    ...(token ? { Authorization: 'Bearer ' + token } : {}),
    ...(organization ? { 'X-Organization-Id': organization } : {}),
    ...(body ? { 'Content-Type': 'application/json' } : {}),
  }, body: body ? JSON.stringify(body) : undefined, signal: AbortSignal.timeout(30000) })
  const json = await response.json()
  assert.equal(response.status, status, path + ': ' + JSON.stringify(json))
  return json.data
}
const stamp = Date.now().toString(36), password = 'Verify12345!'
const adminName = process.env.FRAME_TEST_ADMIN || 'admin', adminPassword = process.env.FRAME_TEST_PASSWORD || 'admin'
const organizations = await api('/auth/organizations')
let org = organizations[0].id
const isolatedOrg = org
const login = async (userName, password, organizationId = org) => (await api('/auth/login', null, 'POST', { userName, password, organizationId })).accessToken
let admin = await login(adminName, adminPassword)
const isolatedAppearance = await api('/system/appearance', admin)
const userName = 'notice_' + stamp
const second = await api('/auth/register', null, 'POST', { userName, displayName: '通知验证成员', password, organizationName: '隔离验证 ' + stamp, organizationCode: 'verify_' + stamp })
const registered = await login(userName, password, second.id)
const user = (await api('/auth/me', registered)).user
org = second.id
admin = await login(adminName, adminPassword)
const member = registered
const observerName = 'isolated_' + stamp
const observerOrg = await api('/auth/register', null, 'POST', { userName: observerName, displayName: '其他组织观察账号', password, organizationName: '推送隔离验证 ' + stamp, organizationCode: 'verify_iso_' + stamp })
const otherAdmin = await login(observerName, password, observerOrg.id)
const hubs = []
try {
  const received = [], isolated = []
  for (const [token, target] of [[member, received], [otherAdmin, isolated]]) {
    const hub = new HubConnectionBuilder().withUrl(base + '/hubs/notifications', { accessTokenFactory: () => token }).configureLogging(LogLevel.Error).build()
    hub.on('notification', notice => { target.push(notice) }); hubs.push(hub); await hub.start()
  }
  const recipients = await api('/notifications/recipients?keyword=' + userName, admin)
  assert.ok(recipients.some(row => row.id === user.id))
  assert.ok(!('passwordHash' in recipients[0]))
  await api('/notifications', member, 'POST', { userId: user.id, title: '禁止发送', content: '验证权限' }, null, 403)
  const notice = await api('/notifications', admin, 'POST', { userId: user.id, title: '实时通知 ' + stamp, content: '<b>按纯文本显示</b>\n第二行' })
  for (let i = 0; i < 40 && !received.length; i++) await new Promise(resolve => setTimeout(resolve, 50))
  assert.equal(received[0]?.id, notice.id)
  assert.equal(isolated.length, 0)
  assert.equal(await api('/notifications/unread-count', member), 1)
  assert.ok((await api('/notifications', member)).some(row => row.id === notice.id))
  await api('/notifications/' + notice.id + '/read', admin, 'PUT')
  assert.equal(await api('/notifications/unread-count', member), 1, 'other users cannot mark a notification read')
  await api('/notifications/' + notice.id + '/read', member, 'PUT')
  await api('/notifications/' + notice.id + '/read', member, 'PUT', null, null, 409)
  await new Promise(resolve => setTimeout(resolve, 1600))
  await api('/notifications/' + notice.id + '/read', member, 'PUT')
  assert.equal(await api('/notifications/unread-count', member), 0)
  await hubs[0].stop()
  const offline = await api('/notifications', admin, 'POST', { userId: user.id, title: '离线通知', content: '重连后查询' })
  await hubs[0].start()
  assert.ok((await api('/notifications', member)).some(row => row.id === offline.id))
  assert.equal(await api('/notifications/unread-count', member), 1)
  await api('/notifications', otherAdmin, 'POST', { userId: user.id, title: '跨组织拒绝', content: '验证' }, null, 403)
  const outsideUser = (await api('/auth/me', otherAdmin)).user
  await api('/notifications', admin, 'POST', { userId: outsideUser.id, title: '拒绝其他组织接收人', content: '验证' }, null, 400)
  console.log('PASS: recipient search, permissions, live delivery, organization isolation, unread/read ownership, offline persistence')

  const code = 'verify_' + stamp
  await api('/system/configs/' + code, admin, 'PUT', { name: '验证配置', value: '{"enabled":true}' }, org)
  assert.equal((await api('/system/configs/' + code, admin, 'GET', null, org)).value, '{"enabled":true}')
  assert.equal(await api('/system/configs/' + code, admin, 'GET', null, isolatedOrg), null)
  await api('/system/configs/' + code, admin, 'PUT', { name: '更新配置', value: '' }, org)
  assert.equal((await api('/system/configs/' + code, admin, 'GET', null, org)).value, '')
  await api('/system/configs/' + code, admin, 'DELETE', null, org)
  assert.equal(await api('/system/configs/' + code, admin, 'GET', null, org), null)
  await api('/system/configs', member, 'GET', null, null, 403)
  await api('/system/configs/invalid.code', admin, 'PUT', { name: '非法编码', value: 'x' }, org, 400)
  console.log('PASS: configuration create/update/empty value/delete, organization isolation, permission and code validation')

  for (const [itemCode, sort, enabled] of [['late', 10, true], ['early', 1, true], ['disabled', 0, false]])
    await api('/system/dictionaries/' + code + '/' + itemCode, admin, 'PUT', { name: itemCode, sort, enabled }, org)
  assert.ok((await api('/system/dictionary-types', admin, 'GET', null, org)).includes(code))
  const active = await api('/system/dictionaries/' + code, admin, 'GET', null, org)
  assert.deepEqual(active.map(row => row.code), ['early', 'late'])
  assert.equal((await api('/system/dictionaries/' + code + '?includeDisabled=true', admin, 'GET', null, org)).length, 3)
  assert.equal((await api('/system/dictionaries/' + code, admin, 'GET', null, isolatedOrg)).length, 0)
  await api('/system/dictionaries/' + code + '/early', admin, 'DELETE', null, org)
  assert.deepEqual((await api('/system/dictionaries/' + code, admin, 'GET', null, org)).map(row => row.code), ['late'])
  await api('/system/dictionaries/' + code + '/early', admin, 'PUT', { name: '恢复条目', sort: -1, enabled: true }, org)
  assert.equal((await api('/system/dictionaries/' + code, admin, 'GET', null, org))[0].name, '恢复条目')
  await api('/system/dictionary-types', member, 'GET', null, null, 403)
  console.log('PASS: dictionary type discovery, sorting, disabled filtering, delete/restore, organization isolation and permissions')

  await api('/system/configs/ui:system-name', admin, 'PUT', { name: '系统名称', value: '测试工作台', remark: '验证实际界面参数' }, org)
  const appearance = await api('/system/appearance', member)
  assert.equal(appearance.systemName, '测试工作台')
  assert.ok(!('verify_' + stamp in appearance), 'appearance must not expose custom configuration')
  assert.equal((await api('/system/appearance', admin, 'GET', null, isolatedOrg)).systemName, isolatedAppearance.systemName)
  await api('/system/configs/ui:system-name', admin, 'DELETE', null, org, 400)
  await api('/system/configs/ui:system-name', admin, 'PUT', { name: '系统名称', value: '' }, org, 400)
  await api('/system/configs/ui:welcome-message', admin, 'PUT', { name: '欢迎语', value: '欢迎回来' }, org)
  assert.equal((await api('/system/appearance', member)).welcomeMessage, '欢迎回来')
  await api('/system/configs/notifications:popup-enabled', admin, 'PUT', { name: '通知弹窗提醒', value: 'false' }, org)
  assert.equal((await api('/system/appearance', member)).notificationPopupEnabled, false)
  await api('/system/configs/notifications:popup-enabled', admin, 'PUT', { name: '通知弹窗提醒', value: 'invalid' }, org, 400)
  await api('/system/configs/notifications:popup-enabled', admin, 'PUT', { name: '通知弹窗提醒', value: 'true' }, org)
  assert.equal((await api('/system/appearance', member)).notificationPopupEnabled, true)
  console.log('PASS: actual appearance settings, safe authenticated reads, built-in validation and organization isolation')

  const emptyType = code + '_empty'
  await api('/system/dictionary-definitions/' + emptyType, admin, 'PUT', { name: '空字典', remark: '暂无条目也可保存类型' }, org)
  assert.ok((await api('/system/dictionary-definitions', admin, 'GET', null, org)).some(row => row.code === emptyType && row.name === '空字典'))
  await api('/system/dictionary-definitions/' + emptyType, admin, 'DELETE', null, org)
  await api('/system/dictionary-definitions/' + code, admin, 'DELETE', null, org, 400)
  await api('/system/dictionary-definitions/' + code, admin, 'PUT', { name: '业务状态', enabled: false, remark: '停用类型' }, org)
  assert.deepEqual(await api('/system/dictionary-options/' + code, member), [])
  await api('/system/dictionary-definitions/' + code, admin, 'PUT', { name: '业务状态', enabled: true }, org)
  assert.deepEqual((await api('/system/dictionary-options/' + code, member)).map(row => row.code), ['early', 'late'])
  await api('/system/dictionary-definitions', member, 'GET', null, null, 403)
  const categoryCode = 'custom_' + stamp
  await api('/system/dictionaries/notification_category/' + categoryCode, admin, 'PUT', { name: '审批提醒', enabled: true }, org)
  assert.ok((await api('/system/dictionary-options/notification_category', member)).some(row => row.code === categoryCode && row.name === '审批提醒'))
  const categorized = await api('/notifications', admin, 'POST', { userId: user.id, title: '类别验证', content: '来自业务字典', category: categoryCode })
  assert.equal(categorized.category, categoryCode)
  assert.equal(categorized.categoryName, '审批提醒')
  await api('/system/dictionaries/notification_category/' + categoryCode, admin, 'PUT', { name: '审批提醒', enabled: false }, org)
  await api('/notifications', admin, 'POST', { userId: user.id, title: '拒绝停用类别', content: '验证', category: categoryCode }, null, 400)
  assert.ok((await api('/notifications', member)).some(row => row.id === categorized.id && row.category === categoryCode), 'disabling an option must preserve notification history')
  await hubs[0].stop()
  for (let index = 0; index < 101; index++) await api('/notifications', admin, 'POST', { userId: user.id, title: '分页验证 ' + index, content: '全部已读需覆盖未加载分页' })
  assert.equal((await api('/notifications', member)).length, 100)
  assert.ok(await api('/notifications/unread-count', member) > 100)
  await api('/notifications/read-all', admin, 'PUT')
  assert.ok(await api('/notifications/unread-count', member) > 100, 'read-all must only affect the current recipient')
  await api('/notifications/read-all', member, 'PUT')
  assert.equal(await api('/notifications/unread-count', member), 0)
  console.log('PASS: dictionary metadata and business consumption, disabled options, historical values, read-all beyond one page and ownership')
} finally { await Promise.all(hubs.map(hub => hub.stop())) }
