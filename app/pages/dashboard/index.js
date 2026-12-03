const noteBooks = require('../../services/note-books')
const todoListPreference = require('../../services/todo-list-preference')
const session = require('../../services/session')
const http = require('../../services/request')
const ui = require('../../services/ui')
const partnerFromHome = require('../../services/couple-partner')
const overduePageSize = 12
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
  ['notes','共同便签','邀请与共享便签本','notebooks','notebooks','♧','?mode=sharing'],
  ['notes','历史记录','每一次修改都保留','note-history','history','↶'],
  ['todos','我的待办','安排与完成','todos-tasks','tasks','✓'],
  ['todos','待办清单','按清单整理任务','todos-lists','lists','≡'],
  ['todos','共同待办','邀请与共享清单','todos-lists','lists','♧','?mode=sharing'],
  ['todos','完成记录','查看历史快照','todos-history','history','↶'],
  ['todos','归档记录','查看已归档待办','todos-tasks','archive','▤'],
  ['games','游戏大厅','最近游玩与成绩','games-lobby','lobby','◈'],
  ['games','2048','滑动合并数字','games-twenty-forty-eight','twenty-forty-eight','2048'],
  ['games','五子棋','双人同屏与好友联机','games-gomoku','gomoku','●'],
  ['games','我的记录','每一局的足迹','games-records','records','↶'],
].map(item => ({ module:item[0], name:item[1], description:item[2], code:item[3], path:(item[0] === 'games' ? 'games/' : 'personal/'+item[0]+'/')+item[4]+'/index'+(item[6] || ''), icon:item[5] }))
sections.push(...require('../../services/couple-sections').map(item => ({ ...item, module: 'couple' })))
Page({
  data: { modules: [], moduleIndex:0, active: {}, sections: [], name: '', canCreate: false,refreshing:false,error:'', pinnedItems:[], showPinned:false, pinnedLoading:false, pinnedError:'',
    overdueItems: [], overdueLoading: false, overdueHasMore: false, overdueError: '',
    partner: null, partnerReady: false, partnerError: '', canInvite: false,
  },
  onShow() {
    if (!session.guard()) return
    const tabBar = this.getTabBar && this.getTabBar()
    if (tabBar) tabBar.sync('/pages/dashboard/index')
    const enabled = session.preferences().enabled
    const modules = session.modules().filter(item => item.available && enabled.indexOf(item.id) >= 0)
    if (!modules.length) { wx.switchTab({ url: '/pages/mine/index' }); wx.showToast({title:'请在设置中启用功能',icon:'none'}); return }
    const active = modules.find(item => item.id === getApp().globalData.activeModule) || modules[0]
    if (getApp().globalData.activeModule !== active.id) session.activate(active.id)
    this.setData({ modules, moduleIndex:modules.findIndex(item=>item.id===active.id), active, name: getApp().globalData.profile.user.displayName, canCreate: ['notes', 'accounting', 'todos'].includes(active.id) && session.can((active.id === 'todos' ? 'todos-tasks' : active.id) + ':create') && (active.id !== 'todos' || session.can('todos-tasks:read')), sections: sections.filter(item => item.module === active.id && session.can(item.code + ':read')) })
    this.loadPinned(active.id)
    this.loadPartner()
    if (active.id === 'todos' && this.data.showPinned) this.loadOverdue()
  },
  async loadPartner() {
    const revision = this.partnerRevision = (this.partnerRevision || 0) + 1
    this.setData({ partner: null, partnerReady: false, partnerError: '', canInvite: false })
    if (this.data.active.id !== 'couple' || !session.can('couple:read')) return
    const userId = getApp().globalData.profile.user.id
    const current = () => revision === this.partnerRevision && getApp().globalData.profile?.user?.id === userId
    try {
      const home = await http.request('/personal/couple')
      if (current()) this.setData({ partner: partnerFromHome(home), partnerReady: true, canInvite: session.can('couple:invite') })
    } catch (failure) {
      if (current()) this.setData({ partnerError: failure.message || '伙伴信息加载失败' })
    }
  },
  openPartner() {
    if (this.data.active.id !== 'couple' || !this.data.partnerReady) return
    const mode = this.data.partner ? 'partner' : this.data.canInvite ? 'invite' : ''
    if (mode) wx.navigateTo({ url: '/pages/personal/couple/home/index?mode=' + mode })
  },
  async loadPinned(module) {
    const revision = this.pinnedRevision = (this.pinnedRevision || 0) + 1
    const isTodo = module === 'todos'
    const showPinned = isTodo ? session.can('todos-tasks:read') : module === 'notes' && session.can('notes:read')
    this.overduePage = 0
    this.setData({
      pinnedItems: [], showPinned, pinnedLoading: showPinned, pinnedError: '',
      overdueItems: [], overdueLoading: false, overdueHasMore: isTodo && showPinned, overdueError: '',
    })
    if (!showPinned) return
    try {
      if (isTodo) {
        const defaultId = todoListPreference.getDefault()
        const readPinned = listId => http.request('/personal/todos/tasks?' + http.query({ page: 1, pageSize: 12, pinnedOnly: true, listId }))
        let result = await readPinned(defaultId)
        if (revision !== this.pinnedRevision) return
        if (defaultId && !result.items.length) result = await readPinned()
        if (revision === this.pinnedRevision) this.setData({ pinnedItems: result.items.map(item => ({ id: item.id, title: item.title, content: item.notes })) })
        return
      }
      // 便签本列表只用于确定优先范围，读取失败时仍可以查询已授权的置顶便签。
      const books = session.can('notebooks:read')
        ? await http.request('/personal/notes/notebooks').then(result => result.books).catch(() => [])
        : []
      if (revision !== this.pinnedRevision) return
      const preferred = noteBooks.preferred(books)
      const readPinned = notebookId => http.request('/personal/notes?' + http.query({
        page: 1, pageSize: 12, notebookId, pinnedOnly: true,
      }))
      const scoped = books.some(book => String(book.id) === preferred)
      let result = await readPinned(scoped ? preferred : undefined)
      if (revision !== this.pinnedRevision) return
      if (scoped && !result.items.length) result = await readPinned()
      if (revision !== this.pinnedRevision) return

      const names = new Map(books.map(book => [String(book.id), book.name]))
      const pinnedItems = result.items.map(item => ({
        id: item.id,
        title: item.title?.trim() || '无标题便签',
        content: String(item.content || '').replace(/!\[[^\]]*\]\([^)]*\)/g, '[图片]').trim().slice(0, 240),
        notebookName: names.get(String(item.notebookId)) || '',
      }))
      this.setData({ pinnedItems })
    } catch (error) { if (revision === this.pinnedRevision) this.setData({ pinnedError: error.message || '置顶内容加载失败' }) }
    finally { if (revision === this.pinnedRevision) this.setData({ pinnedLoading: false }) }
  },
  async loadOverdue() {
    if (this.data.active.id !== 'todos' || !session.can('todos-tasks:read') || this.data.overdueLoading || !this.data.overdueHasMore) return
    const revision = this.pinnedRevision
    const page = this.overduePage + 1
    this.setData({ overdueLoading: true, overdueError: '' })
    try {
      const result = await http.request('/personal/todos/tasks?' + http.query({ page, pageSize: overduePageSize, quick: 'overdue' }))
      if (revision !== this.pinnedRevision) return
      const seen = new Set(this.data.overdueItems.map(item => item.id))
      const items = result.items.filter(item => !seen.has(item.id)).map(item => ({
        id: item.id, title: item.title, dueText: ui.dateTime(item.dueAt), content: item.notes,
      }))
      this.overduePage = page
      this.setData({
        overdueItems: this.data.overdueItems.concat(items),
        overdueHasMore: result.items.length > 0 && page * overduePageSize < result.total,
      })
    } catch (error) {
      if (revision === this.pinnedRevision) this.setData({ overdueError: error.message || '逾期待办加载失败' })
    } finally {
      if (revision === this.pinnedRevision) this.setData({ overdueLoading: false })
    }
  },
  changeOverdue(event) {
    if (!this.data.overdueError && event.detail.current >= this.data.overdueItems.length - 2) this.loadOverdue()
  },
  openPinned(event) {
    const path = this.data.active.id === 'todos' ? 'todos/capture' : 'notes/capture'
    wx.navigateTo({ url: '/pages/personal/' + path + '/index?id=' + event.currentTarget.dataset.id })
  },
  switchModule(event) { const selected=this.data.modules[Number(event.detail.value)]; if(selected){session.activate(selected.id);this.onShow()} },
  async refresh(){
    if(this.data.refreshing)return
    this.setData({refreshing:true,error:''})
    try{await session.loadProfile();this.onShow();wx.showToast({title:'空间已刷新',icon:'success'})}
    catch(error){this.setData({error:error.message})}finally{this.setData({refreshing:false})}
  },
  open(event) {
    const url = '/pages/' + event.currentTarget.dataset.path
    wx.navigateTo({ url, fail: failure => wx.showModal({ title: '无法打开页面', content: failure.errMsg || '请更新小程序后重试', showCancel: false }) })
  },
  create() {
    if (!this.data.canCreate) return
    if (this.data.active.id === 'accounting') wx.navigateTo({ url: '/pages/personal/accounting/capture/index', fail: failure => wx.showModal({ title: '无法打开记账页面', content: failure.errMsg || '请重新编译小程序后重试', showCancel: false }) })
    else if (this.data.active.id === 'notes') wx.navigateTo({ url: '/pages/personal/notes/capture/index' })
    else if (this.data.active.id === 'todos') wx.navigateTo({ url: '/pages/personal/todos/capture/index' })
  },
})
