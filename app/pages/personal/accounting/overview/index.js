const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const colors = ['#4d8b73', '#d89c68', '#7895bf', '#cf8584', '#9a91bc', '#c6aa63', '#72a9a2', '#b68f75', '#82977c', '#a897a2', '#aab6af']
function money(value) { const number = Number(value); return Number.isFinite(number) ? number.toFixed(2) : '0.00' }
function periodRange(month, type, offset = 0) {
  const parts = month.split('-').map(Number)
  const span = type === 'year' ? 12 : type === 'quarter' ? 3 : 1
  const startMonth = type === 'year' ? 0 : type === 'quarter' ? Math.floor((parts[1] - 1) / 3) * 3 : parts[1] - 1
  const start = new Date(parts[0], startMonth + offset * span, 1)
  const end = new Date(start.getFullYear(), start.getMonth() + span, 1)
  const startKey = start.getFullYear() + '-' + String(start.getMonth() + 1).padStart(2, '0')
  return { month: startKey, from: start.toISOString(), until: end.toISOString(), label: type === 'year' ? start.getFullYear() + '年' : type === 'quarter' ? start.getFullYear() + '年第' + (Math.floor(start.getMonth() / 3) + 1) + '季度' : startKey.replace('-', '年') + '月' }
}
function changeText(current, previous) {
  const now = Number(current) || 0, before = Number(previous) || 0
  if (before === 0) return now === 0 ? '与上期持平' : '上期为零'
  const percent = Math.round((now - before) / Math.abs(before) * 100)
  return percent === 0 ? '与上期持平' : (percent > 0 ? '较上期增加 ' : '较上期减少 ') + Math.abs(percent) + '%'
}
function chartRows(spending) {
  const rows = (spending || []).filter(item => Number(item.amount) > 0)
  const total = rows.reduce((sum, item) => sum + Number(item.amount), 0)
  return rows.map((item, index) => Object.assign({}, item, { color: colors[index % colors.length], amountText: money(item.amount), percent: total > 0 ? Number(item.amount) / total * 100 : 0, percentText: total > 0 ? Math.round(Number(item.amount) / total * 100) + '%' : '0%' }))
}
Page({
  data: { month: ui.month(), period: 'month', periodLabel: '', previousLabel: '', comparing: true, overview: null, previous: null, accounts: [], accountIndex: 0, accountId: '', useDefaultAccount: true, loading: false, error: '', compareError: '', chart: [], selectedSlice: null },
  onShow() { if (session.guard('accounting-overview:read')) pageState.show(this, 'accounting', () => this.load()) },
  month(event) { this.setData({ month: event.detail.value }); this.load() },
  selectPeriod(event) { const period = event.currentTarget.dataset.period; if (period !== this.data.period) { this.setData({ period }); this.load() } },
  compare(event) { this.setData({ comparing: event.detail.value }); this.load() },
  account(event) { const index = Number(event.detail.value); const selected = this.data.accounts[index]; if (!selected) return; this.setData({ accountIndex: index, accountId: selected.id, useDefaultAccount: false }); this.load() },
  drawPie(requestId) {
    if (!this.data.chart.length) return
    wx.createSelectorQuery().select('#spending-chart').fields({ node: true, size: true }).exec(result => {
      if (requestId !== this.requestId || !result || !result[0] || !result[0].node || !result[0].width) return
      const canvas = result[0].node, width = result[0].width, height = result[0].height
      const ratio = wx.getWindowInfo ? wx.getWindowInfo().pixelRatio : wx.getSystemInfoSync().pixelRatio
      canvas.width = Math.round(width * ratio); canvas.height = Math.round(height * ratio)
      const ctx = canvas.getContext('2d'); ctx.scale(ratio, ratio)
      const centerX = width / 2, centerY = height / 2, radius = Math.min(width, height) * .43
      let angle = -Math.PI / 2
      this.data.chart.forEach(item => {
        const end = angle + Math.PI * 2 * item.percent / 100
        const selected = this.data.selectedSlice && this.data.selectedSlice.categoryId === item.categoryId
        const mid = (angle + end) / 2, offset = selected ? 5 : 0
        const x = centerX + Math.cos(mid) * offset, y = centerY + Math.sin(mid) * offset
        ctx.beginPath(); ctx.moveTo(x, y); ctx.arc(x, y, radius, angle, end); ctx.closePath(); ctx.fillStyle = item.color; ctx.fill(); ctx.strokeStyle = '#ffffff'; ctx.lineWidth = 2; ctx.stroke()
        angle = end
      })
    })
  },
  selectSlice(event) {
    const selected = this.data.chart.find(item => item.categoryId === event.currentTarget.dataset.id)
    if (selected) this.setData({ selectedSlice: selected }, () => this.drawPie(this.requestId))
  },
  selectPie(event) {
    const touch = event.changedTouches && event.changedTouches[0]
    if (!touch || typeof touch.clientX !== 'number' || typeof touch.clientY !== 'number') return
    const requestId = this.requestId
    wx.createSelectorQuery().select('#spending-chart').boundingClientRect(rect => {
      if (!rect || requestId !== this.requestId) return
      const dx = touch.clientX - rect.left - rect.width / 2, dy = touch.clientY - rect.top - rect.height / 2
      if (Math.sqrt(dx * dx + dy * dy) > Math.min(rect.width, rect.height) * .46) return
      const angle = (Math.atan2(dy, dx) + Math.PI / 2 + Math.PI * 2) % (Math.PI * 2)
      let boundary = 0, selected = null
      for (const item of this.data.chart) { boundary += Math.PI * 2 * item.percent / 100; if (angle <= boundary) { selected = item; break } }
      if (selected) this.setData({ selectedSlice: selected }, () => this.drawPie(requestId))
    }).exec()
  },
  async load() {
    const requestId = (this.requestId || 0) + 1; this.requestId = requestId
    const currentPeriod = periodRange(this.data.month, this.data.period), priorPeriod = periodRange(this.data.month, this.data.period, -1)
    const comparing = this.data.comparing, includeBudget = this.data.period === 'month'
    const selectedAccount = this.data.accountId, useDefaultAccount = this.data.useDefaultAccount
    this.setData({ loading: true, error: '', compareError: '', overview: null, previous: null, chart: [], selectedSlice: null, periodLabel: currentPeriod.label, previousLabel: priorPeriod.label })
    try {
      const query = Object.assign({}, currentPeriod, { label: '', summary: true, includeBudget, recurring: true, accountId: useDefaultAccount ? '' : selectedAccount, useDefaultAccount })
      const overview = await http.request('/personal/accounting/overview?' + http.query(query))
      if (requestId !== this.requestId) return
      const accountId = overview.selectedAccountId || ''
      let previous = null, compareError = ''
      if (comparing) {
        const previousQuery = Object.assign({}, priorPeriod, { label: '', summary: true, includeBudget: false, accountId, useDefaultAccount: false })
        try { previous = await http.request('/personal/accounting/overview?' + http.query(previousQuery)) }
        catch (failure) { compareError = '上一周期数据加载失败：' + (failure.message || '请稍后重试') }
        if (requestId !== this.requestId) return
      }
      const accounts = [{ id: '', name: '全部账本' }].concat(overview.accounts || [])
      const budget = overview.budget || { total: 0, spent: 0, items: [] }
      budget.remaining = (Math.round(Number(budget.total) * 100) - Math.round(Number(budget.spent) * 100)) / 100
      budget.percent = Number(budget.total) > 0 ? Math.min(100, Math.round(Number(budget.spent) / Number(budget.total) * 100)) : 0
      budget.totalText = money(budget.total); budget.spentText = money(budget.spent); budget.remainingText = money(budget.remaining)
      const income = Number(overview.income) || 0, expense = Number(overview.expense) || 0
      overview.incomeText = money(income); overview.expenseText = money(expense); overview.netAssetsText = money(overview.netAssets)
      overview.surplusText = money((Math.round(income * 100) - Math.round(expense * 100)) / 100)
      overview.budget = budget
      if (previous) { previous.incomeText = money(previous.income); previous.expenseText = money(previous.expense); previous.incomeChange = changeText(income, previous.income); previous.expenseChange = changeText(expense, previous.expense) }
      this.setData({ overview, previous, compareError, chart: chartRows(overview.spending), accounts, accountId, accountIndex: Math.max(0, accounts.findIndex(item => item.id === accountId)) }, () => this.drawPie(requestId))
    } catch (failure) { if (requestId === this.requestId) { this.setData({ overview: null, previous: null, chart: [] }); ui.error(this, failure) } } finally { if (requestId === this.requestId) this.setData({ loading: false }) }
  },
})
