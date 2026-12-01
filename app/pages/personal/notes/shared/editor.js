const noteBooks = require('../../../../services/note-books')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
module.exports = {
  data: { id: '', title: '', content: '', tags: '', isPinned: false, version: '', notebookId: '0', originalNotebookId: '0', attachments: [], files: [], pendingAttachments: [], books: [], bookIndex: 0, saving: false, pinning: false, loading: false, ready: false, error: '', editable: false, canDelete: false, canMove: false, bodyLoading: true, insertingImages: false, maxUploadBytes: 0, tagOptions: [], tagRows: [], tagKeyword: '', tagPage: 0, tagMore: false, tagLoading: false, tagError: '' },
  async onLoad(options) {
    this.bodyImages = {}
    const id = options.id || ''
    if (!session.guard(id ? 'notes:read' : 'notes:create')) return

    this.setData({ id, notebookId: options.notebookId || '0', editable: session.can(id ? 'notes:update' : 'notes:create'), canDelete: !!id && session.can('notes:delete'), canMove: !!id && session.can('notes:move'), loading: true })
    try {
      const [item,optionsData,result]=await Promise.all([
        id?http.request('/personal/notes/'+id):Promise.resolve(null),
        session.can('notes:read')?http.request('/personal/notes/options'):Promise.resolve(null),
        session.can('notebooks:read')?http.request('/personal/notes/notebooks'):Promise.resolve(null),
      ])
      if (this.disposed) return
      const patch=item?Object.assign({},item,{attachments:item.attachments.map(file => Object.assign({}, file, { isImage: /\.(png|jpe?g|gif|webp|bmp)$/i.test(file.fileName) })),tags:item.tags.join(','),notebookId:String(item.notebookId||'0'),originalNotebookId:String(item.notebookId||'0')}):{}
      if(optionsData){patch.maxUploadBytes=Number(optionsData.maxUploadBytes);const tags=(patch.tags||this.data.tags).split(',');patch.tagOptions=optionsData.tags.map(id=>({id,name:optionsData.tagNames[id]||id,selected:tags.indexOf(id)>=0}))}
      if (result) {
        patch.books = result.books
        const selected = item ? patch.notebookId : options.notebookId || noteBooks.preferred(result.books)
        const found = patch.books.findIndex(book => String(book.id) === String(selected))
        const index = found >= 0 ? found : !item && patch.books.length ? 0 : -1
        patch.bookIndex = Math.max(0, index)
        patch.notebookId = index >= 0 ? String(patch.books[index].id) : item ? patch.notebookId : '0'
      }
      if (item && patch.books?.find(book => String(book.id) === patch.notebookId)?.isShared) patch.canMove = false
      this.setData(Object.assign(patch, { ready: true }), () => this.initializeBody())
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
  tagRows() { const keyword = this.data.tagKeyword.trim().toLocaleLowerCase(); this.setData({ tagRows: this.data.tagOptions.slice().sort((a, b) => Number(b.selected) - Number(a.selected)).filter((item, index, rows) => (this.data.editable || item.selected) && (!keyword || item.name.toLocaleLowerCase().includes(keyword)) && (item.selected || rows.findIndex(other => other.name.trim().toLocaleLowerCase() === item.name.trim().toLocaleLowerCase()) === index)), tagExists: this.data.tagOptions.some(item => item.name.trim().toLocaleLowerCase() === keyword) }) },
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
  editorReady() {
    wx.createSelectorQuery().select('#notes-body').context(result => { this.bodyEditor = result.context; this.initializeBody() }).exec()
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
          const path = await require('../../../../services/files').local('/personal/notes/attachments/' + file.id, file.fileName)
          this.bodyImages[path] = 'attachment://' + file.id
          ops.push({ insert: { image: path } })
        } else ops.push({ insert: match[0] })
        offset = pattern.lastIndex
      }
      if (offset < text.length) ops.push({ insert: text.slice(offset) })
      // 兼容以前只存为附件的照片，在正文末尾展示，保存时统一写入引用。
      for (const file of this.data.attachments.filter(item => /\.(png|jpe?g|gif|webp|bmp)$/i.test(item.fileName))) {
        if (Object.values(this.bodyImages).includes('attachment://' + file.id)) continue
        const path = await require('../../../../services/files').local('/personal/notes/attachments/' + file.id, file.fileName)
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
      const inlineCount = body.retained.filter(id => this.data.attachments.some(file => file.id === id && file.isImage)).length
      const remaining = 5 - inlineCount - body.files.length
      if (remaining <= 0) throw new Error('最多添加五张图片')
      const picked = await ui.choosePhotos(remaining)
      if (body.files.concat(this.data.pendingAttachments, picked).reduce((sum, file) => sum + file.size, 0) > (this.data.maxUploadBytes || Infinity)) throw new Error('图片大小超过上传限制')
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
  async pin() {
    const { id, isPinned, version, ready, editable, saving, pinning } = this.data
    if (!ready || !editable || saving || pinning) return
    if (!id) {
      this.setData({ isPinned: !isPinned })
      return
    }

    this.setData({ pinning: true, error: '' })
    try {
      const result = await http.request('/personal/notes/' + id + '/pin', { method: 'PUT', data: { isPinned: !isPinned, version } })
      this.setData({ isPinned: result.isPinned, version: result.version })
      wx.showToast({ title: result.isPinned ? '已置顶' : '已取消置顶' })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ pinning: false }) }
  },
  book(event) { const bookIndex = Number(event.detail.value); this.setData({ bookIndex, notebookId: String(this.data.books[bookIndex].id) }) },
  onUnload() { this.disposed = true; this.tagRevision = (this.tagRevision || 0) + 1 },
  async addAttachment() {
    if (!this.data.editable || this.data.saving || this.data.bodyLoading || this.data.insertingImages) return
    this.setData({ insertingImages: true })
    try {
      const body = await this.bodyPayload()
      const pendingAttachments = this.data.pendingAttachments.concat(await ui.chooseFiles())
      if (body.files.concat(pendingAttachments).reduce((sum, file) => sum + file.size, 0) > (this.data.maxUploadBytes || Infinity))
        throw new Error('附件大小超过上传限制')
      this.setData({ pendingAttachments })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ insertingImages: false }) }
  },
  removeFile(event) {
    this.setData({ pendingAttachments: this.data.pendingAttachments.filter((_, index) => index !== Number(event.currentTarget.dataset.index)) })
  },
  removeAttachment(event) { this.setData({ attachments: this.data.attachments.filter(item => item.id !== event.currentTarget.dataset.id) }) },
  async preview(event) { const file = this.data.attachments.find(item => item.id === event.currentTarget.dataset.id); try { await require('../../../../services/files').open('/personal/notes/attachments/' + file.id, file.fileName) } catch (failure) { ui.error(this, failure) } },
  async save() {
    if (this.data.saving || this.data.pinning || this.data.bodyLoading || this.data.insertingImages || !this.data.ready || !this.data.editable) return
    if (this.data.tagKeyword.trim()) {
      if (this.data.tagLoading) return this.setData({ tagError: '标签正在加载，请稍后保存' })
      await this.addTag()
      if (this.data.tagError || this.data.tagKeyword.trim() || this.disposed) return
    }
    this.setData({ saving: true, error: '' })
    try {
      const body = await this.bodyPayload()
      await http.multipart('/personal/notes' + (this.data.id ? '/' + this.data.id : ''), { notebookId: this.data.notebookId, title: this.data.title, contentJson: JSON.stringify(body.content), tags: this.data.tags, isPinned: this.data.isPinned, version: this.data.version || undefined, retainedAttachmentIds: body.retained }, body.files.concat(this.data.pendingAttachments), this.data.id ? 'PUT' : 'POST')
      noteBooks.remember(this.data.notebookId); wx.showToast({ title: '便签已保存' }); wx.navigateBack()
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async move() {
    if (this.data.saving || !this.data.canMove || !this.data.books.length) return
    if (!await ui.confirm('将便签移动到所选便签本？未保存的正文修改不会提交。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '/notebook', { method: 'PUT', data: { notebookId: this.data.notebookId, version: this.data.version } }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async remove() {
    if (!this.data.canDelete || this.data.saving || this.data.pinning || !await ui.confirm('删除这篇便签？历史记录仍会保留。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '?version=' + encodeURIComponent(this.data.version), { method: 'DELETE' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
}
