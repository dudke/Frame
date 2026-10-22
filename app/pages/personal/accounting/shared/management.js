const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const titles = { accounts: '我的账户', categories: '分类与预算', currencies: '汇率维护', templates: '快捷模板' }
module.exports = function management(section) {
  const resource = 'accounting-' + section
  const base = '/personal/accounting/'
  return {
    data: { section, title: titles[section], items: [], page: 0, total: 0, draft: null, loading: false, saving: false, ready: false, error: '', month: ui.month(), budgetRows: [], budgetVersion: null, budgetHistory: [], budgetTemplates: [], templateName: '', canCreate: false, canUpdate: false, canDelete: false, canQuick: false, accounts: [], accountIndex: 0, categoryOptions: [], currencyOptions: [], parentOptions: [], parentIndex: 0, categoryIndex: 0, currencyIndex: 0 },
    onShow() {
      if (!session.guard(resource + ':read')) return
      this.setData({ canCreate: session.can(resource + ':create'), canUpdate: session.can(resource + ':update'), canDelete: section !== 'currencies' && session.can(resource + ':delete'), canQuick: session.can('accounting:create') })
      pageState.show(this, 'accounting', () => this.load(true))
    },
    async load(reset) {
      if (this.data.loading) return
      this.setData({ loading: true, error: '' })
      try {
        if (section === 'categories') {
          const selectedMonth = this.data.month
          const [result,templates] = await Promise.all([http.request(base + 'budgets?' + http.query(ui.monthRange(selectedMonth))),http.request(base + 'budget-templates')])
          if (selectedMonth !== this.data.month) return
          const rows = result.categories
          this.setData({ items: rows, total: rows.length, budgetVersion: result.version, budgetRows: rows.filter(item => !item.parentId && item.kind === 'expense').map(item => ({ categoryId: item.id, name: item.name, amount: (result.items.find(value => value.categoryId === item.id) || {}).amount || 0, spent: (result.spent.find(value => value.categoryId === item.id) || {}).amount || 0 })) })
          this.setData({ budgetTemplates: templates })
        } else {
          const page = reset ? 1 : this.data.page + 1
          const [result,templateContext,captureContext] = await Promise.all([
            http.request(base + (section === 'templates' ? 'templates/page' : section) + '?' + http.query({ page, pageSize: 20 })),
            section==='templates'&&reset?http.request(base+'templates/context'):Promise.resolve(null),
            section==='templates'&&reset&&this.data.canQuick?http.request(base+'capture-context'):Promise.resolve(null),
          ])
          pageState.rows(this,result.items,reset,{total:result.total,page})
          if(templateContext)this.templateContext=templateContext
          if(captureContext)this.setData({accounts:captureContext.accounts})
        }
        this.setData({ ready: true })
      } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
    },
    onReachBottom() { if (section !== 'categories' && this.data.items.length < this.data.total) this.load(false) },
    more() { this.onReachBottom() },
    create() { this.setData({ draft: { name: '', kind: 'expense', openingBalance: 0, monthlyBudget: 0, parentId: '', code: '', decimals: 2, quotedRate: 1, quoteDirection: 'foreign-to-cny', currency: 'CNY', amount: '', categoryId: '', tags: '' }, error: '' }); this.prepareOptions() },
    async edit(event) {
      if (this.data.saving) return
      try {
        const item = this.data.items.find(value => value.id === event.currentTarget.dataset.id)
        const detail = section === 'categories' ? item : await http.request(base + section + '/' + item.id)
        const draft = Object.assign({}, detail, section === 'templates' ? detail.content : {}, { version: detail.updatedAt || detail.createdAt })
        this.setData({ draft }); this.prepareOptions()
      } catch (failure) { ui.error(this, failure) }
    },
    cancel() { this.setData({ draft: null }) },
    input(event) { this.setData({ ['draft.' + event.currentTarget.dataset.field]: event.detail.value }) },
    kind(event) { this.setData({ 'draft.kind': event.currentTarget.dataset.kind, 'draft.categoryId': '', 'draft.parentId': '' }); this.prepareOptions() },
    prepareOptions() {
      const draft = this.data.draft
      if (!draft) return
      const parentOptions = [{ id: '', name: '无上级分类' }].concat(this.data.items.filter(item => !item.parentId && item.kind === draft.kind && item.id !== draft.id))
      const context = this.templateContext || { categories: [], currencies: [] }
      const categoryOptions = [{ id: '', name: '请选择分类' }].concat(context.categories.filter(item => item.kind === draft.kind))
      const currencyOptions = context.currencies
      this.setData({ parentOptions, categoryOptions, currencyOptions, parentIndex: Math.max(0, parentOptions.findIndex(item => item.id === draft.parentId)), categoryIndex: Math.max(0, categoryOptions.findIndex(item => item.id === draft.categoryId)), currencyIndex: Math.max(0, currencyOptions.findIndex(item => item.code === draft.currency)) })
    },
    pick(event) {
      const field = event.currentTarget.dataset.field
      const source = field === 'parentId' ? this.data.parentOptions : field === 'categoryId' ? this.data.categoryOptions : this.data.currencyOptions
      const selected = source[Number(event.detail.value)]
      if (!selected) return
      this.setData({ ['draft.' + field]: selected[field === 'currency' ? 'code' : 'id'] })
      this.prepareOptions()
    },
    direction(event) { this.setData({ 'draft.quoteDirection': event.detail.value ? 'cny-to-foreign' : 'foreign-to-cny' }) },
    async save() {
      if (this.data.saving || !this.data.draft) return
      const draft = Object.assign({}, this.data.draft)
      if (!draft.name || !draft.name.trim()) return this.setData({ error: '请填写名称' })
      const numeric = section === 'accounts' ? ['openingBalance'] : section === 'categories' ? ['monthlyBudget'] : section === 'currencies' ? ['quotedRate', 'decimals'] : ['amount']
      for (const field of numeric) { if (!Number.isFinite(Number(draft[field]))) return this.setData({ error: '请填写正确数值' }); draft[field] = Number(draft[field]) }
      if (section === 'categories') draft.parentId = draft.parentId || null
      this.setData({ saving: true, error: '' })
      try { await http.request(base + section + (draft.id ? '/' + draft.id : ''), { method: draft.id ? 'PUT' : 'POST', data: draft }); this.setData({ draft: null }); await this.load(true); wx.showToast({ title: '已保存' }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    async remove(event) {
      if (this.data.saving) return
      const item = this.data.items.find(value => value.id === event.currentTarget.dataset.id)
      if (!await ui.confirm('删除“' + item.name + '”？')) return
      this.setData({ saving: true, error: '' })
      try { await http.request(base + section + '/' + item.id + '?version=' + encodeURIComponent(item.updatedAt || item.createdAt), { method: 'DELETE' }); await this.load(true) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    async month(event) { if (this.data.saving || this.data.loading) return; this.setData({ month: event.detail.value, budgetHistory: [] }); await this.load(true) },
    budgetInput(event) { this.setData({ ['budgetRows[' + event.currentTarget.dataset.index + '].amount']: event.detail.value }) },
    async saveBudget() {
      if (this.data.saving || !this.data.ready) return
      const items = this.data.budgetRows.map(item => ({ categoryId: item.categoryId, amount: Number(item.amount) }))
      if (items.some(item => !Number.isFinite(item.amount) || item.amount < 0)) return this.setData({ error: '预算必须是有效非负金额' })
      this.setData({ saving: true, error: '' })
      try { await http.request(base + 'budgets', { method: 'POST', data: { month: this.data.month, version: this.data.budgetVersion, items } }); await this.load(true); wx.showToast({ title: '预算已保存' }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    async history(event) {
      if (this.historyLoading) return
      this.historyLoading = true
      const append = event && event.currentTarget.dataset.more
      const page = append ? (this.historyPage || 1) + 1 : 1
      try { const result = await http.request(base + 'budgets/history?' + http.query({ page, pageSize: 20 })); this.historyPage = page; this.setData({ budgetHistory: append ? this.data.budgetHistory.concat(result.items) : result.items, historyTotal: result.total }) } catch (failure) { ui.error(this, failure) } finally { this.historyLoading = false }
    },
    templateName(event) { this.setData({ templateName: event.detail.value }) },
    async saveBudgetTemplate() {
      if (this.data.saving || !this.data.templateName.trim()) return
      this.setData({ saving: true, error: '' })
      try { await http.request(base + 'budget-templates', { method: 'POST', data: { name: this.data.templateName.trim(), type: 'budget', items: this.data.budgetRows.map(item => ({ categoryId: item.categoryId, amount: Number(item.amount) })) } }); this.setData({ templateName: '' }); await this.load(true) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    applyBudgetTemplate(event) {
      const template = this.data.budgetTemplates.find(item => item.id === event.currentTarget.dataset.id)
      this.setData({ budgetRows: this.data.budgetRows.map(item => Object.assign({}, item, { amount: (template.content.items.find(value => value.categoryId === item.categoryId) || {}).amount || 0 })) })
    },
    async removeBudgetTemplate(event) {
      if (this.data.saving || !await ui.confirm('删除此预算模板？')) return
      const template = this.data.budgetTemplates.find(item => item.id === event.currentTarget.dataset.id)
      this.setData({ saving: true })
      try { await http.request(base + 'budget-templates/' + template.id + '?version=' + encodeURIComponent(template.updatedAt), { method: 'DELETE' }); await this.load(true) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    account(event) { this.setData({ accountIndex: Number(event.detail.value) }) },
    async quick(event) {
      if (this.data.saving || !this.data.accounts.length) return
      const template = this.data.items.find(item => item.id === event.currentTarget.dataset.id)
      const accountId = this.data.accounts[this.data.accountIndex].id
      if (!await ui.confirm('使用“' + template.name + '”记一笔？')) return
      this.setData({ saving: true, error: '' })
      if (!this.quickPending) this.quickPending = { id: template.id, accountId, clientRequestId: ui.uuid() }
      try { const pending = this.quickPending; await http.request(base + 'quick/' + pending.id, { method: 'POST', data: { accountId: pending.accountId, clientRequestId: pending.clientRequestId, source: 'app' } }); this.quickPending = null; wx.showToast({ title: '记账成功' }) } catch (failure) { if (failure.status && failure.status < 500) this.quickPending = null; ui.error(this, failure); if (this.quickPending) this.setData({ error: failure.message + '。再次记账将重试原模板与账户。' }) } finally { this.setData({ saving: false }) }
    },
  }
}
