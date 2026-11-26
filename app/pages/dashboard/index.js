const session = require('../../services/session')
const sections = [
  ['accounting','收支概览','看看这个月的生活','accounting-overview','overview','◴'],
  ['accounting','全部流水','每一笔都有记录','accounting','entries','≡'],
  ['accounting','我的账户','余额与资产','accounting-accounts','accounts','▣'],
  ['accounting','共同记账','邀请与共享账本','accounting-accounts','sharing','♧'],
  ['accounting','分类与预算','为花费留一点计划','accounting-categories','categories','◷'],
  ['accounting','快捷模板','常用记录 一触即达','accounting-templates','templates','⚡'],
  ['accounting','汇率维护','不同币种 统一管理','accounting-currencies','currencies','↔'],
  ['notes','我的便签','收集日常的闪光','notes','entries','✎'],
  ['notes','便签本','按主题整理灵感','notebooks','notebooks','▤'],
  ['notes','历史记录','每一次修改都保留','note-history','history','↶'],
  ['todos','我的待办','安排与完成','todos-tasks','tasks','✓'],
  ['todos','待办清单','按清单整理任务','todos-lists','lists','≡'],
  ['todos','完成记录','查看历史快照','todos-history','history','↶'],
  ['chat','我的消息','继续与朋友聊天','chat-messages','messages','☏'],
  ['chat','联系人','好友与申请','chat-contacts','contacts','♧'],
  ['games','游戏大厅','最近游玩与成绩','games-lobby','lobby','◈'],
  ['games','2048','滑动合并数字','games-twenty-forty-eight','twenty-forty-eight','2048'],
  ['games','五子棋','双人同屏与好友联机','games-gomoku','gomoku','●'],
  ['games','我的记录','每一局的足迹','games-records','records','↶'],
].map(item => ({ module:item[0], name:item[1], description:item[2], code:item[3], path:(item[0] === 'games' ? 'games/' : 'personal/'+item[0]+'/')+item[4]+'/index', icon:item[5] }))
sections.push(...require('../../services/couple-sections').map(item => ({ module: 'couple', name: item.name, description: '一起记录生活', code: item.code, path: item.path, icon: '∞' })))
Page({
  data: { modules: [], moduleIndex:0, active: {}, sections: [], name: '', canCreate: false,refreshing:false,error:'', notesEditorOpen:false },
  onShow() {
    if(this.getTabBar&&this.getTabBar())this.getTabBar().setData({selected:0})
    if (!session.guard()) return
    const enabled = session.preferences().enabled
    const modules = session.modules().filter(item => item.available && enabled.indexOf(item.id) >= 0)
    if (!modules.length) { wx.switchTab({ url: '/pages/mine/index' }); wx.showToast({title:'请在设置中启用功能',icon:'none'}); return }
    const active = modules.find(item => item.id === getApp().globalData.activeModule) || modules[0]
    if (getApp().globalData.activeModule !== active.id) session.activate(active.id)
    this.setData({ modules, moduleIndex:modules.findIndex(item=>item.id===active.id), active, name: getApp().globalData.profile.user.displayName, canCreate: ['notes', 'accounting', 'todos'].includes(active.id) && session.can((active.id === 'todos' ? 'todos-tasks' : active.id) + ':create') && (active.id !== 'todos' || session.can('todos-tasks:read')), sections: sections.filter(item => item.module === active.id && session.can(item.code + ':read')) })
  },
  switchModule(event) { const selected=this.data.modules[Number(event.detail.value)]; if(selected){session.activate(selected.id);this.onShow()} },
  async refresh(){
    if(this.data.refreshing)return
    this.setData({refreshing:true,error:''})
    try{await session.loadProfile();this.onShow();wx.showToast({title:'空间已刷新',icon:'success'})}
    catch(error){this.setData({error:error.message})}finally{this.setData({refreshing:false})}
  },
  open(event) { wx.navigateTo({ url: '/pages/' + event.currentTarget.dataset.path }) },
  create() {
    if (!this.data.canCreate) return
    if (this.data.active.id === 'accounting') wx.navigateTo({ url: '/pages/personal/accounting/capture/index', fail: failure => wx.showModal({ title: '无法打开记账页面', content: failure.errMsg || '请重新编译小程序后重试', showCancel: false }) })
    else if (this.data.active.id === 'notes') this.setData({ notesEditorOpen:true })
    else if (this.data.active.id === 'todos') wx.navigateTo({ url: '/pages/personal/todos/tasks/index?mode=editor' })
  },
  closeNotesEditor() { this.setData({ notesEditorOpen:false }) },
})
