// Writes only to an isolated test server. SMTP is a local in-memory sink, never external delivery.
import assert from 'node:assert/strict'
import net from 'node:net'
const base = process.env.FRAME_TEST_API
if (!base) throw new Error('Set FRAME_TEST_API to an isolated test server')
async function api(path, token, method = 'GET', body, status = 200, organization) {
  const response = await fetch(base + '/api' + path, { method, headers: {
    ...(token ? { Authorization: 'Bearer ' + token } : {}), ...(organization ? { 'X-Organization-Id': organization } : {}),
    ...(body && !(body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}),
  }, body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined, signal: AbortSignal.timeout(30000) })
  assert.equal(response.status, status, path + ': ' + (response.status === status ? '' : await response.text()))
  if (status === 404) return
  return (await response.json()).data
}
const stamp = Date.now().toString(36), password = 'Verify12345!'
const outsideOrg = (await api('/auth/organizations'))[0].id
const org = await api('/auth/register', null, 'POST', { userName: 'actions_' + stamp, password, displayName: '动作权限回归', organizationName: '动作权限 ' + stamp, organizationCode: 'actions_' + stamp })
const login = async (name, pass) => (await api('/auth/login', null, 'POST', { userName: name, password: pass, organizationId: org.id })).accessToken
const member = await login('actions_' + stamp, password)
const token = await login(process.env.FRAME_TEST_ADMIN || 'admin', process.env.FRAME_TEST_PASSWORD || 'admin')
const userId = JSON.parse(Buffer.from(member.split('.')[1], 'base64url')).sub
const role = await api('/roles', token, 'POST', { name: '业务动作验证', code: 'actions_' + stamp, dataScope: 3, enabled: true }, 201)
const nodes = await api('/roles/' + role.id + '/menus/options', token)
const membership = (await api('/organization-members?page=1&pageSize=100', token)).items.find(x => x.userId === userId)
assert.ok(membership)
await api('/organization-members/' + membership.id + '/roles', token, 'PUT', { ids: [role.id] })
const options = await api('/dorp/batch', member, 'POST', ['dictionary:notification_category', 'enum-data-scope'])
assert.deepEqual(Object.keys(options).sort(), ['dictionary:notification_category', 'enum-data-scope'])
assert.deepEqual(Object.keys(options['dictionary:notification_category'][0]).sort(), ['code', 'id', 'name'])
await api('/dorp/batch', member, 'POST', ['dictionary:notification_category', 'enum-data-scope'])
await api('/dorp/batch', member, 'POST', ['user', 'menu'], 403)
await api('/dorp/batch', token, 'POST', ['not_registered'], 400)
await api('/dorp/batch', token, 'POST', ['user', 'user'], 400)
await api('/dorp/batch?pageSize=201', token, 'POST', ['menu'], 400)
await api('/dorp/batch?page=2147483647&pageSize=2', token, 'POST', ['menu'], 400)
const batch = await api('/dorp/batch?pageSize=1', token, 'POST', ['user', 'menu'])
const second = await api('/dorp/batch?pageSize=1&page=2', token, 'POST', ['menu'])
assert.equal(batch.menu.length, 1); assert.equal(second.menu.length, 1); assert.notEqual(batch.menu[0].id, second.menu[0].id)
const searched = await api('/dorp/batch?code=' + encodeURIComponent(batch.menu[0].code), token, 'POST', ['menu'])
assert.deepEqual(searched.menu.map(x => x.id), [batch.menu[0].id])
assert.deepEqual((await api('/dorp/batch?ids=' + batch.menu[0].id, token, 'POST', ['menu'])).menu.map(x => x.id), [batch.menu[0].id])
await api('/dorp/batch', member, 'POST', ['dictionary:notification_category'], 403, outsideOrg)
console.log('PASS: mixed batch lookup, aliases, minimal fields, repeated reads, search/echo, pagination and permission/organization denial')
for (let index = 0; index < 55; index++) await api('/system/dictionaries/large_options/opt_' + index, token, 'PUT', { name: '选项 ' + index })
assert.equal((await api('/dorp/batch', member, 'POST', ['dictionary:large_options']))['dictionary:large_options'].length, 50)
assert.equal((await api('/dorp/batch?page=2', member, 'POST', ['dictionary:large_options']))['dictionary:large_options'].length, 5)
assert.equal((await api('/dorp/batch?code=opt_54', member, 'POST', ['dictionary:large_options']))['dictionary:large_options'][0].code, 'opt_54')
assert.equal((await api('/dorp/batch?keyword=opt_54', member, 'POST', ['dictionary:large_options']))['dictionary:large_options'].length, 1)
console.log('PASS: 55-item dictionary stays paginated and supports searching/echoing beyond the first page')

