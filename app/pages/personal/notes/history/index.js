const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const operations = { create:'创建', update:'修改', move:'移动', delete:'删除', import:'导入', baseline:'原始版本' }
Page({
  data: { items: [], page: 0, total: 0, detail: null, noteId: '', keyword: '', loading: false, detailLoading: false, error: '' },
  onLoad(options) { this.setData({ noteId: options.noteId || '' }) },
  onShow() { if (session.guard('note-history:read')) pageState.show(this, 'notes', () => this.load(true)) },
  refresh() { this.load(true) },
  all() { this.setData({ noteId: '', keyword: '', detail: null }); this.load(true) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  async load(reset) {
    if (this.data.loading) return
    this.setData({ loading: true, error: '' })
    try {
      const page = reset ? 1 : this.data.page + 1
      const filters = this.data.keyword.trim() ? JSON.stringify([{ field: 'title', operator: 'contains', values: [this.data.keyword.trim()] }]) : ''
      const result = await http.request('/personal/notes/history?' + http.query({ page, pageSize: 12, noteId: this.data.noteId, filters }))
      const items = result.items.map(item => Object.assign({}, item, { operationName: operations[item.operation] || '历史版本', dateText: ui.dateTime(item.createdAt) }))
      pageState.rows(this, items, reset, { page, total: result.total })
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  async open(event) { if (this.data.detailLoading) return; this.setData({ detailLoading: true, error: '' }); try { const detail = await http.request('/personal/notes/history/' + event.currentTarget.dataset.id); this.setData({ detail: Object.assign({}, detail, { dateText: ui.dateTime(detail.createdAt), operationName: operations[detail.operation] || '历史版本' }) }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ detailLoading: false }) } },
  close() { this.setData({ detail: null }) },
})
