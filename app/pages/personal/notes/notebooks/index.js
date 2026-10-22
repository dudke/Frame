// 页面路由 /personal/notes/notebooks
// 后端目录 api/Domains/personal/notes/notebooks
// 网页入口 web/src/views/personal/notes/notebooks/index.vue
const pageState = require('../../../../services/page-state')
const session = require('../../../../services/session')
const http = require('../../../../services/request')
const ui = require('../../../../services/ui')
Page({
  data: { books: [], name: '', editing: null, error: '', saving: false, canCreate: false, canUpdate: false, canDelete: false, canReadNotes: false },
  onShow() { if (!session.guard('notebooks:read')) return; this.setData({ canCreate: session.can('notebooks:create'), canUpdate: session.can('notebooks:update'), canDelete: session.can('notebooks:delete'), canReadNotes: session.can('notes:read') }); pageState.show(this, 'notes', () => this.load()) },
  async load() { try { const result = await http.request('/personal/notes/notebooks'); this.setData({ books: [{ id: '0', name: '默认便签本' }].concat(result.books).map(book => Object.assign({}, book, { count: (result.counts.find(item => String(item.notebookId || '0') === String(book.id)) || {}).count || 0 })) }) } catch (failure) { ui.error(this, failure) } },
  input(event) { this.setData({ name: event.detail.value }) },
  edit(event) { const book = this.data.books.find(item => item.id === event.currentTarget.dataset.id); this.setData({ editing: book, name: book.name }) },
  cancel() { this.setData({ editing: null, name: '' }) },
  open(event) { if (this.data.canReadNotes) wx.navigateTo({ url: '/pages/personal/notes/entries/index?notebookId=' + event.currentTarget.dataset.id }) },
  async save() {
    if (this.data.saving || !this.data.name.trim()) return
    this.setData({ saving: true, error: '' })
    try { const book = this.data.editing; await http.request('/personal/notes/notebooks' + (book ? '/' + book.id : ''), { method: book ? 'PUT' : 'POST', data: { name: this.data.name.trim(), version: book ? book.updatedAt || book.createdAt : null } }); this.cancel(); await this.load() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async remove(event) { const book = this.data.books.find(item => item.id === event.currentTarget.dataset.id); if (this.data.saving || !await ui.confirm('删除便签本“' + book.name + '”？')) return; this.setData({ saving: true }); try { await http.request('/personal/notes/notebooks/' + book.id + '?version=' + encodeURIComponent(book.updatedAt || book.createdAt), { method: 'DELETE' }); await this.load() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) } },
})
