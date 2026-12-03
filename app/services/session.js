const http = require('./request')
const preferenceCache = new Map()
let loadingProfile
let preferenceWrites = Promise.resolve()
const definitions = [
  { id: 'accounting', name: '个人记账', description: '收支有迹 生活有数', icon: '¥', resources: ['accounting', 'accounting-overview', 'accounting-accounts', 'accounting-categories', 'accounting-currencies', 'accounting-templates'] },
  { id: 'notes', name: '每日便签', description: '留住灵感 整理日常', icon: '✎', resources: ['notes', 'notebooks', 'note-history'] },
  { id: 'todos', name: '个人待办', description: '安排今天 记住重要的事', icon: '✓', resources: ['todos-tasks', 'todos-lists', 'todos-history'] },
  { id: 'couple', name: '共享空间', description: '一起记录生活的点滴', icon: '∞', resources: require('./couple-sections').map(item => item.code) },
  { id: 'games', name: '小游戏', description: '休息一下 来玩一局', icon: '◈', resources: ['games-lobby', 'games-twenty-forty-eight', 'games-gomoku', 'games-records'] },
]
function can(code) { const profile = getApp().globalData.profile; return !!profile && (!!profile.isAdministrator || (profile.permissions || []).indexOf(code) >= 0) }
function modules() { return definitions.map(item => Object.assign({}, item, { available: !item.unavailable && item.resources.some(resource => can(resource + ':read')) })) }
function key() { const profile = getApp().globalData.profile; return profile ? 'frame.preferences.' + profile.user.id : '' }
function preferences() { const id = key(); if (!preferenceCache.has(id)) preferenceCache.set(id, Object.assign({ autoLoad: true, enabled: [], last: '' }, id ? wx.getStorageSync(id) : {})); return Object.assign({}, preferenceCache.get(id)) }
function saveLocalPreferences(id, next) { wx.setStorageSync(id, next); preferenceCache.set(id, next) }
function savePreferences(value) {
  const id = key()
  if (!id) return Promise.reject(new Error('请先登录'))
  const next = Object.assign(preferences(), value)
  const write = preferenceWrites.catch(() => {}).then(async () => {
    if (key() !== id) throw new Error('账号已切换，请重新保存')
    await http.request('/auth/mini-program-preferences', { method: 'PUT', data: next })
    saveLocalPreferences(id, next)
  })
  preferenceWrites = write
  return write
}
function loadProfile() {
  const credential = http.getTokens() && http.getTokens().accessToken
  if (!loadingProfile || loadingProfile.credential !== credential) {
    const pending = http.request('/auth/me').then(result => { const app = getApp(); const wasLoaded = !!app.globalData.profile; app.globalData.profile = result; if (!wasLoaded) { require('./presence').changed(); void require('./notifications').refresh(); } return result }).finally(() => { if (loadingProfile && loadingProfile.pending === pending) loadingProfile = null })
    loadingProfile = { credential, pending }
  }
  return loadingProfile.pending
}
function activate(id) {
  if (!modules().some(item => item.id === id && item.available)) throw new Error('此功能尚未开放或没有访问权限')
  getApp().globalData.activeModule = id
  if (preferences().last !== id) savePreferences({ last: id }).catch(() => wx.showToast({ title: '上次使用模块未同步', icon: 'none' }))
}
async function enter() {
  try {
    const id = key()
    const remote = await http.request('/auth/mini-program-preferences')
    if (key() !== id) return
    if (remote) saveLocalPreferences(id, remote)
    else if (preferences().enabled.length) await savePreferences(preferences())
  } catch (error) { wx.showToast({ title: '模块设置同步失败，使用本机设置', icon: 'none' }) }
  const prefs = preferences()
  const available = modules().filter(item => item.available && prefs.enabled.indexOf(item.id) >= 0)
  if (prefs.autoLoad && available.length) { const active = available.find(item => item.id === prefs.last) || available[0]; activate(active.id); wx.switchTab({ url: '/pages/dashboard/index' }) }
  else if (!modules().some(item => item.available) && (can('chat-messages:read') || can('chat-contacts:read'))) wx.switchTab({ url: '/pages/personal/chat/messages/index' })
  else wx.switchTab({ url: '/pages/mine/index' })
}
async function logout() { const tokens = http.getTokens(); if (tokens) await http.request('/auth/logout', { public: true, method: 'POST', data: { refreshToken: tokens.refreshToken } }); clear() }
function clear() { require('./files').clear(); http.setTokens(null); getApp().globalData.profile = null; getApp().globalData.activeModule = ''; wx.reLaunch({ url: '/pages/login/index' }) }
function guard(permission) {
  if (!http.getTokens() || !getApp().globalData.profile) { wx.reLaunch({ url: '/pages/login/index' }); return false }
  if (permission && !can(permission)) { wx.showToast({ title: '没有访问权限', icon: 'none' }); return false }
  return true
}
function wxCode() { return new Promise((resolve, reject) => wx.login({ success: result => result.code ? resolve(result.code) : reject(new Error(result.errMsg || '微信未返回登录凭证')), fail: failure => reject(new Error(failure.errMsg || '微信授权未完成')) })) }
module.exports = { restore: http.restore, can, modules, preferences, savePreferences, loadProfile, activate, enter, logout, clear, guard, wxCode }

