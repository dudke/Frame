// Run only against an isolated test database. Output contains timings, never tokens.
import assert from 'node:assert/strict'
import { writeFile } from 'node:fs/promises'
const base = process.env.FRAME_TEST_API
if (!base) throw new Error('Set FRAME_TEST_API to an isolated test server')
async function read(path, token, body) {
  const started = performance.now()
  const response = await fetch(base + '/api' + path, { method: body ? 'POST' : 'GET', headers: {
    ...(token ? { Authorization: 'Bearer ' + token } : {}), ...(body ? { 'Content-Type': 'application/json' } : {}),
  }, body: body ? JSON.stringify(body) : undefined })
  assert.equal(response.status, 200, path + ': ' + (response.ok ? '' : await response.text()))
  const data = (await response.json()).data
  return { data, milliseconds: performance.now() - started, commands: Number(response.headers.get('X-Database-Commands')) }
}
const organizationId = (await read('/auth/organizations')).data[0].id
const token = (await read('/auth/login', null, { userName: process.env.FRAME_TEST_ADMIN || 'admin', password: process.env.FRAME_TEST_PASSWORD || 'admin', organizationId })).data.accessToken
const result = {}
for (const path of ['/auth/me', '/dashboard', '/system/appearance', '/dashboard/infrastructure', '/dashboard/presence', '/dashboard/alerts']) {
  for (let i = 0; i < 3; i++) await read(path, token)
  const samples = []
  for (let i = 0; i < 20; i++) samples.push(await read(path, token))
  const times = samples.map(x => x.milliseconds).sort((a, b) => a - b)
  result[path] = { medianMilliseconds: +times[10].toFixed(2), p95Milliseconds: +times[18].toFixed(2), commands: [...new Set(samples.map(x => x.commands))] }
}
console.log(JSON.stringify(result, null, 2))
if (process.env.FRAME_BENCHMARK_OUTPUT) await writeFile(process.env.FRAME_BENCHMARK_OUTPUT, JSON.stringify(result, null, 2) + '\n')
