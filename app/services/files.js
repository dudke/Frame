const http = require('./request')
let revision = 0
let clearing
let sequence = 0
async function local(path, name, expectedLength) {
  const version = revision
  const data = await http.request(path, { responseType: 'arraybuffer', timeout: 120000 })
  if (version !== revision) throw new Error('登录状态已改变')
  if (!(data instanceof ArrayBuffer) || !data.byteLength) throw new Error('附件下载内容为空或格式不正确，请重试')
  if (expectedLength != null && Number(expectedLength) !== data.byteLength) throw new Error('附件下载不完整，请重试')
  // 原始名称只用于界面展示；原生图片和音频组件使用 ASCII 路径及原扩展名。
  const extension = /\.[a-z0-9]{1,10}$/i.exec(name || '')
  const filePath = wx.env.USER_DATA_PATH + '/frame-preview-' + Date.now() + '-' + (++sequence) + (extension ? extension[0].toLowerCase() : '')
  await new Promise((resolve, reject) => wx.getFileSystemManager().writeFile({ filePath, data, success: resolve, fail: failure => reject(new Error('附件保存失败：' + (failure.errMsg || '请检查存储空间后重试'))) }))
  if (version !== revision) { wx.getFileSystemManager().unlink({ filePath }); throw new Error('登录状态已改变') }
  const previews = wx.getStorageSync('frame.previews') || []
  wx.setStorageSync('frame.previews', previews.concat(filePath))
  return filePath
}
async function open(path, name) {
  const filePath = await local(path, name)
  if (/\.(png|jpg|jpeg|gif|webp)$/i.test(name)) await new Promise((resolve, reject) => wx.previewImage({ urls: [filePath], success: resolve, fail: reject }))
  else await new Promise((resolve, reject) => wx.openDocument({ filePath, showMenu: true, success: resolve, fail: () => reject(new Error('此文件暂不支持预览')) }))
}
function clear() {
  revision += 1
  if (clearing) return clearing
  const previews = wx.getStorageSync('frame.previews') || []
  // 异步清理旧预览 保留清理期间的新文件
  clearing = Promise.all(previews.map(filePath => new Promise(resolve => {
    if (!filePath.startsWith(wx.env.USER_DATA_PATH + '/frame-preview-')) return resolve(null)
    wx.getFileSystemManager().unlink({ filePath, success: () => resolve(null), fail: failure => resolve(/no such file|not exist/i.test(failure.errMsg || '') ? null : filePath) })
  }))).then(results => {
    const current = wx.getStorageSync('frame.previews') || []
    wx.setStorageSync('frame.previews', current.filter(item => previews.indexOf(item) < 0).concat(results.filter(Boolean)))
  }).finally(() => { clearing = null })
  return clearing
}
module.exports = { open, local, clear }
