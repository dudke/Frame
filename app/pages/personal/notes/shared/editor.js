// 页面路由 /personal/notes/entries
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
module.exports = {
  data: { id: '', title: '', content: '', tags: '', isPinned: false, version: '', notebookId: '0', attachments: [], files: [], books: [], bookIndex: 0, saving: false, loading: false, ready: false, error: '', editable: false, canDelete: false, canMove: false, maxUploadBytes: 0, tagOptions: [] },
  async onLoad(options) {
    const id = options.id || ''
    if (!session.guard(id ? 'notes:read' : 'notes:create')) return
    this.setData({ id, notebookId: options.notebookId || '0', editable: session.can(id ? 'notes:update' : 'notes:create'), canDelete: !!id && session.can('notes:delete'), canMove: !!id && session.can('notes:move'), loading: true })
    try {
      const [item,optionsData,result]=await Promise.all([
        id?http.request('/personal/notes/'+id):Promise.resolve(null),
        session.can('notes:read')?http.request('/personal/notes/options'):Promise.resolve(null),
        session.can('notebooks:read')?http.request('/personal/notes/notebooks'):Promise.resolve(null),
      ])
      const patch=item?Object.assign({},item,{tags:item.tags.join(','),notebookId:String(item.notebookId||'0')}):{}
      if(optionsData){patch.maxUploadBytes=Number(optionsData.maxUploadBytes);const tags=(patch.tags||this.data.tags).split(',');patch.tagOptions=optionsData.tags.map(id=>({id,name:optionsData.tagNames[id]||id,selected:tags.indexOf(id)>=0}))}
      if(result){patch.books=[{id:'0',name:'默认便签本'}].concat(result.books);patch.bookIndex=Math.max(0,patch.books.findIndex(book=>String(book.id)===(patch.notebookId||this.data.notebookId)))}
      this.setData(patch)
      this.setData({ ready: true })
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }) }
  },
  input(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  tag(event) {
    if (!this.data.editable) return
    const id = event.currentTarget.dataset.id
    const tagOptions = this.data.tagOptions.map(item => item.id === id ? Object.assign({}, item, { selected: !item.selected }) : item)
    this.setData({ tagOptions, tags: tagOptions.filter(item => item.selected).map(item => item.id).join(',') })
  },
  async photos() { try { const all = this.data.files.concat(await ui.choosePhotos()); if (this.data.maxUploadBytes && all.reduce((total, file) => total + file.size, 0) > this.data.maxUploadBytes) throw new Error('附件总大小超过组织限制'); this.setData({ files: all }) } catch (failure) { ui.error(this, failure) } },
  pin(event) { this.setData({ isPinned: event.detail.value }) },
  book(event) { const bookIndex = Number(event.detail.value); this.setData({ bookIndex, notebookId: String(this.data.books[bookIndex].id) }) },
  async attach() { try { const files = await ui.chooseFiles(); const all = this.data.files.concat(files); if (this.data.maxUploadBytes && all.reduce((total, file) => total + file.size, 0) > this.data.maxUploadBytes) throw new Error('附件总大小超过组织限制'); this.setData({ files: all }) } catch (failure) { ui.error(this, failure) } },
  removeFile(event) { this.setData({ files: this.data.files.filter((file, index) => index !== Number(event.currentTarget.dataset.index)) }) },
  removeAttachment(event) { this.setData({ attachments: this.data.attachments.filter(item => item.id !== event.currentTarget.dataset.id) }) },
  async preview(event) { const file = this.data.attachments.find(item => item.id === event.currentTarget.dataset.id); try { await require('../../../../services/files').open('/personal/notes/attachments/' + file.id, file.fileName) } catch (failure) { ui.error(this, failure) } },
  async save() {
    if (this.data.saving || !this.data.ready || !this.data.editable) return
    this.setData({ saving: true, error: '' })
    try {
      await http.multipart('/personal/notes' + (this.data.id ? '/' + this.data.id : ''), { notebookId: this.data.notebookId, title: this.data.title, contentJson: JSON.stringify(this.data.content), tags: this.data.tags, isPinned: this.data.isPinned, version: this.data.version || undefined, retainedAttachmentIds: this.data.attachments.map(file => file.id) }, this.data.files, this.data.id ? 'PUT' : 'POST')
      wx.showToast({ title: '便签已保存' }); wx.navigateBack()
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async move() {
    if (this.data.saving || !this.data.canMove || !this.data.books.length) return
    if (!await ui.confirm('将便签移动到所选便签本？未保存的正文修改不会提交。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '/notebook', { method: 'PUT', data: { notebookId: this.data.notebookId, version: this.data.version } }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async remove() {
    if (this.data.saving || !await ui.confirm('删除这篇便签？历史记录仍会保留。')) return
    this.setData({ saving: true })
    try { await http.request('/personal/notes/' + this.data.id + '?version=' + encodeURIComponent(this.data.version), { method: 'DELETE' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
}
