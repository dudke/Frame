const editor = require('../../pages/personal/notes/shared/editor')
const methods = Object.assign({}, editor)
delete methods.data
delete methods.onLoad
Component({
  options: { styleIsolation: 'apply-shared' },
  properties: { noteId: String, notebookId: String },
  data: editor.data,
  lifetimes: {
    attached() { editor.onLoad.call(this, { id: this.data.noteId, notebookId: this.data.notebookId }) },
    detached() { this.disposed = true; this.tagRevision = (this.tagRevision || 0) + 1 },
  },
  methods,
})
