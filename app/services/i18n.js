const en = require('../locales/en.js')
const vi = require('../locales/vi.js')
const languages = [
  { code: 'zh-CN', label: '中文' },
  { code: 'en-US', label: 'English' },
  { code: 'vi-VN', label: 'Tiếng Việt' },
]
let language
function getLanguage() {
  if (!language) {
    let stored
    try { stored = wx.getStorageSync('frame.language') } catch (_) { /* 存储不可用时使用中文 */ }
    language = languages.some(item => item.code === stored) ? stored : 'zh-CN'
  }
  return language
}
function setLanguage(value) {
  if (!languages.some(item => item.code === value)) return false
  language = value
  try { wx.setStorageSync('frame.language', value) } catch (_) { /* 仍允许本次会话切换 */ }
  return true
}
function t(source, parameters = []) {
  const dictionary = getLanguage() === 'en-US' ? en : getLanguage() === 'vi-VN' ? vi : {}
  const value = Object.prototype.hasOwnProperty.call(dictionary, source) ? dictionary[source] : source
  return String(value == null ? '' : value).replace(/\{(\d+)\}/g, (match, index) => Number(index) < parameters.length ? String(parameters[Number(index)] == null ? '' : parameters[Number(index)]) : match)
}
// 只翻译明确登记的界面文案，账号、组织名与用户内容保持原值。
function sync(page, title) {
  const messages = {}
  Object.keys(en).forEach(source => { messages[source] = t(source) })
  const languageIndex = languages.findIndex(item => item.code === getLanguage())
  page.setData({ i18n: messages, languages, languageIndex, languageLabel: languages[languageIndex].label })
  wx.setNavigationBarTitle({ title: t(title) })
}
function select(page, event, title) {
  if (page.data.busy || page.data.wechatLoading) return
  const index = Number(event.detail.value)
  if (!Number.isInteger(index) || !languages[index] || !setLanguage(languages[index].code)) return
  sync(page, title)
  // 旧语言的提示不继续留在当前界面，不清空用户已经填写的表单。
  page.setData({ error: '', success: '' })
}
module.exports = { languages, getLanguage, setLanguage, t, sync, select }
