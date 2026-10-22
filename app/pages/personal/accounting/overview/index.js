// 页面路由 /personal/accounting/overview
// 后端目录 api/Domains/personal/accounting/overview
// 网页入口 web/src/views/personal/accounting/overview/index.vue
const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
Page({
  data: { month: ui.month(), overview: null, loading: false, error: '' },
  onShow() { if (session.guard('accounting-overview:read')) pageState.show(this, 'accounting', () => this.load()) },
  month(event) { this.setData({ month: event.detail.value }); this.load() },
  async load() { this.setData({ loading: true, error: '' }); const selected = this.data.month; try { const overview = await http.request('/personal/accounting/overview?' + http.query(ui.monthRange(selected))); if (selected === this.data.month) this.setData({ overview }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) } },
})
