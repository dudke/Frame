const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
Page({
  data: { month: ui.month(), overview: null, accounts: [], accountIndex: 0, accountId: '', useDefaultAccount: true, loading: false, error: '' },
  onShow() { if (session.guard('accounting-overview:read')) pageState.show(this, 'accounting', () => this.load()) },
  month(event) { this.setData({ month: event.detail.value }); this.load() },
  account(event) { const index = Number(event.detail.value); this.setData({ accountIndex: index, accountId: this.data.accounts[index].id, useDefaultAccount: false }); this.load() },
  async load() {
    const requestId = (this.requestId || 0) + 1; this.requestId = requestId
    this.setData({ loading: true, error: '' })
    try {
      const query = Object.assign(ui.monthRange(this.data.month), { recurring: true, accountId: this.data.useDefaultAccount ? '' : this.data.accountId, useDefaultAccount: this.data.useDefaultAccount })
      const overview = await http.request('/personal/accounting/overview?' + http.query(query))
      if (requestId !== this.requestId) return
      const accounts = [{ id: '', name: '全部账本' }].concat(overview.accounts)
      const accountId = overview.selectedAccountId || ''
      overview.recent = overview.recent.map(item => Object.assign({}, item, { dateText: ui.dateTime(item.occurredAt) }))
      overview.budget.remaining = (Math.round(overview.budget.total * 100) - Math.round(overview.budget.spent * 100)) / 100
      overview.budget.percent = overview.budget.total > 0 ? Math.min(100, Math.round(overview.budget.spent / overview.budget.total * 100)) : 0
      this.setData({ overview, accounts, accountId, accountIndex: Math.max(0, accounts.findIndex(item => item.id === accountId)) })
    } catch (failure) { if (requestId === this.requestId) ui.error(this, failure) } finally { if (requestId === this.requestId) this.setData({ loading: false }) }
  },
})
