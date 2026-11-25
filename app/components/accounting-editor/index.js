const editor = require('../../pages/personal/accounting/shared/editor')
const methods = Object.assign({}, editor)
delete methods.data
delete methods.onLoad
Component({
  options: { styleIsolation: 'apply-shared' },
  properties: { entryId: { type: String, value: '' } },
  data: JSON.parse(JSON.stringify(editor.data)),
  lifetimes: { attached() { editor.onLoad.call(this, { id: this.properties.entryId }) } },
  methods,
})
