const session = require('../../services/session')
const sections = [
  ['accounting','收支概览','看看这个月的生活','accounting-overview','overview','◴'],
  ['accounting','全部流水','每一笔都有记录','accounting','entries','≡'],
  ['accounting','我的账户','余额与资产','accounting-accounts','accounts','▣'],
  ['accounting','分类与预算','为花费留一点计划','accounting-categories','categories','◷'],
  ['accounting','快捷模板','常用记录 一触即达','accounting-templates','templates','⚡'],
  ['accounting','汇率维护','不同币种 统一管理','accounting-currencies','currencies','↔'],
  ['notes','我的便签','收集日常的闪光','notes','entries','✎'],
  ['notes','便签本','按主题整理灵感','notebooks','notebooks','▤'],
  ['notes','历史记录','每一次修改都保留','note-history','history','↶'],
].map(item => ({ module:item[0], name:item[1], description:item[2], code:item[3], path:item[0]+'/'+item[4], icon:item[5] }))
Page({
  data: { modules: [], active: {}, sections: [], name: '', canCreate: false },
  onShow() {
    if(this.getTabBar&&this.getTabBar())this.getTabBar().setData({selected:0})
    if (!session.guard()) return
    const enabled = session.preferences().enabled
    const modules = session.modules().filter(item => item.available && enabled.indexOf(item.id) >= 0)
    if (!modules.length) { wx.reLaunch({ url: '/pages/modules/index' }); return }
    const active = modules.find(item => item.id === getApp().globalData.activeModule) || modules[0]
    session.activate(active.id)
    this.setData({ modules, active, name: getApp().globalData.profile.user.displayName, canCreate: session.can((active.id === 'notes' ? 'notes' : 'accounting') + ':create'), sections: sections.filter(item => item.module === active.id && session.can(item.code + ':read')) })
  },
  switchModule(event) { session.activate(event.currentTarget.dataset.id); this.onShow() },
  open(event) { wx.navigateTo({ url: '/pages/personal/' + event.currentTarget.dataset.path + '/index' }) },
  create() { wx.navigateTo({ url: '/pages/personal/' + this.data.active.id + '/entries/index?mode=editor' }) },
})
