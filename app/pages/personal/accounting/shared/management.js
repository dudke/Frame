const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const categoryView = require('./categories')
const titles = { accounts: '我的账户', categories: '分类与预算', currencies: '汇率维护', templates: '快捷模板' }
module.exports = function management(section) {
  const resource = 'accounting-' + section
  const base = '/personal/accounting/'
  return {
    data: { section, title: titles[section], items: [], page: 0, total: 0, draft: null, loading: false, saving: false, ready: false, error: '', month: ui.month(), budgetRows: [], budgetVersion: null, groups: [], expanded: {}, budgetTotal: 0, budgetAllocated: '0', budgetRemaining: '0', budgetDraft: null, canCreate: false, canUpdate: false, canDelete: false, accounts: [], accountIndex: 0, categoryOptions: [], categorySearch: '', categoryMatches: [], categorySelecting: false, currencyOptions: [], parentOptions: [], parentIndex: 0, categoryIndex: 0, currencyIndex: 0 },
    onShow() {
      if (!session.guard(resource + ':read')) return
      this.setData({ canShare: section === "accounts" && session.can("accounting-accounts:share"), canCreate: session.can(resource + ':create'), canUpdate: session.can(resource + ':update'), canDelete: section !== 'currencies' && session.can(resource + ':delete') })
      if (section === 'categories' && this.data.month !== ui.month()) { this.setData({ month: ui.month() }); this._loadedAt = 0 }
      pageState.show(this, 'accounting', () => this.load(true))
    },
    inviteSharing() { wx.navigateTo({ url: "/pages/personal/accounting/sharing/index" }) },
    async load(reset) {
      if (this.data.loading) return
      this.setData({ loading: true, error: '' })
      try {
        if (section === 'categories') {
          const selectedMonth = this.data.month
          const result = await http.request(base + 'budgets?' + http.query(Object.assign(ui.monthRange(selectedMonth), { recurring: true })))
          if (selectedMonth !== this.data.month) return
          const rows = result.categories
          const budgetRows = rows.filter(item => !item.parentId && item.kind === 'expense').map(item => ({ categoryId: item.id, name: item.name, amount: (result.items.find(value => value.categoryId === item.id) || {}).amount || 0, spent: (result.spent.find(value => value.categoryId === item.id) || {}).amount || 0 }))
          this.setData({ items: rows, total: rows.length, budgetVersion: result.version, budgetRows, budgetTotal: result.total, groups: categoryView.groups(rows, this.data.expanded) })
          this.budgetSummary()

        } else {
          const page = reset ? 1 : this.data.page + 1
          const [result,templateContext] = await Promise.all([
            http.request(base + (section === 'templates' ? 'templates/page' : section) + '?' + http.query({ page, pageSize: 20 })),
            section==='templates'&&reset?http.request(base+'templates/context'):Promise.resolve(null),
          ])
          pageState.rows(this,result.items,reset,{total:result.total,page})
          if(templateContext)this.templateContext=templateContext
        }
        this.setData({ ready: true })
      } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
    },
    onReachBottom() { if (section !== 'categories' && this.data.items.length < this.data.total) this.load(false) },
    more() { this.onReachBottom() },
    create() { if (!this.data.canCreate || this.data.saving) return; this.setData({ draft: { name: '', kind: 'expense', openingBalance: 0, monthlyBudget: 0, parentId: '', code: '', decimals: 2, quotedRate: 1, quoteDirection: 'foreign-to-cny', currency: 'CNY', amount: '', categoryId: '', tags: '' }, error: '', categorySearch:'', categorySelecting:false }); this.prepareOptions() },
    async edit(event) {
      if (this.data.saving) return
      try {
        const item = this.data.items.find(value => value.id === event.currentTarget.dataset.id)
        if (!item || item.readOnly || (section === 'categories' && item.isDefault) || !this.data.canUpdate) return
        const detail = section === 'categories' ? item : await http.request(base + section + '/' + item.id)
        const draft = Object.assign({}, detail, section === 'templates' ? detail.content : {}, { version: detail.updatedAt || detail.createdAt })
        this.setData({ draft, categorySearch:'', categorySelecting:false }); this.prepareOptions()
      } catch (failure) { ui.error(this, failure) }
    },
    cancel() { if (!this.data.saving) this.setData({ draft: null }) },
    noop() {},
    toggleCategory(event) { const id = event.currentTarget.dataset.id; const expanded = Object.assign({}, this.data.expanded, { [id]: !this.data.expanded[id] }); this.setData({ expanded, groups: categoryView.groups(this.data.items, expanded) }) },
    async setDefault(event) {
      if (this.data.saving || !this.data.canUpdate) return
      this.setData({ saving: true, error: '' })
      try { await http.request(base + 'accounts/' + event.currentTarget.dataset.id + '/default', { method: 'PUT' }); await this.load(true); wx.showToast({ title: '已设为默认账本' }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    input(event) { this.setData({ ['draft.' + event.currentTarget.dataset.field]: event.detail.value }) },
    kind(event) { this.setData({ 'draft.kind': event.currentTarget.dataset.kind, 'draft.categoryId': '', 'draft.parentId': '' }); this.prepareOptions() },
    prepareOptions() {
      const draft = this.data.draft
      if (!draft) return
      const parentOptions = [{ id: '', name: '无上级分类' }].concat(this.data.items.filter(item => !item.parentId && item.kind === draft.kind && item.id !== draft.id))
      const context = this.templateContext || { categories: [], currencies: [] }
      const rows = context.categories.filter(item => item.kind === draft.kind)
      const categoryOptions = [{ id: '', name: '请选择分类' }]
      const append = (item, depth, ancestors) => {
        categoryOptions.push(Object.assign({},item,{depth,path:ancestors.concat(item.name).join(' / ')}))
        rows.filter(child=>child.parentId===item.id).forEach(child=>append(child,depth+1,ancestors.concat(item.name)))
      }
      rows.filter(item=>!item.parentId||!rows.some(parent=>parent.id===item.parentId)).forEach(item=>append(item,0,[]))
      if (draft.categoryId && !categoryOptions.some(item => item.id === draft.categoryId)) categoryOptions.push({ id: draft.categoryId, name: '原分类（保留）' })
      const currencyOptions = context.currencies
      this.setData({ parentOptions, categoryOptions, currencyOptions, parentIndex: Math.max(0, parentOptions.findIndex(item => item.id === draft.parentId)), categoryIndex: Math.max(0, categoryOptions.findIndex(item => item.id === draft.categoryId)), currencyIndex: Math.max(0, currencyOptions.findIndex(item => item.code === draft.currency)) }); this.filterCategories()
    },
    toggleCategorySelect(){this.setData({categorySelecting:!this.data.categorySelecting,categorySearch:''});this.filterCategories()},
    categorySearch(event){this.setData({categorySearch:event.detail.value});this.filterCategories()},
    filterCategories(){const query=this.data.categorySearch.trim().toLowerCase();this.setData({categoryMatches:this.data.categoryOptions.filter(item=>item.id&&(!query||(item.path||item.name).toLowerCase().includes(query)))})},
    selectCategory(event){if(this.data.saving)return;this.setData({'draft.categoryId':event.currentTarget.dataset.id,categorySelecting:false});this.prepareOptions()},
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
      if (this.data.saving || !this.data.draft || !this.data[this.data.draft.id ? 'canUpdate' : 'canCreate']) return
      const draft = Object.assign({}, this.data.draft)
      if (!draft.name || !draft.name.trim()) return this.setData({ error: '请填写名称' })
      const numeric = section === 'accounts' ? ['openingBalance'] : section === 'categories' ? ['monthlyBudget'] : section === 'currencies' ? ['quotedRate', 'decimals'] : ['amount']
      for (const field of numeric) { if (!Number.isFinite(Number(draft[field]))) return this.setData({ error: '请填写正确数值' }); draft[field] = Number(draft[field]) }
      let payload = { name: draft.name.trim(), version: draft.version || null }
      if (section === 'accounts') Object.assign(payload, { openingBalance: draft.openingBalance })
      if (section === 'categories') Object.assign(payload, { kind: draft.kind, parentId: draft.parentId || null, monthlyBudget: draft.kind === 'expense' ? draft.monthlyBudget : 0 })
      if (section === 'currencies') {
        if (!/^[A-Za-z]{3}$/.test(draft.code) || draft.quotedRate <= 0 || !Number.isInteger(draft.decimals) || draft.decimals < 0 || draft.decimals > 2) return this.setData({ error: '请填写三位币种编码、有效报价和 0 至 2 位精度' })
        Object.assign(payload, { code: draft.code.toUpperCase(), decimals: draft.decimals, quotedRate: draft.quotedRate, quoteDirection: draft.quoteDirection })
      }
      if (section === 'templates') {
        if (!draft.categoryId || draft.amount <= 0) return this.setData({ error: '请选择分类并填写有效金额' })
        Object.assign(payload, { kind: draft.kind, categoryId: draft.categoryId, currency: draft.currency, amount: draft.amount, tags: draft.tags })
      }
      this.setData({ saving: true, error: '' })
      try { await http.request(base + section + (draft.id ? '/' + draft.id : ''), { method: draft.id ? 'PUT' : 'POST', data: payload }); this.setData({ draft: null }); await this.load(true); wx.showToast({ title: '已保存' }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    async remove(event) {
      if (this.data.saving) return
      const item = this.data.items.find(value => value.id === event.currentTarget.dataset.id)
      if (!item || item.readOnly || (section === 'categories' && item.isDefault) || !this.data.canDelete) return
      if (!await ui.confirm('删除“' + item.name + '”？')) return
      this.setData({ saving: true, error: '' })
      try { await http.request(base + section + '/' + item.id + '?version=' + encodeURIComponent(item.updatedAt || item.createdAt), { method: 'DELETE' }); await this.load(true) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
    budgetSummary() {
      const source = this.data.budgetDraft || { total: this.data.budgetTotal, rows: this.data.budgetRows }
      const cents = value => Math.round((Number(value) || 0) * 100)
      const allocated = source.rows.reduce((sum, row) => sum + cents(row.amount), 0)
      const moneyText = value => value % 100 ? (value / 100).toFixed(2) : String(value / 100)
      this.setData({ budgetAllocated: moneyText(allocated), budgetRemaining: moneyText(cents(source.total) - allocated) })
    },
    openBudget() { if (this.data.canUpdate && this.data.ready) { this.setData({ budgetDraft: { total: this.data.budgetTotal, rows: this.data.budgetRows.map(row => Object.assign({}, row)) }, error: '' }); this.budgetSummary() } },
    closeBudget() { if (!this.data.saving) { this.setData({ budgetDraft: null }); this.budgetSummary() } },
    budgetInput(event) { const index = event.currentTarget.dataset.index; this.setData({ [index === undefined ? 'budgetDraft.total' : 'budgetDraft.rows[' + index + '].amount']: event.detail.value }); this.budgetSummary() },
    async saveBudget() {
      if (this.data.saving || !this.data.budgetDraft || !this.data.canUpdate) return
      const money = value => /^\d+(\.\d{1,2})?$/.test(String(value)) && Number(value) <= 999999999999.99
      const draft = this.data.budgetDraft
      if (!money(draft.total) || draft.rows.some(row => !money(row.amount))) return this.setData({ error: '预算请输入最多两位小数的非负金额' })
      if (Number(this.data.budgetRemaining) < 0) return this.setData({ error: '分类预算之和不能超过总预算' })
      const items = draft.rows.map(item => ({ categoryId: item.categoryId, amount: Number(item.amount) }))
      this.setData({ saving: true, error: '' })
      try { await http.request(base + 'budgets', { method: 'POST', data: { month: this.data.month, recurring: true, total: Number(draft.total), version: this.data.budgetVersion, items } }); this.setData({ budgetDraft: null }); await this.load(true); wx.showToast({ title: '预算已保存' }) } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
    },
  }
}
