const session = require('../../../services/session')
Page({
  data: { modules: [], autoLoad: true, error: '' },
  onShow() { if (!session.guard()) return; const prefs = session.preferences(); this.setData({ autoLoad: prefs.autoLoad, modules: session.modules().map(item => Object.assign({}, item, { selected: item.available && prefs.enabled.indexOf(item.id) >= 0 })) }) },
  toggle(event) { const id = event.currentTarget.dataset.id; this.setData({ modules: this.data.modules.map(item => item.id === id && item.available ? Object.assign({}, item, { selected: !item.selected }) : item) }) },
  auto(event) { this.setData({ autoLoad: event.detail.value }) },
  async save() { const enabled = this.data.modules.filter(item => item.selected && item.available).map(item => item.id); if (!enabled.length) return this.setData({ error: '请至少启用一个可用模块' }); const prefs = session.preferences(); try { await session.savePreferences({ autoLoad: this.data.autoLoad, enabled, last: enabled.indexOf(prefs.last) >= 0 ? prefs.last : enabled[0] }) } catch (error) { return this.setData({ error: error.message || '设置同步失败，请重试' }) } wx.showToast({ title: '设置已保存' }); wx.navigateBack() },
})
