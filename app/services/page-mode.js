// 同一业务路由承载列表与编辑 模式不改变菜单和动作权限
module.exports = function pageMode(list, editor) {
  const definition = { data: { editorMode: false } }
  const methods = new Set(Object.keys(list).concat(Object.keys(editor)))
  methods.delete('data')
  methods.delete('onLoad')
  methods.forEach(name => {
    definition[name] = function (...args) {
      const target = this.data.editorMode ? editor : list
      if (typeof target[name] === 'function') return target[name].apply(this, args)
    }
  })
  definition.onLoad = function (options) {
    const editorMode = options.mode === 'editor'
    const target = editorMode ? editor : list
    this.setData(Object.assign({}, JSON.parse(JSON.stringify(target.data)), { editorMode }))
    if (typeof target.onLoad === 'function') return target.onLoad.call(this, options)
  }
  return definition
}
