// 页面路由 /personal/notes/history
// 后端目录 api/Domains/personal/notes/history
// 网页入口 web/src/views/personal/notes/history/index.vue
const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const operations = { create:'创建', update:'修改', move:'移动', delete:'删除', import:'导入', baseline:'原始版本' }
Page({
  data: { items: [], page: 0, total: 0, detail: null, keyword: '', loading: false, error: '' },
  onLoad() { if (session.guard('note-history:read')) this.load(true) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  async load(reset) { if (this.data.loading) return; this.setData({ loading: true, error: '' }); try { const page = reset ? 1 : this.data.page + 1; const result = await http.request('/personal/notes/history?' + http.query({ page, pageSize: 12, keyword: this.data.keyword })); const items = result.items.map(item => Object.assign({}, item, { operationName: operations[item.operation] || item.operation })); pageState.rows(this, items, reset, { page, total: result.total }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) } },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  async open(event) { try { this.setData({ detail: await http.request('/personal/notes/history/' + event.currentTarget.dataset.id) }) } catch (failure) { ui.error(this, failure) } },
  close() { this.setData({ detail: null }) },
})
