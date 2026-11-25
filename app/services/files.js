const http = require('./request')
let revision = 0
let clearing
async function local(path, name) {
  const version = revision
  const data = await http.request(path, { responseType: 'arraybuffer', timeout: 120000 })
  if (version !== revision) throw new Error('登录状态已改变')
  const safeName = name.replace(/[\\/:*?"<>|]/g, '_')
  const filePath = wx.env.USER_DATA_PATH + '/frame-preview-' + Date.now() + '-' + safeName
  await new Promise((resolve, reject) => wx.getFileSystemManager().writeFile({ filePath, data, success: resolve, fail: reject }))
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
