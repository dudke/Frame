const session = require('../../../services/session')
Page({
  data: { modules: [], autoLoad: true, error: '' },
  onShow() { if (!session.guard()) return; const prefs = session.preferences(); this.setData({ autoLoad: prefs.autoLoad, modules: session.modules().map(item => Object.assign({}, item, { selected: item.available && prefs.enabled.indexOf(item.id) >= 0 })) }) },
  toggle(event) { const id = event.currentTarget.dataset.id; this.setData({ modules: this.data.modules.map(item => item.id === id && item.available ? Object.assign({}, item, { selected: !item.selected }) : item) }) },
  auto(event) { this.setData({ autoLoad: event.detail.value }) },
  save() { const enabled = this.data.modules.filter(item => item.selected && item.available).map(item => item.id); if (!enabled.length) return this.setData({ error: '请至少启用一个可用模块' }); const prefs = session.preferences(); session.savePreferences({ autoLoad: this.data.autoLoad, enabled, last: enabled.indexOf(prefs.last) >= 0 ? prefs.last : enabled[0] }); wx.showToast({ title: '设置已保存' }); wx.navigateBack() },
})
