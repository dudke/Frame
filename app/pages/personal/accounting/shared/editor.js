const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
function formatAmount(value) {
  const [integer, ...fraction] = value.replace(/,/g, '').split('.')
  return [integer.replace(/\B(?=(\d{3})+(?!\d))/g, ','), ...fraction].join('.')
}

module.exports = {
  data: { id: '', kind: 'expense', amount: '', currency: 'CNY', accountId: '', toAccountId: '', categoryId: '', date: '', time: '', remark: '', content: '', merchant: '', tags: '', attachments: [], files: [], accounts: [], categories: [], filteredCategories: [], currencies: [], accountIndex: 0, toAccountIndex: 0, categoryIndex: 0, currencyIndex: 0, saving: false, ready: false, error: '', editable: false, canDelete: false, version: '', clientRequestId: '', maxUploadMB: 0, templates: [], historyTags: [], categoryOpen: false, categoryQuery: '', expandedCategoryId: '', categoryRows: [], categoryGroups: [], categorySearching: false, bodyLoading: true, insertingImages: false },
  async onLoad(options) {
    const id = options.id || ''
    wx.setNavigationBarTitle({title:id?'流水详情':'记一笔'})
    if (!session.guard(id ? 'accounting:read' : 'accounting:create')) return
    this.changedTime = false
    this.bodyImages = Object.create(null)
    const now = new Date()
    this.setData({ id, editable: session.can(id ? 'accounting:update' : 'accounting:create'), canDelete: !!id && session.can('accounting:delete'), clientRequestId: ui.uuid(), date: ui.date(), time: String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0') })
    try {
      const item = id ? await http.request('/personal/accounting/' + id) : null
      if (item) {
        const date = new Date(item.occurredAt)
        this.originalOccurredAt = item.occurredAt
        this.originalCategoryId = item.categoryId
        this.setData(Object.assign({}, item, { amount: formatAmount(String(item.amount)), date: ui.date(item.occurredAt), time: String(date.getHours()).padStart(2, '0') + ':' + String(date.getMinutes()).padStart(2, '0'), version: item.updatedAt || item.createdAt, editable: !item.readOnly && this.data.editable, canDelete: !item.readOnly && this.data.canDelete }))
      }
      if (this.data.editable) {
        const context = await http.request('/personal/accounting/capture-context' + (id ? '/' + id : ''))
        const accounts = context.accounts
        const currencies = context.currencies || []
        this.setData({ accounts, categories: context.categories, currencies, maxUploadMB: context.maxUploadMB, templates: context.templates || [], historyTags: context.historyTags || [],
          accountId: this.data.accountId || (accounts.some(account => account.id === context.selectedAccountId) ? context.selectedAccountId : (accounts[0] || {}).id) || '',
          currency: id ? this.data.currency : context.selectedCurrency || 'CNY' })
        this.sync()
      }
      this.setData({ ready: true }); this.initializeBody()
    } catch (failure) { ui.error(this, failure) }
  },
  sync() {
    const account = this.data.accounts.find(item => item.id === this.data.accountId)
    const choices = this.data.categories.filter(item => item.kind === this.data.kind
      && (item.isOwn || account && item.createdByUserId === account.createdByUserId || item.id === this.originalCategoryId))
    choices.sort((a, b) => Number(b.id === this.originalCategoryId) - Number(a.id === this.originalCategoryId)
      || Number(b.createdByUserId === account?.createdByUserId) - Number(a.createdByUserId === account?.createdByUserId))
    const choicesById = new Map(choices.map(item => [item.id, item]))
    const key = item => JSON.stringify([item.parentId ? choicesById.get(item.parentId)?.name || item.parentId : null, item.name])
    const byPath = new Map()
    for (const item of choices) if (!byPath.has(key(item))) byPath.set(key(item), item)
    const aliases = new Map(choices.map(item => [item.id, byPath.get(key(item)).id]))
    const available = [...byPath.values()].map(item => ({ ...item, parentId: aliases.get(item.parentId) || item.parentId }))
    const byId = new Map(available.map(item => [item.id, item]))
    const filteredCategories = [{ id: '', name: '请选择分类', path: '请选择分类' }].concat(available.map(item => {
      const names = [item.name], visited = new Set([item.id])
      let parent = byId.get(item.parentId)
      while (parent && !visited.has(parent.id)) { visited.add(parent.id); names.unshift(parent.name); parent = byId.get(parent.parentId) }
      return Object.assign({}, item, { path: names.join(' / '), hasChildren: available.some(child => child.parentId === item.id) })
    }))
    if (this.data.id && this.data.categoryId && this.data.categoryId === this.originalCategoryId && !filteredCategories.some(item => item.id === this.data.categoryId)) filteredCategories.push({ id: this.data.categoryId, name: '原分类（保留）', path: '原分类（保留）' })
    else if (!filteredCategories.some(item => item.id === this.data.categoryId)) this.setData({ categoryId: '' })
    const categoryIndex = Math.max(0, filteredCategories.findIndex(item => item.id === this.data.categoryId))
    this.setData({ filteredCategories, accountIndex: Math.max(0, this.data.accounts.findIndex(item => item.id === this.data.accountId)), toAccountIndex: Math.max(0, this.data.accounts.findIndex(item => item.id === this.data.toAccountId)), categoryIndex, currencyIndex: Math.max(0, this.data.currencies.findIndex(item => item.code === this.data.currency)) })
    this.updateCategoryRows()
  },
  updateCategoryRows() {
    const query = this.data.categoryQuery.trim().toLowerCase()
    const all = this.data.filteredCategories.filter(item => item.id)
    if (query) {
      this.setData({ categorySearching: true, categoryRows: all.filter(item => !item.hasChildren && (item.path || item.name).toLowerCase().includes(query)), categoryGroups: [] })
      return
    }
    const categoryGroups = all.filter(item => !item.parentId).map(root => {
      const expanded = this.data.expandedCategoryId === root.id
      return { ...root, expanded, children: expanded ? all.filter(item => item.parentId === root.id) : [] }
    })
    this.setData({ categorySearching: false, categoryRows: [], categoryGroups })
  },
  toggleCategory() { this.setData({ categoryOpen: !this.data.categoryOpen, categoryQuery: '', expandedCategoryId: '' }); this.updateCategoryRows() },
  searchCategory(event) { this.setData({ categoryQuery: event.detail.value }); this.updateCategoryRows() },
  categoryDown(event) {
    const id = event.currentTarget.dataset.id
    this.setData({ expandedCategoryId: this.data.expandedCategoryId === id ? '' : id })
    this.updateCategoryRows()
  },
  chooseCategory(event) {
    if (this.data.saving) return
    const category = this.data.filteredCategories.find(item => item.id === event.currentTarget.dataset.id)
    if (!category || !category.id) return
    if (category.hasChildren) return this.categoryDown(event)
    this.setData({ categoryId: category.id, categoryOpen: false })
    this.sync()
  },
  selectTag(event) {
    if(this.data.saving||!this.data.editable)return
    const tags=this.data.tags.split(/[,，;；\s]+/).filter(Boolean), tag=event.currentTarget.dataset.tag
    if(!tags.includes(tag))tags.push(tag)
    const value=tags.join(', ')
    if(value.length>200)return this.setData({error:'标签总长度不能超过 200 字'})
    this.setData({tags:value})
  },
  input(event) {
    const { field } = event.currentTarget.dataset
    const value = event.detail.value
    if (field !== 'amount') { this.setData({ [field]: value }); return }
    const amount = formatAmount(value)
    this.setData({ amount })
    return amount
  },
  kind(event) { this.setData({ kind: event.currentTarget.dataset.kind, categoryId: '', categoryOpen: false, categoryQuery: '' }); this.sync() },
  picker(event) {
    const field = event.currentTarget.dataset.field
    const index = Number(event.detail.value)
    const source = field === 'currency' ? this.data.currencies : field === 'categoryId' ? this.data.filteredCategories : this.data.accounts
    if (!source[index]) return
    this.setData({ [field]: source[index][field === 'currency' ? 'code' : 'id'], categoryOpen: false, categoryQuery: '' }); this.sync()
  },
  date(event) { this.changedTime = true; this.setData({ date: event.detail.value }) },
  time(event) { this.changedTime = true; this.setData({ time: event.detail.value }) },
  noop() {},
  close() { if (!this.data.saving) wx.navigateBack() },
  editorReady() {
    wx.createSelectorQuery().select('#accounting-body').context(result => { this.bodyEditor = result.context; this.initializeBody() }).exec()
  },
  async initializeBody() {
    if (!this.bodyEditor || !this.data.ready || this.bodyInitialized) return
    this.bodyInitialized = true
    try {
      const ops = [], text = this.data.content || '', pattern = /!\[([^\]]*)\]\(attachment:\/\/(\d+)\)/g
      let offset = 0, match
      while ((match = pattern.exec(text))) {
        if (match.index > offset) ops.push({ insert: text.slice(offset, match.index) })
        const file = this.data.attachments.find(item => item.id === match[2])
        if (file) {
          const path = await require('../../../../services/files').local('/personal/accounting/attachments/' + file.id, file.fileName)
          this.bodyImages[path] = 'attachment://' + file.id
          ops.push({ insert: { image: path } })
        } else ops.push({ insert: match[0] })
        offset = pattern.lastIndex
      }
      if (offset < text.length) ops.push({ insert: text.slice(offset) })
      // 兼容以前只存为附件的照片，在正文末尾展示，保存时统一写入引用。
      for (const file of this.data.attachments.filter(item => /\.(png|jpe?g|gif|webp|bmp)$/i.test(item.fileName))) {
        if (Object.values(this.bodyImages).includes('attachment://' + file.id)) continue
        const path = await require('../../../../services/files').local('/personal/accounting/attachments/' + file.id, file.fileName)
        this.bodyImages[path] = 'attachment://' + file.id
        ops.push({ insert: '\n' }, { insert: { image: path } }, { insert: '\n' })
      }
      if (!ops.length) ops.push({ insert: '\n' })
      await new Promise((resolve, reject) => this.bodyEditor.setContents({ delta: { ops }, success: resolve, fail: reject }))
      this.setData({ bodyLoading: false })
    } catch (failure) { this.bodyInitialized = false; ui.error(this, new Error('正文图片读取失败，请返回后重试')) }
  },
  async photos() {
    if (!this.data.editable || this.data.saving || this.data.bodyLoading || this.data.insertingImages || !this.bodyEditor) return
    this.setData({ insertingImages: true })
    try {
      const body = await this.bodyPayload()
      const remaining = 5 - body.retained.length - body.files.length
      if (remaining <= 0) throw new Error('最多添加五张图片')
      const picked = await ui.choosePhotos(remaining)
      if (body.files.concat(picked).reduce((sum, file) => sum + file.size, 0) > this.data.maxUploadMB * 1048576) throw new Error('图片大小超过上传限制')
      for (const file of picked) {
        const index = this.data.files.length
        this.bodyImages[file.path] = 'attachment-upload://' + index
        await new Promise((resolve, reject) => this.bodyEditor.insertImage({ src: file.path, width: '100%', success: resolve, fail: reject }))
        this.setData({ files: this.data.files.concat(file) })
      }
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ insertingImages: false }) }
  },
  async bodyPayload() {
    if (!this.bodyEditor || this.data.bodyLoading) throw new Error('正文尚未就绪')
    const result = await new Promise((resolve, reject) => this.bodyEditor.getContents({ success: resolve, fail: reject }))
    const retained = new Set(), pendingFiles = [], indexes = new Map()
    const content = (result.delta.ops || []).map(op => {
      if (typeof op.insert === 'string') return op.insert
      const reference = op.insert && this.bodyImages[op.insert.image]
      if (!reference) throw new Error('图片未能保存，请重新插入')
      if (reference.startsWith('attachment://')) { retained.add(reference.slice(13)); return '\n![图片](' + reference + ')\n' }
      const original = Number(reference.split('://')[1])
      if (!indexes.has(original)) { indexes.set(original, pendingFiles.length); pendingFiles.push(this.data.files[original]) }
      return '\n![图片](attachment-upload://' + indexes.get(original) + ')\n'
    }).join('').trimEnd()
    this.data.attachments.filter(file => !/\.(png|jpe?g|gif|webp|bmp)$/i.test(file.fileName)).forEach(file => retained.add(file.id))
    return { content, files: pendingFiles, retained: Array.from(retained) }
  },
  async quick(event) {
    if (this.data.saving || this.data.insertingImages || !this.data.editable || this.data.id || !this.data.accountId) return
    if (this.pending) return this.setData({ error: '上一笔保存结果未确认，请先重试保存' })
    if (this.quickPending && this.quickPending.id !== event.currentTarget.dataset.id) return this.setData({ error: '请先点击原模板重试，确认上次记账结果' })
    const template = this.data.templates.find(item => item.id === event.currentTarget.dataset.id)
    if (!template) return
    this.setData({ saving: true, error: '' })
    if (!this.quickPending) this.quickPending = { id: template.id, accountId: this.data.accountId, clientRequestId: ui.uuid(), source: 'app' }
    try {
      const pending = this.quickPending
      await http.request('/personal/accounting/quick/' + pending.id, { method: 'POST', data: { accountId: pending.accountId, clientRequestId: pending.clientRequestId, source: pending.source } })
      this.quickPending = null
      wx.showToast({ title: '记账成功' }); wx.navigateBack()
    } catch (failure) { if (failure.status && failure.status < 500) this.quickPending = null; ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  removeFile(event) { this.setData({ files: this.data.files.filter((file, index) => index !== Number(event.currentTarget.dataset.index)) }) },
  removeAttachment(event) { this.setData({ attachments: this.data.attachments.filter(item => item.id !== event.currentTarget.dataset.id) }) },
  async preview(event) { const file = this.data.attachments.find(item => item.id === event.currentTarget.dataset.id); try { await require('../../../../services/files').open('/personal/accounting/attachments/' + file.id, file.fileName) } catch (failure) { ui.error(this, failure) } },
  async save() {
    if (this.data.saving || this.data.insertingImages || !this.data.ready || !this.data.editable) return
    const amount = this.data.amount.replace(/,/g, '')
    if (!/^\d+(\.\d{1,2})?$/.test(amount) || Number(amount) <= 0 || !this.data.accountId) return this.setData({ error: '请填写正确金额并选择账户' })
    const selectedCurrency = this.data.currencies.find(item => item.code === this.data.currency)
    if (selectedCurrency && selectedCurrency.decimals === 0 && !/^\d+$/.test(amount)) return this.setData({ error: '当前币种金额不支持小数' })
    if (this.data.kind !== 'transfer' && !this.data.categoryId) return this.setData({ error: '请选择分类' })
    if (this.data.kind === 'transfer' && (!this.data.toAccountId || this.data.toAccountId === this.data.accountId)) return this.setData({ error: '请选择不同的转入账户' })
    if (this.quickPending) return this.setData({ error: '上次快捷记账结果未确认，请点击原模板重试' })
    this.setData({ saving: true, error: '' })
    try {
      const body = this.pending ? null : await this.bodyPayload()
      // 失败后锁定首次提交内容 网络重试沿用同一 UUID 与相同载荷
      if (!this.pending) this.pending = {
        fields: { payload: JSON.stringify({ kind: this.data.kind, amount: Number(amount), currency: this.data.currency, accountId: this.data.accountId, toAccountId: this.data.kind === 'transfer' ? this.data.toAccountId : null, categoryId: this.data.kind === 'transfer' ? null : this.data.categoryId || null, occurredAt: this.originalOccurredAt && !this.changedTime ? this.originalOccurredAt : new Date(this.data.date + 'T' + this.data.time + ':00').toISOString(), remark: this.data.remark, content: body.content, merchant: this.data.merchant, tags: this.data.tags, source: 'app', clientRequestId: this.data.clientRequestId, version: this.data.version || null }), retainedAttachmentIds: body.retained },
        files: body.files,
      }
      await http.multipart('/personal/accounting/capture' + (this.data.id ? '/' + this.data.id : ''), this.pending.fields, this.pending.files, this.data.id ? 'PUT' : 'POST')
      wx.showToast({ title: '流水已保存' }); wx.navigateBack()
    } catch (failure) { if (failure.status && failure.status < 500) this.pending = null; ui.error(this, failure); if (this.pending) this.setData({ error: failure.message + '。再次保存将重试原提交内容。' }) } finally { this.setData({ saving: false }) }
  },
  async remove() { if (!this.data.canDelete || this.data.saving || !await ui.confirm('删除这笔流水？账户余额将同步更新。')) return; this.setData({ saving: true }); try { await http.request('/personal/accounting/entries/' + this.data.id + '?version=' + encodeURIComponent(this.data.version), { method: 'DELETE' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) } },
}
