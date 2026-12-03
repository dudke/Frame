const http = require('./request')
let visible = false
let socket
let timer
let generation = 0
let connecting = false
let credential = ''
let ready = false
let receivedAt = 0
const separator = String.fromCharCode(30)

// 认证 Hub 维持在线租约 进入后台断开
function close() {
  generation += 1
  connecting = false
  ready = false
  const previous = socket
  socket = null
  credential = ''
  if (previous) previous.close({})
}
async function tick() {
  const tokens = http.getTokens()
  if (!visible || !tokens) { if (socket || connecting) close(); return }
  const app = getApp()
  if (!app || !app.globalData || !app.globalData.profile) return
  if (socket && (credential !== tokens.accessToken || Date.now() - receivedAt > 45000)) close()
  if (socket) {
    const current = socket
    if (ready) current.send({ data: JSON.stringify({ type: 1, target: 'Heartbeat', arguments: [] }) + separator, fail: () => { if (socket === current) close() } })
    return
  }
  if (connecting) return
  connecting = true
  const version = generation
  try {
    // 复用现有令牌刷新与失效处理 不向 URL 写入访问令牌
    await http.request('/auth/me')
    if (!visible || version !== generation || !http.getTokens()) return
    const url = http.apiBaseUrl().replace(/\/api\/?$/, '').replace(/^http/, 'ws') + '/hubs/notifications'
    credential = http.getTokens().accessToken
    const current = wx.connectSocket({ url, header: { Authorization: 'Bearer ' + credential }, success() {} })
    socket = current
    receivedAt = Date.now()
    let buffer = ''
    current.onOpen(() => {
      if (socket !== current) return
      current.send({ data: JSON.stringify({ protocol: 'json', version: 1 }) + separator, fail: () => { if (socket === current) close() } })
    })
    current.onMessage(event => {
      if (socket !== current || typeof event.data !== 'string') return
      receivedAt = Date.now()
      buffer += event.data
      const messages = buffer.split(separator)
      buffer = messages.pop()
      try {
        for (const text of messages) {
          if (!text) continue
          const message = JSON.parse(text)
          if (message.error || message.type === 7) { close(); return }
          if (!ready && message.type === undefined) { ready = true; void tick() }
          if (message.type === 1 && message.target === 'sessionRevoked') { close(); require('./session').clear(); return }
          if (message.type === 1 && (message.target === 'notification' || message.target === 'coupleNotification')) require('./notifications').push(message.arguments && message.arguments[0] || {})
        }
      } catch (_) { close() }
    })
    const ended = () => { if (socket === current) close() }
    current.onClose(ended)
    current.onError(ended)
  } catch (error) {
    if (version === generation) console.warn('在线状态连接失败', error.message)
  } finally { if (version === generation) connecting = false }
}
function show() {
  visible = true
  if (!timer) timer = setInterval(() => { void tick() }, 15000)
  void tick()
}
function hide() { visible = false; clearInterval(timer); timer = null; close() }
function changed() { close(); if (visible) void tick() }
module.exports = { show, hide, changed }