const retired = ['infrastructure-permissions', 'sequence:next', 'files:read', 'files:create', 'files:delete', 'email:send', 'webhook:send', 'security-policy:read', 'security-policy:update']
assert.ok(!nodes.some(x => retired.includes(x.code)), 'technical permissions must not be offered')
for (const node of nodes.filter(x => ['mail:send', 'mail:write', 'dictionary:update', 'exception-logs:acknowledge'].includes(x.code)))
  assert.equal(nodes.find(x => x.id === node.parentId)?.code, node.code.split(':')[0])
const codes = ['mail', 'mail:send', 'notifications:send', 'users', 'organization-members', 'organization-members:create', 'organization-members:update']
const selected = codes.map(code => { const node = nodes.find(x => x.code === code); assert.ok(node, code); return node.id })
await api('/roles/' + role.id + '/menus', token, 'PUT', { ids: selected })
const profile = await api('/auth/me', member)
assert.match(profile.user.createdAt, /Z$/)
assert.ok(profile.permissions.includes('mail:send')); assert.ok(!profile.permissions.includes('mail:write'))
assert.ok(!profile.permissions.includes('files:create')); assert.ok(!profile.permissions.includes('dictionary:read'))
assert.deepEqual((await api('/dorp/batch', member, 'POST', ['user'])).user.map(x => x.id), [userId])
const department = await api('/departments', token, 'POST', { name: '动作可选部门', code: 'dept_' + stamp, enabled: true }, 201)
const position = await api('/positions', token, 'POST', { name: '动作可选岗位', code: 'post_' + stamp, enabled: true }, 201)
await api('/dorp/batch', member, 'POST', ['departments', 'positions'], 403)
const businessOptions = await api('/dorp/batch?consumer=organization-members&action=update', member, 'POST', ['departments', 'positions'])
assert.ok(businessOptions.departments.some(x => x.id === department.id)); assert.ok(businessOptions.positions.some(x => x.id === position.id))
await api('/dorp/batch?consumer=organization-members&action=update', member, 'POST', ['user'], 403)
await api('/dorp/batch?consumer=organization-members&action=export', member, 'POST', ['positions'], 400)
console.log('PASS: member maintenance can select only declared department/position sources without source-page permissions; forged sources/actions stay denied')
const notice = await api('/notifications', member, 'POST', { userId, title: '业务动作授权', content: '无需用户读取或字典维护权限' })
assert.equal(notice.userId, userId)
await api('/files?key=' + encodeURIComponent(org.id + '/invalid'), member, 'GET', null, 403)
await api('/system/sequences/arbitrary/next', token, 'POST', {}, 404)
await api('/messages/email', token, 'POST', {}, 404)
await api('/messages/webhooks/arbitrary', token, 'POST', {}, 404)
console.log('PASS: function-based authorization tree, internal capabilities removed, scoped user options and independently authorized notification sending')

