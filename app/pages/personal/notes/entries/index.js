// 页面路由 /personal/notes/entries
// 后端目录 api/Domains/personal/notes/entries
// 网页入口 web/src/views/personal/notes/entries/index.vue
const pageState = require('../../../../services/page-state')
const pageMode = require('../../../../services/page-mode')
const editor = require('../shared/editor')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const list = {
  data: { items: [], page: 0, total: 0, keyword: '', notebookId: '', pinnedOnly: false, loading: false, error: '', canCreate: false },
  onLoad(options) { this.setData({ notebookId: options.notebookId || '' }) },
  onShow() { if (!session.guard('notes:read')) return; this.setData({ canCreate: session.can('notes:create') }); pageState.show(this, 'notes', () => this.load(true)) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  pin() { this.setData({ pinnedOnly: !this.data.pinnedOnly }); this.load(true) },
  async load(reset) {
    if (this.data.loading) return
    const page = reset ? 1 : this.data.page + 1
    this.setData({ loading: true, error: '' })
    try { const result = await http.request('/personal/notes?' + http.query({ page, pageSize: 12, keyword: this.data.keyword, notebookId: this.data.notebookId, pinnedOnly: this.data.pinnedOnly })); pageState.rows(this, result.items.map(item => ({id:item.id,title:item.title,content:String(item.content||'').slice(0,240),isPinned:item.isPinned,tags:item.tags,attachmentCount:item.attachments.length,updatedAt:item.updatedAt,createdAt:item.createdAt})), reset, { total: result.total, page }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  open(event) { wx.navigateTo({ url: '/pages/personal/notes/entries/index?mode=editor&id=' + event.currentTarget.dataset.id }) },
  create() { wx.navigateTo({ url: '/pages/personal/notes/entries/index?mode=editor&notebookId=' + this.data.notebookId }) },
}
Page(pageMode(list, editor))
