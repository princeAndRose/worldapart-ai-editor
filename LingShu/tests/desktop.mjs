// Windows WebView2 integration test. --verify uses an isolated profile, preferences and game patch.
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { createServer } from 'node:http'
import { mkdirSync, mkdtempSync, readFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { resolve, join } from 'node:path'
import assert from 'node:assert/strict'

const exe = resolve(process.argv[2] || 'release/LingShu.exe')
const base = resolve(process.env.LINGSHU_SCREENSHOTS || tmpdir())
mkdirSync(base, { recursive: true })
const cwd = mkdtempSync(join(base, 'desktop-'))
console.log('WebView2 ·', cwd)
const model = 'lingshu-local-test'
const requests = []
const answer = '镇上来了位说书人。客官，今夜可要留个座？'
const character = {
  name: '云止',
  title: '山中医者',
  background: '曾是御医，如今在山间酿酒。',
  style: '语气温和',
  greeting: '这坛酒，刚好够两个人喝。',
}
const server = createServer(async (req, res) => {
  const send = (status, body) => {
    res.statusCode = status
    res.setHeader('Content-Type', 'application/json; charset=utf-8')
    res.end(JSON.stringify(body))
  }
  if (req.method === 'GET' && req.url === '/v1/models') return send(200, { data: [{ id: model }] })
  if (req.method !== 'POST' || req.url !== '/v1/chat/completions') return send(404, {})
  try {
    let raw = ''
    req.setEncoding('utf8')
    for await (const chunk of req) {
      raw += chunk
      if (raw.length > 1024 * 1024) return send(413, {})
    }
    const body = JSON.parse(raw)
    requests.push(body)
    const content = body.messages[0].content.includes('合法 JSON') ? JSON.stringify(character) : answer
    send(200, { choices: [{ message: { role: 'assistant', content }, finish_reason: 'stop' }] })
  } catch {
    send(400, {})
  }
})
server.listen(0, '127.0.0.1')
await once(server, 'listening')
try {
  const app = spawn(exe, ['--verify'], {
    cwd,
    windowsHide: true,
    timeout: 90000,
    env: {
      ...process.env,
      LINGSHU_TEST_GAME: process.env.LINGSHU_TEST_GAME || resolve('../..'),
      LINGSHU_TEST_MODEL: model,
      LINGSHU_TEST_PORT: String(server.address().port),
    },
  })
  const [code, signal] = await once(app, 'exit')
  if (signal) throw new Error('Desktop self-test stopped: ' + signal)
  if (code !== 0) throw new Error(readFileSync(join(cwd, 'verify-error.txt'), 'utf8'))
  const log = readFileSync(join(cwd, 'verify-ok.txt'), 'utf8')
  assert.ok(
    log.includes('wait sync OK') &&
      log.includes('no metadata') &&
      log.includes('PNG / lore OK') &&
      log.includes('external reply and rule OK'),
  )
  assert.ok(log.includes(model) && log.includes(answer) && log.includes(character.name))
  assert.match(log, /AI [1-9]/)
  assert.equal(requests.length, 2)
  assert.ok(requests.every((r) => r.model === model && r.messages.at(-1).role === 'user'))
  assert.match(requests[0].messages.at(-1).content, /河望镇上最近有什么新鲜事/)
  assert.match(requests[1].messages.at(-1).content, /曾经做过御医/)
  console.log(log)
  console.log('PASS · WebView2, isolated patch, local model list, trial, proposal and adoption')
} finally {
  server.close()
}
