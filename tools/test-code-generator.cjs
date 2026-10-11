// 代码生成端到端回归 使用临时源码副本和独立数据库 不修改原有 Frame 库
const fs = require('fs'), path = require('path'), os = require('os')
const { spawn, execFileSync } = require('child_process')
const assert = require('assert/strict')
const source = path.resolve(__dirname, '..')
const root = fs.mkdtempSync(path.join(os.tmpdir(), 'Frame-codegen-'))
const database = 'Frame_codegen_' + Date.now()
const base = 'http://localhost:6671'
const psql = 'C:/DEV/CODE/PGSQL/bin/psql.exe'
let api, vite, token, organizationId
const passed = []
function check(name) { passed.push(name); console.log('通过：' + name) }
function run(command, args, cwd) {
  try { return execFileSync(command, args, { cwd, windowsHide: true, encoding: 'utf8', stdio: 'pipe' }) }
  catch (error) { throw new Error(String(error.stdout) + String(error.stderr)) }
}
function copy(dir, target) {
  fs.mkdirSync(target, { recursive: true })
  for (const item of fs.readdirSync(dir, { withFileTypes: true })) {
    if (['bin', 'obj', 'node_modules', 'dist', 'logs', '.secrets', '.git', '.vs'].includes(item.name)) continue
    const from = path.join(dir, item.name), to = path.join(target, item.name)
    if (item.isDirectory()) copy(from, to); else fs.copyFileSync(from, to)
  }
}
function startApi() {
  const cwd = path.join(root, 'api/API')
  const output = fs.openSync(path.join(root, 'api-output.log'), 'a')
  api = spawn('dotnet', [path.join(cwd, 'bin/Debug/net10.0/API.dll'), '--urls', base], {
    cwd, windowsHide: true, stdio: ['ignore', output, output],
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', ConnectionStrings__Default: `Host=localhost;Port=5432;Database=${database};Username=postgres;Password=123456`,
      Swagger__OpenOnStartup: 'false', Snowflake__WorkId: '30', Security__AuthRequestsPerMinute: '1000' },
  })
  fs.closeSync(output)
}
async function ready() {
  for (let attempt = 0; attempt < 100; attempt++) {
    if (api.exitCode !== null) throw new Error(fs.readFileSync(path.join(root, 'api-output.log'), 'utf8'))
    try { if ((await fetch(base + '/health/ready')).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 400))
  }
  throw new Error('测试服务启动超时')
}
async function stop(child) {
  if (!child || child.exitCode !== null) return
  child.kill()
  await new Promise(resolve => { child.once('exit', resolve); setTimeout(resolve, 3000) })
}
async function request(url, body, status = 200, method) {
  const response = await fetch(base + '/api' + url, { method: method || (body ? 'POST' : 'GET'), headers: { 'Content-Type': 'application/json', ...(token && !['/auth/login', '/auth/organizations', '/auth/register'].includes(url) ? { Authorization: 'Bearer ' + token } : {}) }, body: body ? JSON.stringify(body) : undefined })
  const text = await response.text()
  assert.equal(response.status, status, url + ': ' + text)
  return text ? JSON.parse(text).data : null
}
async function login(userName = 'admin', password = 'admin') {
  const organizations = await request('/auth/organizations', { userName, password })
  organizationId = organizations[0].id
  const session = await request('/auth/login', { userName, password, organizationId })
  token = session.accessToken
}
function field(name, type, description, options = {}) {
  return { name, type, description, englishName: name, nullable: true, query: false, queryType: '', create: true, edit: true, ...options }
}
function sql(query, db = 'postgres') {
  return execFileSync(psql, ['-X', '-w', '-h', 'localhost', '-U', 'postgres', '-d', db, '-At', '-c', query], { windowsHide: true, env: { ...process.env, PGPASSWORD: '123456' }, encoding: 'utf8' }).trim()
}
async function main() {
  copy(path.join(source, 'api/API'), path.join(root, 'api/API'))
  copy(path.join(source, 'web'), path.join(root, 'web'))
  fs.symlinkSync(path.join(source, 'web/node_modules'), path.join(root, 'web/node_modules'), 'junction')
  run('dotnet', ['build', path.join(root, 'api/API/API.csproj'), '--nologo'], root)
  startApi(); await ready(); await login()
  const menuList = await request('/menus?page=1&pageSize=1000')
  const parentMenuId = menuList.items.find(menu => menu.code === 'system').id
  assert(menuList.items.some(menu => menu.code === 'code-generator'))
  const single = { tableName: 'mes_generator_test', description: '生成测试', englishName: 'Generated tests', remark: '单表回归', parentMenuId,
    fields: [field('order_code', 'NAME', '工单', { nullable: false, query: true, edit: false }), field('equipment', 'NAME', '设备'),
      field('test_time', 'DATE', '测试时间', { query: true }), field('torque', 'DECIMAL', '扭力'), field('count', 'INT', '数量'), field('passed', 'BOOL', '合格'),
      field('edit_note', 'NAME', '编辑备注', { create: false })], detailTableName: '', detailDescription: '', detailFields: [] }
  const aggregate = { tableName: 'mes_generator_master', description: '生成主表', englishName: 'Generated masters', remark: '主子表回归', parentMenuId,
    fields: [field('name', 'NAME', '名称', { nullable: false, query: true })], detailTableName: 'mes_generator_detail', detailDescription: '生成明细',
    detailFields: [field('product_code', 'NAME', '产品条码', { nullable: false, edit: false }), field('angle', 'DECIMAL', '角度')] }
  await request('/code-generator/preview', { ...single, tableName: '../bad' }, 400)
  await request('/code-generator/preview', { ...single, fields: [...single.fields, single.fields[0]] }, 400)
  await request('/code-generator/preview', { ...single, fields: [field('id', 'NAME', '主键')] }, 400)
  await request('/code-generator/preview', { ...single, fields: [field('test_time', 'DATE', '时间', { queryType: 'text' })] }, 400)
  check('非法路径 重复字段 公共字段冲突 查询类型不匹配拒绝')
  assert.equal(await request('/code-generator/status?tableName=' + single.tableName), false)
  const preview = await request('/code-generator/preview', single)
  assert(preview.some(file => file.path.endsWith('MesGeneratorTestController.cs')))
  assert(preview.some(file => file.content.includes('ColumnName = "order_code"')))
  const first = await request('/code-generator/generate', single)
  assert.equal(first.length, preview.length)
  assert.equal(await request('/code-generator/status?tableName=' + single.tableName), true)
  for (const file of preview) assert.equal(fs.readFileSync(path.join(root, file.path), 'utf8'), file.content)
  await request('/code-generator/generate', single, 409)
  await request('/code-generator/generate', aggregate)
  check('单表与主子表预览 写入一致 已有文件拒绝覆盖')
  // 菜单编码冲突发生在文件写入之后 用于验证文件补偿
  await request('/menus', { name: '冲突菜单', code: 'mes-generator-conflict', kind: 'menu', path: '', component: '', permissionCode: '', parentId: parentMenuId, sort: 0, enabled: true }, 201)
  await request('/code-generator/generate', { ...single, tableName: 'mes_generator_conflict' }, 409)
  assert(!fs.existsSync(path.join(root, 'api/API/Entities/Generated/MesGeneratorConflict.cs')))
  check('菜单冲突时撤销本次生成文件')
  const menuAfter = await request('/menus?page=1&pageSize=1000')
  assert.equal(menuAfter.items.find(menu => menu.code === 'mes-generator-test').parentId, parentMenuId)
  check('生成菜单挂到指定上级')
  await request('/auth/register', { organizationName: '普通测试组织', organizationCode: 'ordinary', userName: 'ordinary', displayName: '普通账号', password: '123456' })
  await login('ordinary', '123456')
  await request('/code-generator/preview', single, 403)
  check('普通账号无代码生成权限')
  await stop(api)
  run('dotnet', ['build', path.join(root, 'api/API/API.csproj'), '--no-restore', '--nologo'], root)
  check('生成后的后端源码构建通过')
  run(process.execPath, [path.join(source, 'web/node_modules/vue-tsc/bin/vue-tsc.js'), '--build', path.join(root, 'web/tsconfig.json')], path.join(root, 'web'))
  run(process.execPath, [path.join(source, 'web/node_modules/vite/bin/vite.js'), 'build'], path.join(root, 'web'))
  check('生成后的前端类型检查与生产构建通过')
  startApi(); await ready(); await login()
  const entry = await request('/mes-generator-test', { orderCode: 'ORDER-01', equipment: 'EQ-01', testTime: '2026-10-09T00:00:00Z', torque: 2.25, count: 1, passed: true, editNote: '不能新增写入' }, 201)
  assert.equal(typeof entry.id, 'string'); assert.equal(entry.editNote, null)
  const updated = await request('/mes-generator-test/' + entry.id, { orderCode: 'ATTACK', equipment: 'EQ-02', editNote: '允许编辑' }, 200, 'PUT')
  assert.equal(updated.orderCode, 'ORDER-01'); assert.equal(updated.editNote, '允许编辑')
  const filtered = await request('/mes-generator-test?filters=' + encodeURIComponent(JSON.stringify([{ field: 'equipment', operator: 'eq', values: ['EQ-02'] }])))
  assert.equal(filtered.total, 1)
  const metadata = await request('/mes-generator-test/fields')
  assert(metadata.some(field => field.key === 'testTime' && field.type === 'date'))
  check('单表 CRUD 雪花字符串 写入字段控制 日期元数据及后端筛选')
  const master = await request('/mes-generator-master', { name: '主表一', details: [{ productCode: 'P1', angle: 30 }, { productCode: 'P2', angle: 40 }] }, 201)
  assert.equal(master.details.length, 2)
  const other = await request('/mes-generator-master', { name: '主表二', details: [{ productCode: 'P3', angle: 50 }] }, 201)
  await request('/mes-generator-master/' + master.id, { name: '应回滚', details: [{ id: other.details[0].id, productCode: '越权' }] }, 409, 'PUT')
  assert.equal((await request('/mes-generator-master/' + master.id)).name, '主表一')
  await request('/mes-generator-master/' + master.id, { name: '错误数据', details: [{ productCode: '' }] }, 400, 'PUT')
  assert.equal((await request('/mes-generator-master/' + master.id)).details.length, 2)
  check('主子表保存 跨主表引用拒绝 验证失败整批回滚')
  const changed = await request('/mes-generator-master/' + master.id, { name: '已修改', details: [{ ...master.details[0], productCode: 'ATTACK', angle: 60 }, { productCode: 'P4', angle: 70 }] }, 200, 'PUT')
  assert.equal(changed.details.length, 2)
  assert.equal(changed.details.find(item => item.id === master.details[0].id).productCode, master.details[0].productCode)
  assert.equal(sql(`SELECT is_deleted FROM mes_generator_detail WHERE id=${master.details[1].id}`, database + '-default'), 't')
  await request('/mes-generator-master/' + master.id, null, 200, 'DELETE')
  assert.equal(sql(`SELECT count(*) FROM mes_generator_detail WHERE master_id=${master.id} AND NOT is_deleted`, database + '-default'), '0')
  const exportResponse = await fetch(base + '/api/mes-generator-master/export', { headers: { Authorization: 'Bearer ' + token } })
  assert.equal(exportResponse.status, 200)
  check('明细新增修改移除 主表级联软删除 主表导出')
  await login('ordinary', '123456')
  await request('/mes-generator-test', null, 403)
  // 管理员选择其他组织后生成模块读取不同数据库
  await login()
  const allOrgs = await request('/auth/organizations', { userName: 'admin', password: 'admin' })
  const ordinaryOrg = allOrgs.find(org => org.code === 'ordinary')
  const alternate = await request('/auth/login', { userName: 'admin', password: 'admin', organizationId: ordinaryOrg.id })
  token = alternate.accessToken
  assert.equal((await request('/mes-generator-test')).total, 0)
  check('生成业务表组织数据库隔离')
  await login()
  if (process.argv.includes('--keep')) {
    const output = fs.openSync(path.join(root, 'vite-output.log'), 'a')
    vite = spawn(process.execPath, [path.join(source, 'web/node_modules/vite/bin/vite.js'), '--host', 'localhost', '--port', '6670', '--strictPort'], { cwd: path.join(root, 'web'), env: { ...process.env, API_PROXY_TARGET: base }, windowsHide: true, stdio: ['ignore', output, output] })
    fs.closeSync(output)
    api.unref(); vite.unref()
    console.log('TEST_STATE=' + JSON.stringify({ root, database, apiPid: api.pid, vitePid: vite.pid, passed }))
    return
  }
  await cleanup()
}
async function cleanup() {
  await stop(vite); await stop(api)
  const databases = sql(`SELECT datname FROM pg_database WHERE datname = '${database}' OR starts_with(datname, '${database}-')`).split('\n').map(value => value.trim()).filter(Boolean)
  for (const db of databases) {
    assert(db === database || db.startsWith(database + '-'))
    sql('DROP DATABASE "' + db.replaceAll('"', '""') + '" WITH (FORCE)')
  }
  // 删除前确认临时目录位于系统临时目录且名称属于本次运行
  assert(root.startsWith(path.join(os.tmpdir(), 'Frame-codegen-')))
  fs.rmSync(root, { recursive: true, force: true })
}
main().catch(async error => { console.error(error.stack); console.error('测试副本：' + root); await cleanup(); process.exitCode = 1 })

