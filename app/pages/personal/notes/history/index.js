const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const operations = { create:'创建', update:'修改', move:'移动', delete:'删除', import:'导入', baseline:'原始版本' }
const noteBooks = require('../../../../services/note-books')

function utcBoundary(day, nextDay = false) {
  if (!day) return undefined
  const [year, month, date] = day.split('-').map(Number)
  return new Date(year, month - 1, date + Number(nextDay)).toISOString()
}

Page({
  data: {
    items: [], page: 0, total: 0, detail: null, noteId: '', keyword: '',
    fromDay: '', toDay: '', notebookId: '', books: [{ id: '', name: '全部便签本' }], bookIndex: 0,
    loading: false, detailLoading: false, error: '',
  },
  onLoad(options) { this.setData({ noteId: options.noteId || '' }) },
  async onShow() {
    if (!session.guard('note-history:read')) return
    if (session.can('notebooks:read')) {
      try {
        const result = await http.request('/personal/notes/notebooks')
        const books = [{ id: '', name: '全部便签本' }].concat(result.books)
        const selected = this.userSelectedBook ? this.data.notebookId : this.data.noteId ? '' : noteBooks.preferred(result.books)
        const bookIndex = Math.max(0, books.findIndex(book => String(book.id) === selected))
        this.setData({ books, bookIndex, notebookId: String(books[bookIndex].id) })
      } catch (failure) { ui.error(this, failure) }
    }
    this.load(true)
  },
  all() { this.setData({ noteId: '' }); this.load(true) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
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
  async load(reset) {
    if (this.data.loading) { if (reset) this.reloadRequested = true; return }
    const page = reset ? 1 : this.data.page + 1
    this.setData(reset ? { items: [], page: 0, total: 0, loading: true, error: '' } : { loading: true, error: '' })
    try {
      const { noteId, notebookId, fromDay, toDay, keyword } = this.data
      const result = await http.request('/personal/notes/history?' + http.query({
        page, pageSize: 12, noteId, notebookId, keyword: keyword.trim(), from: utcBoundary(fromDay), until: utcBoundary(toDay, true),
      }))
      if (this.reloadRequested) return
      const items = result.items.map(item => ({ ...item, operationName: operations[item.operation] || '历史版本', dateText: ui.dateTime(item.createdAt) }))
      pageState.rows(this, items, reset, { page, total: result.total })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ loading: false }); if (this.reloadRequested) { this.reloadRequested = false; this.load(true) } }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  async open(event) {
    if (this.data.detailLoading) return
    this.setData({ detailLoading: true, error: '' })
    try {
      const detail = await http.request('/personal/notes/history/' + event.currentTarget.dataset.id + '?changes=true')
      this.setData({ detail: { ...detail, dateText: ui.dateTime(detail.createdAt), operationName: operations[detail.operation] || '历史版本' } })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ detailLoading: false }) }
  },
  close() { this.setData({ detail: null }) },
})
