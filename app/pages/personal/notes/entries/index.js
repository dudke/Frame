const noteBooks = require('../../../../services/note-books')
const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
function utcBoundary(day, nextDay = false) {
  if (!day) return undefined
  const [year, month, date] = day.split('-').map(Number)
  return new Date(year, month - 1, date + Number(nextDay)).toISOString()
}

const list = {
  data: { items: [], page: 0, total: 0, keyword: '', notebookId: '0', fromDay: '', toDay: '', pinnedOnly: false, loading: false, error: '', books: [{ id: '', name: '全部便签本' }], bookIndex: 0, tagNames: {} },
  onLoad(options) { this.explicitNotebook = options.notebookId },
  async onShow() {
    if (!session.guard('notes:read')) return
    await this.loadBooks()
    this.load(true)
  },
  async loadBooks() {
    if (!session.can('notebooks:read')) { this.setData({ notebookId: '0' }); return }
    try {
      const result = await http.request('/personal/notes/notebooks')
      const books = [{ id: '', name: '全部便签本' }].concat(result.books)
      const selected = this.userSelectedBook ? this.data.notebookId : this.explicitNotebook || noteBooks.preferred(result.books)
      const found = books.findIndex(book => String(book.id) === String(selected))
      const index = found >= 0 ? found : result.books.length ? 1 : 0
      const openUnassigned = !this.userSelectedBook && this.explicitNotebook === '0'
      this.setData({ books, bookIndex: index, notebookId: openUnassigned ? '0' : String(books[index].id) })
    } catch (failure) { ui.error(this, failure) }
  },
  book(event) {
    const bookIndex = Number(event.detail.value)
    this.userSelectedBook = true
    this.setData({ bookIndex, notebookId: String(this.data.books[bookIndex].id) })
    this.load(true)
  },
  date(event) {
    const field = event.currentTarget.dataset.field
    const value = event.detail.value
    const { fromDay, toDay } = this.data
    if ((field === 'fromDay' && toDay && value > toDay) || (field === 'toDay' && fromDay && value < fromDay)) {
      wx.showToast({ title: '起始日期不能晚于结束日期', icon: 'none' })
      return
    }
    this.setData({ [field]: value })
    this.load(true)
  },
  clearDates() {
    this.setData({ fromDay: '', toDay: '' })
    this.load(true)
  },
  async onPullDownRefresh() {
    try { await this.load(true) } finally { wx.stopPullDownRefresh() }
  },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  pin() { this.setData({ pinnedOnly: !this.data.pinnedOnly }); this.load(true) },
  async load(reset) {
    if (!session.can('notes:read')) return
    if (this.data.loading) { if (reset) this.reloadRequested = true; return }
    const page = reset ? 1 : this.data.page + 1
    this.setData(reset ? { items: [], page: 0, total: 0, loading: true, error: '' } : { loading: true, error: '' })
    try {
      const [result, options] = await Promise.all([
        http.request('/personal/notes?' + http.query({ page, pageSize: 12, keyword: this.data.keyword, notebookId: this.data.notebookId, pinnedOnly: this.data.pinnedOnly, from: utcBoundary(this.data.fromDay), until: utcBoundary(this.data.toDay, true) })),
        reset ? http.request('/personal/notes/options') : Promise.resolve(null),
      ])
      if (this.reloadRequested) return
      const tagNames = options ? options.tagNames : this.data.tagNames
      pageState.rows(this, result.items.map(item => ({ id:item.id, title:item.title, content:String(item.content || '').replace(/!\[[^\]]*\]\(attachment:\/\/\d+\)/g, '[图片]').slice(0,240), isPinned:item.isPinned, tags:item.tags.map(code => tagNames[code] || code), attachmentCount:(item.attachments || []).length, dateText:ui.dateTime(item.updatedAt || item.createdAt) })), reset, { total: result.total, page, tagNames })
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }); if (this.reloadRequested) { this.reloadRequested = false; this.load(true) } }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  open(event) { wx.navigateTo({ url: '/pages/personal/notes/capture/index?id=' + event.currentTarget.dataset.id }) },
}
Page(list)