const messages = []
const smtp = net.createServer(socket => {
  socket.setEncoding('utf8'); socket.write('220 local.test ESMTP\r\n')
  let buffer = '', content = '', data = false
  socket.on('data', chunk => {
    buffer += chunk
    while (buffer.includes('\r\n')) {
      const index = buffer.indexOf('\r\n'), line = buffer.slice(0, index); buffer = buffer.slice(index + 2)
      if (data) { if (line === '.') { data = false; messages.push(content); content = ''; socket.write('250 accepted\r\n') } else content += line + '\r\n'; continue }
      if (/^(EHLO|HELO)/i.test(line)) socket.write('250-local.test\r\n250 SIZE 10485760\r\n')
      else if (/^DATA/i.test(line)) { data = true; socket.write('354 end with dot\r\n') }
      else if (/^QUIT/i.test(line)) socket.end('221 bye\r\n')
      else socket.write('250 OK\r\n')
    }
  })
})
await new Promise(resolve => smtp.listen(0, '127.0.0.1', resolve))
try {
  const accountCode = await api('/mail/config', token, 'PUT', { host: '127.0.0.1', port: smtp.address().port, security: 'None', from: 'sender@local.test', userName: '', password: '', enabled: true, code: '', name: '本地回归邮件接收器' })
  await api('/mail/test?code=' + accountCode, token, 'POST')
  const file = new FormData(); file.set('file', new Blob(['attachment body']), 'approval.txt')
  const attachment = await api('/mail/send/attachments', member, 'POST', file)
  const input = { to: 'recipient@local.test', subject: '发送动作包含保存与附件', body: '业务动作回归', html: false, accountCode, attachments: [attachment] }
  await api('/mail/drafts', member, 'POST', input, 403)
  const id = await api('/mail/send', member, 'POST', input)
  assert.ok(id); assert.equal(messages.length, 1); assert.match(messages[0], /approval.txt/)
  const stored = await api('/mail/messages/' + id, member)
  assert.equal(stored.status, 'Sent'); assert.equal(JSON.parse(stored.attachmentsJson)[0].key, attachment.key)
  const bad = { ...input, subject: '跨组织附件应拒绝', attachments: [{ ...attachment, key: attachment.key.replace(org.id + '/', outsideOrg + '/') }] }
  await api('/mail/send', member, 'POST', bad, 404)
  assert.equal(messages.length, 1)
  console.log('PASS: send-only role uploads attachment, saves and sends through one business action; draft maintenance and cross-organization attachments stay denied')
} finally { smtp.close() }

await api('/roles/' + role.id + '/menus', token, 'PUT', { ids: selected.filter(id => id !== nodes.find(x => x.code === 'notifications:send').id) })
await api('/notifications', member, 'POST', { userId, title: '撤销后拒绝', content: '下一请求生效' }, 403)
await api('/roles/' + role.id, token, 'PUT', { ...role, enabled: false })
await api('/dorp/batch', member, 'POST', ['user'], 403)
await api('/mail/send', member, 'POST', { to: '', subject: '', body: '', html: false }, 403)
console.log('PASS: action revocation and role disabling take effect on the next request without cached authentication')

const settings = await api('/system/runtime-settings', token)
const days = settings.find(x => x.name === '趋势统计天数')
assert.ok(days)
await api('/system/runtime-settings', token, 'PUT', { [days.code]: '3' })
assert.equal((await api('/dashboard', token)).trend.length, 3)
assert.equal((await api('/system/runtime-resources', token)).appearance.settings.dashboardDays, 3)
assert.notEqual((await api('/system/runtime-resources', token, 'GET', null, 200, outsideOrg)).appearance.settings.dashboardDays, 3)
const language = { module: 'Web.Verify', source: '回归文案 ' + stamp, value: 'Version one', enabled: true }
await api('/language-resources/Web.Verify.' + stamp + '/en-US', token, 'PUT', language)
assert.equal((await api('/system/runtime-resources', token)).translations['en-US'][language.source], 'Version one')
await api('/language-resources/Web.Verify.' + stamp + '/en-US', token, 'PUT', { ...language, value: 'Version two' })
assert.equal((await api('/system/runtime-resources', token)).translations['en-US'][language.source], 'Version two')
assert.ok(!(await api('/system/runtime-resources', token, 'GET', null, 200, outsideOrg)).translations['en-US']?.[language.source])
console.log('PASS: parameter and prepared translation versions refresh immediately and remain isolated by organization')
