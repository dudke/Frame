// 页面路由 /personal/accounting/entries
// 后端目录 api/Domains/personal/accounting/entries
// 网页入口 web/src/views/personal/accounting/entries/index.vue
const pageState = require('../../../../services/page-state')
const pageMode = require('../../../../services/page-mode')
const editor = require('../shared/editor')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const list = {
  data: { items: [], total: 0, page: 0, keyword: '', kind: '', loading: false, error: '', canCreate: false },
  onShow() { if (!session.guard('accounting:read')) return; this.setData({ canCreate: session.can('accounting:create') }); pageState.show(this, 'accounting', () => this.load(true)) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  kind(event) { this.setData({ kind: event.currentTarget.dataset.kind }); this.load(true) },
  async load(reset) {
    if (this.data.loading) return
    this.setData({ loading: true, error: '' })
    try { const page = reset ? 1 : this.data.page + 1; const result = await http.request('/personal/accounting?' + http.query({ page, pageSize: 20, keyword: this.data.keyword, kind: this.data.kind })); const names = { expense: '支出', income: '收入', transfer: '转账' }; const items = result.items.map(item => Object.assign({}, item, { kindName: names[item.kind], dateText: ui.date(item.occurredAt) })); pageState.rows(this, items, reset, { total: result.total, page }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  open(event) { wx.navigateTo({ url: '/pages/personal/accounting/entries/index?mode=editor&id=' + event.currentTarget.dataset.id }) },
  create() { wx.navigateTo({ url: '/pages/personal/accounting/entries/index?mode=editor' }) },
}
Page(pageMode(list, editor))
