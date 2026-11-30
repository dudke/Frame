const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const list = {
  data: { items: [], total: 0, page: 0, keyword: '', searchIndex: 0, searchFields: ['备注或标签','金额','类型'], tags: '', fromDate: '', untilDate: '', showFilters: false, kind: '', loading: false, error: '', accountError: '', accounts: [{ id: '', name: '全部账本' }], accountIndex: 0, accountId: '', dayGroups: [] },
  onShow() { if (session.guard('accounting:read')) pageState.show(this, 'accounting', () => { this.useRecentAccount = true; return this.load(true) }) },
  account(event) { const index = Number(event.detail.value); const selected = this.data.accounts[index]; if (!selected) return; this.useRecentAccount = false; this.setData({ accountIndex: index, accountId: selected.id }); this.load(true) },
  input(event) { this.setData({ keyword: event.detail.value }) },
  tagsInput(event) { this.setData({ tags: event.detail.value }) },
  dateFilter(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  toggleFilters() { this.setData({ showFilters: !this.data.showFilters }) },
  resetFilters() { this.setData({ keyword: '', searchIndex:0, tags: '', fromDate: '', untilDate: '', kind: '' }); this.load(true) },
  searchField(event) { this.setData({searchIndex:Number(event.detail.value),keyword:''}) },
  search() { this.load(true) },
  kind(event) { this.setData({ kind: event.currentTarget.dataset.kind, keyword:this.data.searchIndex===2?'':this.data.keyword }); this.load(true) },
  async load(reset) {
    if (this.data.loading) { if (reset) this.reloadPending = true; return }
    if (this.data.fromDate && this.data.untilDate && this.data.fromDate > this.data.untilDate) return this.setData({ error: '开始日期不能晚于结束日期' })
    const keyword=this.data.keyword.trim()
    const kindNames={收入:'income',支出:'expense',转账:'transfer'}
    if(this.data.searchIndex===1&&keyword&&!/^\d+(\.\d{1,2})?$/.test(keyword))return this.setData({error:'金额请输入非负数字，最多两位小数'})
    if(this.data.searchIndex===2&&keyword&&!kindNames[keyword])return this.setData({error:'类型请输入收入、支出或转账'})
    this.setData({ loading: true, error: '' })
    try {
      const page = reset ? 1 : this.data.page + 1
      const filters = this.data.tags.trim() ? [{ field: 'tags', operator: 'contains', values: [this.data.tags.trim()] }] : []
      const from = this.data.fromDate ? new Date(this.data.fromDate + 'T00:00:00').toISOString() : ''
      let until = ''
      if (this.data.untilDate) { const end = new Date(this.data.untilDate + 'T00:00:00'); end.setDate(end.getDate() + 1); until = end.toISOString() }
      const context = reset ? await http.request('/personal/accounting/context') : null
      if (context) {
        this.categories = context.categories
        const accounts = [{ id: '', name: '全部账本' }].concat(Array.isArray(context.accounts) ? context.accounts : [])
        const selected = this.useRecentAccount ? context.selectedAccountId || '' : this.data.accountId
        const accountIndex = accounts.findIndex(item => item.id === selected)
        this.setData({ accounts, accountError: Array.isArray(context.accounts) ? '' : '账本选项未加载，请确认后端服务已更新', accountIndex: Math.max(0, accountIndex), accountId: accountIndex < 0 ? '' : selected })
        this.useRecentAccount = false
      }
      const result = await http.request('/personal/accounting?' + http.query({ page, pageSize: 20, accountId: this.data.accountId, keyword: this.data.searchIndex===0?keyword:'', amount:this.data.searchIndex===1&&keyword?keyword:'', kind:this.data.searchIndex===2&&keyword?kindNames[keyword]:this.data.kind, filters: filters.length ? JSON.stringify(filters) : '', from, until }))
      const names = { expense: '支出', income: '收入', transfer: '转账' }
      const items = result.items.map(item => {
        const category = (this.categories || []).find(value => value.id === item.categoryId)
        const parent = category && this.categories.find(value => value.id === category.parentId)
        const direction = item.transferDirection
        const categoryName = direction === 'in' ? '转入' : direction === 'out' ? '转出'
          : category ? (parent ? parent.name + ' / ' : '') + category.name : names[item.kind]
        return Object.assign({}, item, { kindName: names[item.kind], categoryName, dateText: ui.dateTime(item.occurredAt) })
      })
      pageState.rows(this, items, reset, { total: result.total, page }); this.groupRows()
    } catch (failure) { ui.error(this, failure) } finally {
      this.setData({ loading: false })
      if (this.reloadPending) { this.reloadPending = false; this.load(true) }
    }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  groupRows() {
    const groups = []
    this.data.items.forEach(item => {
      const day = item.dateText.slice(0, 10)
      let group = groups[groups.length - 1]
      if (!group || group.day !== day) { group = { day, items: [] }; groups.push(group) }
      group.items.push(Object.assign({}, item, { timeText: item.dateText.slice(11) }))
    })
    this.setData({ dayGroups: groups })
  },
  open(event) { wx.navigateTo({ url: '/pages/personal/accounting/capture/index?id=' + event.currentTarget.dataset.id }) },
}
Page(list)
