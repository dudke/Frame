const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
module.exports = {
  data: { id: '', title: '', content: '', tags: '', isPinned: false, version: '', notebookId: '0', originalNotebookId: '0', attachments: [], files: [], books: [], bookIndex: 0, saving: false, loading: false, ready: false, error: '', editable: false, canDelete: false, canMove: false, canHistory: false, maxUploadBytes: 0, tagOptions: [], tagRows: [], tagKeyword: '', tagPage: 0, tagMore: false, tagLoading: false, tagError: '' },
  async onLoad(options) {
    const id = options.id || ''
    if (!session.guard(id ? 'notes:read' : 'notes:create')) return
    this.setData({ id, notebookId: options.notebookId || '0', editable: session.can(id ? 'notes:update' : 'notes:create'), canDelete: !!id && session.can('notes:delete'), canMove: !!id && session.can('notes:move'), canHistory: !!id && session.can('note-history:read'), loading: true })
    try {
      const [item,optionsData,result]=await Promise.all([
        id?http.request('/personal/notes/'+id):Promise.resolve(null),
        session.can('notes:read')?http.request('/personal/notes/options'):Promise.resolve(null),
        session.can('notebooks:read')?http.request('/personal/notes/notebooks'):Promise.resolve(null),
      ])
      if (this.disposed) return
      const patch=item?Object.assign({},item,{tags:item.tags.join(','),notebookId:String(item.notebookId||'0'),originalNotebookId:String(item.notebookId||'0')}):{}
      if(optionsData){patch.maxUploadBytes=Number(optionsData.maxUploadBytes);const tags=(patch.tags||this.data.tags).split(',');patch.tagOptions=optionsData.tags.map(id=>({id,name:optionsData.tagNames[id]||id,selected:tags.indexOf(id)>=0}))}
      if(result){patch.books=[{id:'0',name:'默认便签本'}].concat(result.books);patch.bookIndex=Math.max(0,patch.books.findIndex(book=>String(book.id)===(patch.notebookId||this.data.notebookId)))}
      this.setData(patch)
      this.setData({ ready: true })
      this.tagRows()
      if (this.data.editable) this.searchTags()
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  input(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  tag(event) {
    if (!this.data.editable || this.data.saving) return
    const id = event.currentTarget.dataset.id
    const tagOptions = this.data.tagOptions.map(item => item.id === id ? Object.assign({}, item, { selected: !item.selected }) : item)
    if (tagOptions.filter(item => item.selected).length > 20) return this.setData({ tagError: '最多选择二十个标签' })
    this.setData({ tagOptions, tags: tagOptions.filter(item => item.selected).map(item => item.id).join(','), tagKeyword: '', tagError: '' })
    this.tagRows()
  },
  tagInput(event) { this.tagRevision = (this.tagRevision || 0) + 1; this.setData({ tagKeyword: event.detail.value, tagMore: false, tagLoading: false }); this.tagRows() },
  tagRows() { const keyword = this.data.tagKeyword.trim().toLocaleLowerCase(); this.setData({ tagRows: this.data.tagOptions.filter(item => (this.data.editable || item.selected) && (!keyword || item.name.toLocaleLowerCase().includes(keyword))), tagExists: this.data.tagOptions.some(item => item.name.trim().toLocaleLowerCase() === keyword) }) },
  async searchTags(event) {
    if (!this.data.editable) return
    const append = !!(event && event.currentTarget && event.currentTarget.dataset.more)
    if (append && (this.data.tagLoading || !this.data.tagMore)) return
    const revision = this.tagRevision = (this.tagRevision || 0) + 1
    const page = append ? this.data.tagPage + 1 : 1, keyword = this.data.tagKeyword.trim()
    this.setData({ tagLoading: true, tagError: '' })
    try {
      const rows = await http.request('/dorp/dictionary%3Anote_label?' + http.query({ consumer: 'notes', action: this.data.id ? 'update' : 'create', keyword, page, pageSize: 20 }))
      if (this.disposed || revision !== this.tagRevision) return
      const known = new Map(this.data.tagOptions.map(item => [item.id, item]))
      rows.forEach(item => { const previous = known.get(item.code); known.set(item.code, { id: item.code, name: item.name, selected: !!(previous && previous.selected) }) })
      this.setData({ tagOptions: Array.from(known.values()), tagPage: page, tagMore: rows.length === 20 })
      this.tagRows()
    } catch (failure) { if (!this.disposed && revision === this.tagRevision) this.setData({ tagError: failure.message }) }
    finally { if (!this.disposed && revision === this.tagRevision) this.setData({ tagLoading: false }) }
  },
  async addTag() {
    const name = this.data.tagKeyword.trim()
    if (!this.data.editable || this.data.saving || this.data.tagLoading || !name) return
    if (name.length > 100) return this.setData({ tagError: '标签名称最多一百字' })
    if (this.data.tagOptions.filter(item => item.selected).length >= 20) return this.setData({ tagError: '最多选择二十个标签' })
    this.setData({ saving: true, tagError: '' })
    try {
      // 先查询已有名称，再复用 Web 的个人字典接口；编码始终由 UUID 生成。
      let existing = this.data.tagOptions.find(item => item.name === name), page = 1
      while (!existing) {
        const rows = await http.request('/dorp/dictionary%3Anote_label?' + http.query({ consumer: 'notes', action: this.data.id ? 'update' : 'create', keyword: name, page, pageSize: 20 }))
        const match = rows.find(item => item.name === name)
        if (match) existing = { id: match.code, name: match.name }
        if (existing || rows.length < 20) break
        page += 1
      }
      if (!existing) {
        existing = this.pendingTag && this.pendingTag.name === name ? this.pendingTag : { id: ui.uuid(), name }
        this.pendingTag = existing
        await http.request('/personal/dictionaries/note_label', { method: 'PUT', data: { code: existing.id, name, enabled: true, sort: 0, spaceId: null, action: this.data.id ? 'update' : 'create' } })
      }
      this.pendingTag = null
      if (this.disposed) return
      const tagOptions = this.data.tagOptions.filter(item => item.id !== existing.id).concat(Object.assign({}, existing, { selected: true }))
      this.setData({ tagOptions, tags: tagOptions.filter(item => item.selected).map(item => item.id).join(','), tagKeyword: '' })
      this.tagRows()
    } catch (failure) { if (!this.disposed) this.setData({ tagError: failure.message }) }
    finally { if (!this.disposed) this.setData({ saving: false }) }
  },
  async photos() { if (!this.data.editable || this.data.saving) return; try { const all = this.data.files.concat(await ui.chooseAttachments()); if (this.data.maxUploadBytes && all.reduce((total, file) => total + file.size, 0) > this.data.maxUploadBytes) throw new Error('附件总大小超过组织限制'); this.setData({ files: all }) } catch (failure) { ui.error(this, failure) } },
  pin(event) { this.setData({ isPinned: event.detail.value }) },
  book(event) { const bookIndex = Number(event.detail.value); this.setData({ bookIndex, notebookId: String(this.data.books[bookIndex].id) }) },
  close() { if (!this.data.saving) this.triggerEvent('close') },
  history() { if (!this.data.saving && this.data.canHistory) wx.navigateTo({ url: '/pages/personal/notes/history/index?noteId=' + this.data.id }) },
  removeFile(event) { this.setData({ files: this.data.files.filter((file, index) => index !== Number(event.currentTarget.dataset.index)) }) },
  removeAttachment(event) { this.setData({ attachments: this.data.attachments.filter(item => item.id !== event.currentTarget.dataset.id) }) },
  async preview(event) { const file = this.data.attachments.find(item => item.id === event.currentTarget.dataset.id); try { await require('../../../../services/files').open('/personal/notes/attachments/' + file.id, file.fileName) } catch (failure) { ui.error(this, failure) } },
  async save() {
    if (this.data.saving || !this.data.ready || !this.data.editable) return
    if (this.data.tagKeyword.trim()) {
      if (this.data.tagLoading) return this.setData({ tagError: '标签正在加载，请稍后保存' })
      await this.addTag()
      if (this.data.tagError || this.data.tagKeyword.trim() || this.disposed) return
    }
    this.setData({ saving: true, error: '' })
    try {
      await http.multipart('/personal/notes' + (this.data.id ? '/' + this.data.id : ''), { notebookId: this.data.notebookId, title: this.data.title, contentJson: JSON.stringify(this.data.content), tags: this.data.tags, isPinned: this.data.isPinned, version: this.data.version || undefined, retainedAttachmentIds: this.data.attachments.map(file => file.id) }, this.data.files, this.data.id ? 'PUT' : 'POST')
      wx.showToast({ title: '便签已保存' }); this.triggerEvent('saved')
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async move() {
    if (this.data.saving || !this.data.canMove || !this.data.books.length) return
    if (!await ui.confirm('将便签移动到所选便签本？未保存的正文修改不会提交。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '/notebook', { method: 'PUT', data: { notebookId: this.data.notebookId, version: this.data.version } }); this.triggerEvent('saved') } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async remove() {
    if (!this.data.canDelete || this.data.saving || !await ui.confirm('删除这篇便签？历史记录仍会保留。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '?version=' + encodeURIComponent(this.data.version), { method: 'DELETE' }); this.triggerEvent('saved') } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
}
