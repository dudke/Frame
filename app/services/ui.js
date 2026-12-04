const { t } = require('./i18n')
function error(page, failure) { page.setData({ error: t(failure.message || '操作失败 请重试'), loading: false, saving: false }) }
function confirm(content) { return new Promise(resolve => wx.showModal({ title: t('请确认'), content: t(content), confirmText: t('确定'), cancelText: t('取消'), confirmColor: '#26745d', success: result => resolve(result.confirm), fail: () => resolve(false) })) }
function uuid() { return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, value => { const random = Math.floor(Math.random() * 16); return (value === 'x' ? random : (random & 3) | 8).toString(16) }) }
function monthRange(month) { const parts = month.split('-').map(Number); return { month, from: new Date(parts[0], parts[1] - 1, 1).toISOString(), until: new Date(parts[0], parts[1], 1).toISOString() } }
function month() { const now = new Date(); return now.getFullYear() + '-' + String(now.getMonth() + 1).padStart(2, '0') }
function date(value) { const now = value ? new Date(value) : new Date(); return now.getFullYear() + '-' + String(now.getMonth() + 1).padStart(2, '0') + '-' + String(now.getDate()).padStart(2, '0') }
function dateTime(value) { if (!value) return ''; const parsed = new Date(value); if (!Number.isFinite(parsed.getTime())) return ''; return date(parsed) + ' ' + String(parsed.getHours()).padStart(2, '0') + ':' + String(parsed.getMinutes()).padStart(2, '0') }
function chooseFiles(count = 9) { return new Promise((resolve, reject) => wx.chooseMessageFile({ count, type: 'all', success: result => resolve(result.tempFiles.map(file => ({ path: file.path, name: file.name, size: file.size }))), fail: failure => failure.errMsg.indexOf('cancel') >= 0 ? resolve([]) : reject(new Error('选择附件失败')) })) }
function attachmentSource(allowFiles) {
  return new Promise((resolve, reject) => wx.showActionSheet({ itemList: allowFiles ? ['从相册选择', '拍照', '选择聊天文件'] : ['从相册选择', '拍照'], success: result => resolve(result.tapIndex), fail: failure => String(failure.errMsg || '').includes('cancel') ? resolve(-1) : reject(new Error('附件选择失败')) }))
}
function photosFrom(source, count) { return new Promise((resolve, reject) => wx.chooseMedia({ count: source === 'camera' ? 1 : count, mediaType: ['image'], sourceType: [source], success: result => resolve(result.tempFiles.map((file, index) => ({ path: file.tempFilePath, name: '照片-' + Date.now() + '-' + index + '.' + (file.tempFilePath.split('.').pop() || 'jpg'), size: file.size }))), fail: failure => String(failure.errMsg || '').includes('cancel') ? resolve([]) : reject(new Error('选择照片失败')) })) }
async function chooseAttachments(count = 9, allowFiles = true) {
  const source = await attachmentSource(allowFiles)
  if (source < 0) return []
  return source === 2 ? chooseFiles(count) : photosFrom(source === 1 ? 'camera' : 'album', count)
}
function choosePhotos(count = 9) { return chooseAttachments(count, false) }
module.exports = { error, confirm, uuid, monthRange, month, date, dateTime, chooseFiles, choosePhotos, chooseAttachments, photosFrom }
