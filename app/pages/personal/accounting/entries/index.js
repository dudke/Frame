const pageState = require('../../../../services/page-state')
const pageMode = require('../../../../services/page-mode')
const editor = require('../shared/editor')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const list = {
  data: { items: [], total: 0, page: 0, keyword: '', tags:'', fromDate:'', untilDate:'', showFilters:false, kind: '', loading: false, error: '', canCreate: false },
  onShow() { if (!session.guard('accounting:read')) return; this.setData({ canCreate: session.can('accounting:create') }); pageState.show(this, 'accounting', () => this.load(true)) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  tagsInput(event) { this.setData({tags:event.detail.value}) },
  dateFilter(event) { this.setData({[event.currentTarget.dataset.field]:event.detail.value}) },
  toggleFilters() { this.setData({showFilters:!this.data.showFilters}) },
  resetFilters() { this.setData({keyword:'',tags:'',fromDate:'',untilDate:'',kind:''});this.load(true) },
  search() { this.load(true) },
  kind(event) { this.setData({ kind: event.currentTarget.dataset.kind }); this.load(true) },
  async load(reset) {
    if (this.data.loading) return
    if(this.data.fromDate && this.data.untilDate && this.data.fromDate>this.data.untilDate)return this.setData({error:'开始日期不能晚于结束日期'})
    this.setData({ loading: true, error: '' })
    try { const page = reset ? 1 : this.data.page + 1; const filters=this.data.tags.trim()?[{field:'tags',operator:'contains',values:[this.data.tags.trim()]}]:[]; const from=this.data.fromDate?new Date(this.data.fromDate+'T00:00:00').toISOString():''; let until=''; if(this.data.untilDate){const end=new Date(this.data.untilDate+'T00:00:00');end.setDate(end.getDate()+1);until=end.toISOString()} const result = await http.request('/personal/accounting?' + http.query({ page, pageSize: 20, keyword: this.data.keyword, kind: this.data.kind,filters:filters.length?JSON.stringify(filters):'',from,until })); const names = { expense: '支出', income: '收入', transfer: '转账' }; const items = result.items.map(item => Object.assign({}, item, { kindName: names[item.kind], dateText: ui.dateTime(item.occurredAt) })); pageState.rows(this, items, reset, { total: result.total, page }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  open(event) { wx.navigateTo({ url: '/pages/personal/accounting/entries/index?mode=editor&id=' + event.currentTarget.dataset.id }) },
  create() { wx.navigateTo({ url: '/pages/personal/accounting/entries/index?mode=editor' }) },
}
Page(pageMode(list, editor))
