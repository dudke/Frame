// 页面路由 /personal/accounting/entries
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
module.exports = {
  data: { id: '', kind: 'expense', amount: '', currency: 'CNY', accountId: '', toAccountId: '', categoryId: '', date: '', time: '', remark: '', content: '', merchant: '', tags: '', attachments: [], files: [], accounts: [], categories: [], filteredCategories: [], currencies: [], accountIndex: 0, toAccountIndex: 0, categoryIndex: 0, currencyIndex: 0, saving: false, ready: false, error: '', editable: false, canDelete: false, version: '', clientRequestId: '', maxUploadMB: 0, newAccount: '', newCategory: '' },
  async onLoad(options) {
    const id = options.id || ''
    if (!session.guard(id ? 'accounting:read' : 'accounting:create')) return
    const now = new Date()
    this.setData({ id, editable: session.can(id ? 'accounting:update' : 'accounting:create'), canDelete: !!id && session.can('accounting:delete'), clientRequestId: ui.uuid(), date: ui.date(), time: String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0') })
    try {
      const [item,context]=await Promise.all([
        id?http.request('/personal/accounting/'+id):Promise.resolve(null),
        this.data.editable?http.request('/personal/accounting/capture-context'+(id?'/'+id:'')):Promise.resolve(null),
      ])
      if (item) {
        const date = new Date(item.occurredAt)
        this.originalOccurredAt = item.occurredAt
        this.setData(Object.assign({}, item, { amount: String(item.amount), date: ui.date(item.occurredAt), time: String(date.getHours()).padStart(2, '0') + ':' + String(date.getMinutes()).padStart(2, '0'), version: item.updatedAt || item.createdAt }))
      }
      if (context) {
        const accounts = context.accounts
        const currencies = context.currencies || []
        this.setData({ accounts, categories: context.categories, currencies, maxUploadMB: context.maxUploadMB,
          accountId: this.data.accountId || context.selectedAccountId || (accounts[0] || {}).id || '',
          currency: id ? this.data.currency : context.selectedCurrency || 'CNY' })
        this.sync()
      }
      this.setData({ ready: true })
    } catch (failure) { ui.error(this, failure) }
  },
  sync() {
    const filteredCategories = [{ id: '', name: '请选择分类' }].concat(this.data.categories.filter(item => item.kind === this.data.kind))
    this.setData({ filteredCategories, accountIndex: Math.max(0, this.data.accounts.findIndex(item => item.id === this.data.accountId)), toAccountIndex: Math.max(0, this.data.accounts.findIndex(item => item.id === this.data.toAccountId)), categoryIndex: Math.max(0, filteredCategories.findIndex(item => item.id === this.data.categoryId)), currencyIndex: Math.max(0, this.data.currencies.findIndex(item => item.code === this.data.currency)) })
  },
  input(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  kind(event) { this.setData({ kind: event.currentTarget.dataset.kind, categoryId: '' }); this.sync() },
  picker(event) {
    const field = event.currentTarget.dataset.field
    const index = Number(event.detail.value)
    const source = field === 'currency' ? this.data.currencies : field === 'categoryId' ? this.data.filteredCategories : this.data.accounts
    this.setData({ [field]: source[index][field === 'currency' ? 'code' : 'id'] }); this.sync()
  },
  date(event) { this.changedTime = true; this.setData({ date: event.detail.value }) },
  time(event) { this.changedTime = true; this.setData({ time: event.detail.value }) },
  async attach() { try { const all = this.data.files.concat(await ui.chooseFiles()); if (all.reduce((total, file) => total + file.size, 0) > this.data.maxUploadMB * 1048576) throw new Error('附件总大小超过组织限制'); this.setData({ files: all }) } catch (failure) { ui.error(this, failure) } },
  async photos() { try { const all = this.data.files.concat(await ui.choosePhotos()); if (all.reduce((total, file) => total + file.size, 0) > this.data.maxUploadMB * 1048576) throw new Error('附件总大小超过组织限制'); this.setData({ files: all }) } catch (failure) { ui.error(this, failure) } },
  removeFile(event) { this.setData({ files: this.data.files.filter((file, index) => index !== Number(event.currentTarget.dataset.index)) }) },
  removeAttachment(event) { this.setData({ attachments: this.data.attachments.filter(item => item.id !== event.currentTarget.dataset.id) }) },
  async preview(event) { const file = this.data.attachments.find(item => item.id === event.currentTarget.dataset.id); try { await require('../../../../services/files').open('/personal/accounting/attachments/' + file.id, file.fileName) } catch (failure) { ui.error(this, failure) } },
  async addAccount() { await this.addSetting('accounts', this.data.newAccount) },
  async addCategory() { await this.addSetting('categories', this.data.newCategory) },
  async addSetting(type, name) {
    if (this.data.saving || !name.trim()) return
    this.setData({ saving: true, error: '' })
    try {
      const item = await http.request('/personal/accounting/capture' + (this.data.id ? '/' + this.data.id : '') + '/' + type, { method: 'POST', data: { name: name.trim(), kind: this.data.kind } })
      if (type === 'accounts') this.setData({ accounts: this.data.accounts.concat(item), accountId: item.id, newAccount: '' })
      else this.setData({ categories: this.data.categories.concat(item), categoryId: item.id, newCategory: '' })
      this.sync()
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async save() {
    if (this.data.saving || !this.data.ready || !this.data.editable) return
    if (!/^\d+(\.\d{1,2})?$/.test(this.data.amount) || Number(this.data.amount) <= 0 || !this.data.accountId) return this.setData({ error: '请填写正确金额并选择账户' })
    if (this.data.kind === 'transfer' && (!this.data.toAccountId || this.data.toAccountId === this.data.accountId)) return this.setData({ error: '请选择不同的转入账户' })
    this.setData({ saving: true, error: '' })
    try {
      // 失败后锁定首次提交内容 网络重试沿用同一 UUID 与相同载荷
      if (!this.pending) this.pending = {
        fields: { payload: JSON.stringify({ kind: this.data.kind, amount: Number(this.data.amount), currency: this.data.currency, accountId: this.data.accountId, toAccountId: this.data.kind === 'transfer' ? this.data.toAccountId : null, categoryId: this.data.kind === 'transfer' ? null : this.data.categoryId || null, occurredAt: this.originalOccurredAt && !this.changedTime ? this.originalOccurredAt : new Date(this.data.date + 'T' + this.data.time + ':00').toISOString(), remark: this.data.remark, content: this.data.content, merchant: this.data.merchant, tags: this.data.tags, source: 'app', clientRequestId: this.data.clientRequestId, version: this.data.version || null }), retainedAttachmentIds: this.data.attachments.map(file => file.id) },
        files: this.data.files.slice(),
      }
      await http.multipart('/personal/accounting/capture' + (this.data.id ? '/' + this.data.id : ''), this.pending.fields, this.pending.files, this.data.id ? 'PUT' : 'POST')
      wx.showToast({ title: '流水已保存' }); wx.navigateBack()
    } catch (failure) { if (failure.status && failure.status < 500) this.pending = null; ui.error(this, failure); if (this.pending) this.setData({ error: failure.message + '。再次保存将重试原提交内容。' }) } finally { this.setData({ saving: false }) }
  },
  async remove() { if (this.data.saving || !await ui.confirm('删除这笔流水？账户余额将同步更新。')) return; this.setData({ saving: true }); try { await http.request('/personal/accounting/entries/' + this.data.id + '?version=' + encodeURIComponent(this.data.version), { method: 'DELETE' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) } },
}
