const pageState = require('../../../../services/page-state')
const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const list = {
  data: { items: [], page: 0, total: 0, keyword: '', notebookId: '', pinnedOnly: false, loading: false, error: '', canCreate: false, editorOpen: false, editorId: '', tagNames: {} },
  onLoad(options) { this.setData({ notebookId: options.notebookId || '', editorOpen: options.mode === 'editor', editorId: options.id || '' }) },
  onShow() { if (!session.guard()) return; this.setData({ canCreate: session.can('notes:create') }); if (session.can('notes:read')) pageState.show(this, 'notes', () => this.load(true)); else if (!this.data.editorOpen) session.guard('notes:read') },
  input(event) { this.setData({ keyword: event.detail.value }) },
  search() { this.load(true) },
  pin() { this.setData({ pinnedOnly: !this.data.pinnedOnly }); this.load(true) },
  async load(reset) {
    if (!session.can('notes:read')) return
    if (this.data.loading) { if (reset) this.reloadRequested = true; return }
    const page = reset ? 1 : this.data.page + 1
    this.setData({ loading: true, error: '' })
    try {
      const [result, options] = await Promise.all([
        http.request('/personal/notes?' + http.query({ page, pageSize: 12, keyword: this.data.keyword, notebookId: this.data.notebookId, pinnedOnly: this.data.pinnedOnly })),
        reset ? http.request('/personal/notes/options') : Promise.resolve(null),
      ])
      const tagNames = options ? options.tagNames : this.data.tagNames
      pageState.rows(this, result.items.map(item => ({ id:item.id, title:item.title, content:String(item.content || '').slice(0,240), isPinned:item.isPinned, tags:item.tags.map(code => tagNames[code] || code), attachmentCount:(item.attachments || []).length, dateText:ui.dateTime(item.updatedAt || item.createdAt) })), reset, { total: result.total, page, tagNames })
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ loading: false }); if (this.reloadRequested) { this.reloadRequested = false; this.load(true) } }
  },
  onReachBottom() { if (this.data.items.length < this.data.total) this.load(false) },
  more() { this.onReachBottom() },
  open(event) { this.setData({ editorOpen: true, editorId: event.currentTarget.dataset.id }) },
  create() { if (this.data.canCreate) this.setData({ editorOpen: true, editorId: '' }) },
  closeEditor() { this.setData({ editorOpen: false, editorId: '' }) },
  saved() { this.closeEditor(); this.load(true) },
}
Page(list)
