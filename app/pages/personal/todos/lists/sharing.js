const session = require('../../../../services/session')
const http = require('../../../../services/request')
const ui = require('../../../../services/ui')
const base = '/personal/todos/lists'
const listPath = id => base + '/' + id
module.exports = {
  data: {
    canShare: false, shareLists: [], invitations: [], sharedList: null, members: [],
    sharing: false, loading: false, shareBusy: false, shareError: '', error: '',
    keyword: '', users: [], selectedUser: null, searching: false, searched: false,
  },
  showSharing() {
    if (!session.guard()) return
    if (!session.can('todos-lists:read')) { this.setData({ error: '当前账号没有待办清单查看权限' }); return }
    this.setData({ canShare: session.can('todos-lists:share') })
    this.loadInvitations()
  },
  async openSharing() {
    if (!this.data.canShare || this.data.loading) return
    this.setData({ sharing: true, sharedList: null })
    await this.loadShareLists()
  },
  closeSharing() {
    if (!this.data.shareBusy && !this.data.searching && !this.data.loading)
      this.setData({ sharing: false, sharedList: null, shareError: '', error: '' })
  },
  async loadShareLists() {
    this.setData({ loading: true, error: '' })
    try {
      const result = await http.request(base)
      const selected = result.find(list => list.id === this.data.sharedList?.id)
      this.setData({ shareLists: result, sharedList: selected || null })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ loading: false }) }
  },
  async loadInvitations() {
    try { this.setData({ invitations: await http.request(base + '/invitations') }) }
    catch (failure) { ui.error(this, failure) }
  },
  async selectList(event) {
    const list = this.data.shareLists.find(item => item.id === event.currentTarget.dataset.id)
    if (!this.data.canShare || !list || this.data.shareBusy || this.data.searching) return
    this.setData({ sharedList: list, members: [], keyword: '', users: [], selectedUser: null, searched: false, shareError: '' })
    if (list.isOwner) await this.shareAction(async () => this.setData({ members: await http.request(listPath(list.id) + '/members') }))
  },
  keywordInput(event) {
    this.setData({ keyword: event.detail.value, users: [], selectedUser: null, searched: false })
  },
  async searchUsers() {
    const keyword = this.data.keyword.trim()
    if (!keyword || this.data.searching || this.data.shareBusy || !this.data.sharedList?.isOwner) return
    this.setData({ searching: true, shareError: '' })
    try {
      const users = await http.request(base + '/users?' + http.query({ keyword }))
      if (keyword !== this.data.keyword.trim()) return
      this.setData({ users: users.map(user => ({ ...user, organizationText: user.organizations.join('、') })), searched: true })
    } catch (failure) { this.setData({ shareError: failure.message }) }
    finally { this.setData({ searching: false }) }
  },
  selectUser(event) {
    const user = this.data.users.find(item => item.id === event.detail.id)
    if (user) this.setData({ selectedUser: user })
  },
  async shareAction(action) {
    if (!this.data.canShare || this.data.shareBusy) return
    this.setData({ shareBusy: true, shareError: '' })
    try { await action() }
    catch (failure) {
      if (this.data.sharedList) this.setData({ shareError: failure.message })
      else ui.error(this, failure)
    } finally { this.setData({ shareBusy: false }) }
  },
  async invite() {
    const { sharedList, selectedUser } = this.data
    if (!sharedList?.isOwner || !selectedUser || !await ui.confirm('对方接受邀请后，可以共同编辑清单内已有及新增的待办和子任务。退出共享后，待办仍保留在共享待办清单中。发送邀请？')) return
    await this.shareAction(async () => {
      await http.request(listPath(sharedList.id) + '/invitations', { method: 'POST', data: { userName: selectedUser.userName } })
      this.setData({ selectedUser: null, users: [], keyword: '', searched: false })
      wx.showToast({ title: '邀请已发送' })
      this.setData({ members: await http.request(listPath(sharedList.id) + '/members') })
      await this.loadShareLists()
    })
  },
  reply(event) {
    const { id, action } = event.currentTarget.dataset
    return this.shareAction(async () => {
      await http.request(base + '/invitations/' + id + '/reply', { method: 'POST', data: { accept: action === 'accept' } })
      await this.loadInvitations()
    })
  },
  async removeMember(event) {
    const { id, user } = event.currentTarget.dataset
    const leaving = !user
    if (!await ui.confirm(leaving ? '退出后将无法访问此待办清单，已有待办仍保留。确认退出？' : '撤销后对方将无法访问此待办清单。确认撤销？')) return
    await this.shareAction(async () => {
      await http.request(listPath(id) + '/members/' + (user || getApp().globalData.profile.user.id), { method: 'DELETE' })
      if (leaving) { this.setData({ sharedList: null }); await this.loadShareLists() }
      else this.setData({ members: await http.request(listPath(id) + '/members') })
    })
  },
}
