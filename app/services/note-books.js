const key = () => 'frame.notes.book.v2.' + getApp().globalData.profile.user.id
const defaultKey = () => key() + '.default'
const unassigned = { id: '0', name: '未归类便签' }

function defaultId(books) {
  const selected = wx.getStorageSync(defaultKey())
  return books.some(book => String(book.id) === selected) ? selected : ''
}

function setDefault(id) { wx.setStorageSync(defaultKey(), String(id)) }

function preferred(books) {
  const selected = defaultId(books)
  if (selected) return selected
  const last = wx.getStorageSync(key())
  const user = getApp().globalData.profile.user.id
  const remembered = books.find(book => String(book.id) === last)
  if (remembered) return String(remembered.id)
  const defaultBook = books.find(book => book.name.trim() === '旧OA' && book.createdByUserId === user)
  if (!defaultBook) return '0'
  remember(defaultBook.id)
  return String(defaultBook.id)
}

function remember(id) { wx.setStorageSync(key(), String(id)) }

module.exports = { preferred, remember, defaultId, setDefault, unassigned }
