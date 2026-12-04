const i18n = require('../../../services/i18n')
const { t } = i18n
const session = require('../../../services/session')
Page({
  data: { modules: [], autoLoad: true, error: '' },
  onShow() { i18n.sync(this, '功能模块启用'); if (!session.guard()) return; const prefs = session.preferences(); this.setData({ autoLoad: prefs.autoLoad, modules: session.modules().map(item => Object.assign({}, item, { name: t(item.name), description: t(item.description), selected: item.available && prefs.enabled.indexOf(item.id) >= 0 })) }) },
  toggle(event) { const id = event.currentTarget.dataset.id; this.setData({ modules: this.data.modules.map(item => item.id === id && item.available ? Object.assign({}, item, { selected: !item.selected }) : item) }) },
  auto(event) { this.setData({ autoLoad: event.detail.value }) },
  async save() { const enabled = this.data.modules.filter(item => item.selected && item.available).map(item => item.id); if (!enabled.length) return this.setData({ error: t('请至少启用一个可用模块') }); const prefs = session.preferences(); try { await session.savePreferences({ autoLoad: this.data.autoLoad, enabled, last: enabled.indexOf(prefs.last) >= 0 ? prefs.last : enabled[0] }) } catch (error) { return this.setData({ error: error.message || t('设置同步失败，请重试') }) } wx.showToast({ title: t('设置已保存') }); wx.navigateBack() },
})
