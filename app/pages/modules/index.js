const session = require('../../services/session')
Page({
  data: { modules: [], selected: [], error: '', refreshing:false, availableCount:0, canManageAccess:false },
  onShow() {
    if (!session.guard()) return
    const modules = session.modules()
    const selected = session.preferences().enabled.filter(id => modules.some(item => item.id === id && item.available))
    this.setData({ selected, availableCount:modules.filter(item=>item.available).length, canManageAccess:session.can('organizations:update'), modules: modules.map(item => Object.assign({}, item, { selected: selected.indexOf(item.id) >= 0 })) })
  },
  async refresh(){
    if(this.data.refreshing)return
    this.setData({refreshing:true,error:''})
    try{await session.loadProfile();this.onShow();wx.showToast({title:'权限已刷新',icon:'success'})}
    catch(error){this.setData({error:error.message})}finally{this.setData({refreshing:false})}
  },
  mine(){wx.switchTab({url:'/pages/mine/index'})},
  toggle(event) {
    const id = event.currentTarget.dataset.id
    if (!this.data.modules.some(item => item.id === id && item.available)) { wx.showModal({title:'功能尚未授权',content:'绑定伴侣不会自动授予菜单按钮权限。请管理员在 Web 用户管理中分配包含此功能的角色，然后刷新权限。',showCancel:false}); return }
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
