const config = require('../config')
let tokens = null
let refreshing = null
let revision = 0
let development
const pendingReads = new Map()
function restore() { tokens = wx.getStorageSync('frame.session') || null }
function setTokens(value) {
  revision += 1
  tokens = value
  getApp().globalData.personalProfile = null
  pendingReads.clear()
  if (value) wx.setStorageSync('frame.session', value)
  else wx.removeStorageSync('frame.session')
  require('./presence').changed()
}
function expire() {
  require('./files').clear()
  setTokens(null)
  getApp().globalData.profile = null
  wx.reLaunch({ url: '/pages/login/index' })
}
function isDevelopment() { if (development === undefined) development = wx.getAccountInfoSync().miniProgram.envVersion === 'develop'; return development }
function apiBaseUrl() { return (config.apiBaseUrl || (isDevelopment() ? config.developmentApiBaseUrl : '') || '').replace(/\/$/, '') }
function raw(path, options = {}) {
  const baseUrl = apiBaseUrl()
  if (!/^https:\/\//.test(baseUrl) && !(isDevelopment() && /^http:\/\//.test(baseUrl))) return Promise.reject(new Error('请先在 app/config.js 配置 HTTPS 接口地址'))
  return new Promise((resolve, reject) => wx.request({
    url: baseUrl + path, method: options.method || 'GET', data: options.data,
    header: options.header || {}, timeout: options.timeout || config.requestTimeout, responseType: options.responseType || 'text',
    success: resolve, fail: () => reject(new Error('网络连接失败 请检查网络后重试')),
  }))
}
function unwrap(response) {
  if (response.statusCode < 200 || response.statusCode >= 300) {
    const body = response.data || {}
    const error = new Error(body.message || '请求失败 请重试')
    error.status = response.statusCode
    throw error
  }
  return response.data.data
}
// 并发请求共享一次令牌刷新 退出后的旧响应不能恢复会话
function refresh() {
  if (!refreshing) {
    const version = revision
    const credential = tokens && tokens.refreshToken
    const pending = (async () => {
      if (!credential) throw new Error('请重新登录')
      const result = unwrap(await raw('/auth/refresh', { method: 'POST', data: { refreshToken: credential } }))
      if (version !== revision) throw new Error('登录状态已改变')
      tokens = result
      wx.setStorageSync('frame.session', result)
    })().catch(error => { if (version === revision) expire(); throw error }).finally(() => { if (refreshing === pending) refreshing = null })
    refreshing = pending
  }
  return refreshing
}
async function perform(path, options = {}) {
  if (!options.public) {
    if (!tokens) { expire(); throw new Error('请先登录') }
    if (Date.parse(tokens.expiresAt) - Date.now() < 30000) await refresh()
  }
  const version = revision
  const profile = getApp().globalData.profile
  const header = Object.assign({ 'Accept-Language': 'zh-CN', 'X-Client-Type': 'mini-program' }, options.header)
  if (!options.public && tokens) header.Authorization = 'Bearer ' + tokens.accessToken
  if (profile && path.indexOf('/personal/') === 0) header['X-Organization-Id'] = String(profile.organizationId)
  const response = await raw(path, Object.assign({}, options, { header }))
  if (!options.public && version !== revision) throw new Error('登录状态已改变')
  if (response.statusCode === 401 && !options.public && !options.retried) {
    await refresh()
    return request(path, Object.assign({}, options, { retried: true }))
  }
  if (response.statusCode === 401 && !options.public) expire()
  if (options.responseType === 'arraybuffer' && response.statusCode >= 200 && response.statusCode < 300) return response.data
  const result = unwrap(response)
  if (!options.public && options.method && options.method !== 'GET') require('./page-state').changed(path)
  return result
}
// 只合并同时进行的相同 GET 请求 完成后立即清除 不复用旧权限响应
function request(path, options = {}) {
  if ((options.method && options.method !== 'GET') || options.responseType === 'arraybuffer') return perform(path, options)
  const profile = getApp().globalData.profile
  const key = JSON.stringify([revision, profile && profile.organizationId, path, !!options.public, !!options.retried, options.header, options.data])
  if (pendingReads.has(key)) return pendingReads.get(key)
  const pending = perform(path, options).finally(() => { if (pendingReads.get(key) === pending) pendingReads.delete(key) })
  pendingReads.set(key, pending)
  return pending
}
function query(values) { return Object.keys(values).filter(key => values[key] !== undefined && values[key] !== null && values[key] !== '').map(key => encodeURIComponent(key) + '=' + encodeURIComponent(values[key])).join('&') }
function bytes(text) {
  const encoded = unescape(encodeURIComponent(text))
  const output = new Uint8Array(encoded.length)
  for (let index = 0; index < encoded.length; index += 1) output[index] = encoded.charCodeAt(index)
  return output
}
// 多附件与 PUT 均通过同一 multipart 提交 保留后端原子事务语义
async function multipart(path, fields, files = [], method = 'POST') {
  const boundary = 'Frame' + Date.now().toString(36) + Math.random().toString(36).slice(2)
  const chunks = []
  Object.keys(fields).forEach(key => {
    const values = Array.isArray(fields[key]) ? fields[key] : [fields[key]]
    values.forEach(value => { if (value !== undefined && value !== null) chunks.push(bytes('--' + boundary + '\r\nContent-Disposition: form-data; name="' + key + '"\r\n\r\n' + String(value) + '\r\n')) })
  })
  for (const file of files) {
    const buffer = await new Promise((resolve, reject) => wx.getFileSystemManager().readFile({ filePath: file.path, success: result => resolve(result.data), fail: () => reject(new Error('附件读取失败 请重新选择')) }))
    const name = file.name.replace(/["\r\n]/g, '_')
    chunks.push(bytes('--' + boundary + '\r\nContent-Disposition: form-data; name="files"; filename="' + name + '"\r\nContent-Type: application/octet-stream\r\n\r\n'), new Uint8Array(buffer), bytes('\r\n'))
  }
  chunks.push(bytes('--' + boundary + '--\r\n'))
  const body = new Uint8Array(chunks.reduce((total, chunk) => total + chunk.length, 0))
  let offset = 0
  chunks.forEach(chunk => { body.set(chunk, offset); offset += chunk.length })
  return request(path, { method, data: body.buffer, header: { 'Content-Type': 'multipart/form-data; boundary=' + boundary }, timeout: 120000 })
}
module.exports = { request, query, multipart, restore, setTokens, apiBaseUrl, getTokens: () => tokens }
