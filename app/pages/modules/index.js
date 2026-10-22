const session = require('../../services/session')
Page({
  data: { modules: [], selected: [], error: '' },
  onShow() {
    if (!session.guard()) return
    const modules = session.modules()
    const selected = session.preferences().enabled.filter(id => modules.some(item => item.id === id && item.available))
    this.setData({ selected, modules: modules.map(item => Object.assign({}, item, { selected: selected.indexOf(item.id) >= 0 })) })
  },
  toggle(event) {
    const id = event.currentTarget.dataset.id
    if (!this.data.modules.some(item => item.id === id && item.available)) return
    const selected = this.data.selected.indexOf(id) >= 0 ? this.data.selected.filter(value => value !== id) : this.data.selected.concat(id)
    this.setData({ selected, error: '', modules: this.data.modules.map(item => Object.assign({}, item, { selected: selected.indexOf(item.id) >= 0 })) })
  },
  enter() {
    if (!this.data.selected.length) return this.setData({ error: '请至少选择一个可用功能' })
    session.savePreferences({ enabled: this.data.selected })
    session.activate(this.data.selected[0])
    wx.switchTab({ url: '/pages/dashboard/index' })
  },
})
