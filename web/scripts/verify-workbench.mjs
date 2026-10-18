// Browser regression against built dist and an isolated API. Never use a business database.
import assert from 'node:assert/strict'
import http from 'node:http'
import net from 'node:net'
import { readFile, writeFile } from 'node:fs/promises'
import { resolve, extname } from 'node:path'
import { createRequire } from 'node:module'
const base = process.env.FRAME_TEST_API
if (!base || !process.env.FRAME_BROWSER_MODULES) throw new Error('Set FRAME_TEST_API and FRAME_BROWSER_MODULES')
const { chromium } = createRequire(resolve(process.env.FRAME_BROWSER_MODULES, 'package.json'))('playwright')
async function api(path, body) {
  const response = await fetch(base + '/api' + path, { method: body ? 'POST' : 'GET', headers: body ? { 'Content-Type': 'application/json' } : {}, body: body ? JSON.stringify(body) : undefined })
  assert.equal(response.status, 200, path)
  return (await response.json()).data
}
const organizations = await api('/auth/organizations')
const session = await api('/auth/login', { userName: process.env.FRAME_TEST_ADMIN || 'admin', password: process.env.FRAME_TEST_PASSWORD || 'admin', organizationId: organizations[0].id })
const root = resolve('dist')
const server = http.createServer(async (req, res) => {
  try {
    if (/^\/(api|hubs)\//.test(req.url)) {
      const target = new URL(req.url, base)
      const proxy = http.request(target, { method: req.method, headers: { ...req.headers, host: target.host } }, response => { res.writeHead(response.statusCode, response.headers); response.pipe(res) })
      proxy.on('error', () => { res.writeHead(502); res.end() }); req.pipe(proxy); return
    }
    const pathname = decodeURIComponent(new URL(req.url, 'http://localhost').pathname)
    const path = resolve(root, '.' + pathname)
    if (!path.startsWith(root)) { res.writeHead(403); res.end(); return }
    const asset = /\.(js|css|svg|png|ico|woff2)$/.test(pathname)
    const content = await readFile(asset ? path : resolve(root, 'index.html'))
    res.setHeader('Content-Type', ({ '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml' })[extname(path)] || 'text/html')
    res.end(content)
  } catch { res.writeHead(500); res.end() }
})
const sockets = new Set()
server.on('connection', socket => { sockets.add(socket); socket.on('close', () => sockets.delete(socket)) })
server.on('upgrade', (req, socket, head) => {
  const target = new URL(base)
  const upstream = net.connect(Number(target.port || 80), target.hostname, () => {
    upstream.write(req.method + ' ' + req.url + ' HTTP/1.1\r\n' + Object.entries({ ...req.headers, host: target.host }).map(([key, value]) => key + ': ' + value).join('\r\n') + '\r\n\r\n')
    if (head.length) upstream.write(head)
    socket.pipe(upstream).pipe(socket)
  })
  upstream.on('error', () => socket.destroy()); socket.on('error', () => upstream.destroy())
  socket.on('close', () => upstream.destroy()); upstream.on('close', () => socket.destroy())
})
await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
const browser = await chromium.launch({ headless: true, channel: process.env.FRAME_BROWSER_CHANNEL || 'chrome' })
try {
  const page = await browser.newPage({ viewport: { width: 1440, height: 1080 } })
  await page.addInitScript(value => sessionStorage.setItem('frame.session', JSON.stringify(value)), session)
  const errors = [], calls = [], failed = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('request', request => { if (request.url().includes('/api/')) calls.push({ path: new URL(request.url()).pathname }) })
  page.on('response', response => { if (response.url().includes('/api/') && response.status() >= 400) failed.push({ path: new URL(response.url()).pathname, status: response.status() }) })
  const counts = () => Object.fromEntries([...new Set(calls.map(x => x.path))].sort().map(path => [path, calls.filter(x => x.path === path).length]))
  const settle = async () => {
    await page.waitForFunction(() => document.querySelectorAll('.chart-canvas canvas').length === 2)
    await page.waitForTimeout(1200)
  }
  await page.goto('http://127.0.0.1:' + server.address().port)
  await settle()
  const initial = counts(); calls.length = 0
  await page.getByRole('button', { name: '刷新统计', exact: true }).click()
  await page.waitForTimeout(1000)
  const refresh = counts(); calls.length = 0
  await page.reload(); await settle()
  const reload = counts(); calls.length = 0
  let organizationSwitch = null
  if (organizations.length > 1) {
    await page.locator('.global-organization-select').click()
    await page.getByRole('option', { name: organizations[1].name, exact: true }).click()
    await page.keyboard.press('Escape'); await settle()
    organizationSwitch = counts()
  }
  assert.deepEqual(errors, [], 'browser runtime errors')
  assert.deepEqual(failed, [], 'failed workbench API')
  if (process.env.FRAME_EXPECT_OPTIMIZED) {
    for (const scenario of [initial, refresh, reload]) {
      for (const path of ['/dashboard', '/dashboard/alerts', '/dashboard/presence', '/dashboard/infrastructure', '/dashboard/system'])
        assert.equal(scenario['/api' + path], 1, path + ' must load once per action')
    }
    assert.equal(organizationSwitch?.['/api/dashboard/alerts'], 2, 'one alert request per selected organization')
  }
  const pages = []
  if (process.env.FRAME_BROWSER_FULL) {
    for (const resource of ['users', 'roles', 'menus', 'organization-members', 'departments', 'positions', 'sessions', 'login-logs', 'operation-logs', 'audit-logs', 'exception-logs', 'system-config', 'dictionary', 'language-resources', 'mail', 'redis', 'rabbitmq', 'scheduled-jobs', 'job-logs', 'organizations', 'code-generator']) {
      calls.length = 0
      await page.goto('http://127.0.0.1:' + server.address().port + '/system/' + resource)
      await page.waitForTimeout(900)
      assert.ok(!page.url().includes('/403'), resource + ' route')
      assert.ok(await page.locator('main').innerText(), resource + ' content')
      pages.push(resource)
    }
    assert.deepEqual(errors, [], 'page runtime errors')
    assert.deepEqual(failed, [], 'page API errors')
  }
  const result = { initial, refresh, reload, organizationSwitch, pages, runtimeErrors: errors }
  console.log(JSON.stringify(result, null, 2))
  if (process.env.FRAME_BROWSER_OUTPUT) await writeFile(process.env.FRAME_BROWSER_OUTPUT, JSON.stringify(result, null, 2) + '\n')
} finally { await browser.close(); for (const socket of sockets) socket.destroy(); server.closeAllConnections(); server.close() }
