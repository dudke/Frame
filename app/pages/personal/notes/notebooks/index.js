const sharing = require('./sharing')
const noteBooks = require('../../../../services/note-books')
const session = require('../../../../services/session')
const http = require('../../../../services/request')
const ui = require('../../../../services/ui')
const base = '/personal/notes/notebooks'
const icons = [
  { id: 'book', label: '▤ 便签本', glyph: '▤' },
  { id: 'work', label: '▣ 工作', glyph: '▣' },
  { id: 'home', label: '⌂ 生活', glyph: '⌂' },
  { id: 'star', label: '★ 收藏', glyph: '★' },
  { id: 'archive', label: '▧ 档案', glyph: '▧' },
]
Page({
  ...sharing,
  inviteSharing() { wx.navigateTo({ url: "/pages/personal/notes/notebooks/index?mode=sharing" }) },
  data: { ...sharing.data, sharingMode: false, books: [], icons, iconIndex: 0, name: '', editing: null, editorOpen: false, error: '', saving: false, canCreate: false, canUpdate: false, canDelete: false, canReadNotes: false, canConvert: false },
  onLoad(options) {
    if (options.mode === 'sharing') {
      this.setData({ sharingMode: true })
      wx.setNavigationBarTitle({ title: '共同便签' })
    }
  },
  onShow() { if (this.data.sharingMode) return this.showSharing(); if (!session.guard('notebooks:read')) return; this.setData({ canShare: session.can('notebooks:share'), canCreate: session.can('notebooks:create'), canUpdate: session.can('notebooks:update'), canDelete: session.can('notebooks:delete'), canReadNotes: session.can('notes:read'), canConvert: session.can('notebooks:create') && session.can('notebooks:update') && session.can('notes:move') }); this.load() },
  async load() {
    try {
      const result = await http.request(base)
      const user = getApp().globalData.profile.user.id
      const explicitDefault = noteBooks.defaultId(result.books)
      const preferred = explicitDefault || noteBooks.preferred(result.books)
      const counts = new Map(result.counts.map(row => [String(row.notebookId || '0'), row.count]))
      const books = result.books.map(book => ({
        ...book, isOwner: book.createdByUserId === user, count: counts.get(String(book.id)) || 0,
        isDefault: String(book.id) === String(preferred), isExplicitDefault: String(book.id) === explicitDefault,
        glyph: (icons.find(icon => icon.id === book.icon) || icons[0]).glyph,
      }))
      if (counts.get('0') || !books.length)
        books.push({ ...noteBooks.unassigned, count: counts.get('0') || 0, glyph: icons[0].glyph })
      this.setData({ books })
    } catch (failure) { ui.error(this, failure) }
  },
  setDefaultBook(event) {
    const id = String(event.currentTarget.dataset.id)
    const book = this.data.books.find(item => String(item.id) === id)
    if (!book || id === '0' || this.data.saving) return
    noteBooks.setDefault(id)
    this.setData({ books: this.data.books.map(item => ({ ...item, isDefault: String(item.id) === id, isExplicitDefault: String(item.id) === id })) })
    wx.showToast({ title: '已设为默认便签本' })
  },
  icon(event) { this.setData({ iconIndex: Number(event.detail.value) }) },
  input(event) { this.setData({ name: event.detail.value }) },
  create() { if (this.data.canCreate && !this.data.saving) this.setData({ editorOpen: true, editing: null, name: '', iconIndex: 0, error: '' }) },
  edit(event) { if (!this.data.canUpdate || this.data.saving) return; const book = this.data.books.find(item => item.id === event.currentTarget.dataset.id); if (book) {
    const name = book.id === '0' && !this.data.books.some(item => item.name === '旧OA') ? '旧OA' : book.name
    this.setData({ editorOpen: true, editing: book, name, iconIndex: Math.max(0, icons.findIndex(icon => icon.id === book.icon)), error: '' })
  } },
  cancel() { if (!this.data.saving) this.setData({ editorOpen: false, editing: null, name: '', error: '' }) },
  open(event) { if (this.data.canReadNotes) wx.navigateTo({ url: '/pages/personal/notes/entries/index?notebookId=' + event.currentTarget.dataset.id }) },
  async save() {
    if (this.data.saving) return
    if (!this.data.name.trim()) return this.setData({ error: '请填写便签本名称' })
    this.setData({ saving: true, error: '' })
    try { const book = this.data.editing; await http.request('/personal/notes/notebooks' + (book ? '/' + book.id : ''), { method: book ? 'PUT' : 'POST', data: { name: this.data.name.trim(), icon: icons[this.data.iconIndex].id, version: book && book.id !== '0' ? book.updatedAt || book.createdAt : null } }); this.setData({ editorOpen: false, editing: null, name: '' }); wx.showToast({ title: '便签本已保存' }); await this.load() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
  async remove(event) { const book = this.data.books.find(item => item.id === event.currentTarget.dataset.id); if (!book || book.id === '0' || this.data.saving || !await ui.confirm('删除便签本“' + book.name + '”？')) return; this.setData({ saving: true }); try { await http.request('/personal/notes/notebooks/' + book.id + '?version=' + encodeURIComponent(book.updatedAt || book.createdAt), { method: 'DELETE' }); if (book.isDefault) { noteBooks.setDefault(''); noteBooks.remember('') } await this.load() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) } },
})
