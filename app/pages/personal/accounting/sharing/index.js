const http = require('../../../../services/request')
const session = require('../../../../services/session')
const ui = require('../../../../services/ui')
const base = '/personal/accounting/accounts'
Page({
  data: { canShare: false, userId: '', invitations: [], loadingInvitations: false, sharing: false, accounts: [], accountsPage: 0, accountsTotal: 0, loadingAccounts: false, selectedAccount: null, group: null, owner: false, keyword: '', users: [], selectedUser: null, searching: false, searched: false, busy: false, error: '' },
  onShow() {
    if (!session.guard('accounting-accounts:read')) return
    this.setData({ canShare: session.can('accounting-accounts:share'), userId: getApp().globalData.profile.user.id })
    this.loadInvitations()
  },
  onUnload() { this.searchRevision = (this.searchRevision || 0) + 1; this.accountRevision = (this.accountRevision || 0) + 1; this.accountListRevision = (this.accountListRevision || 0) + 1 },
  async loadInvitations() {
    if (this.data.loadingInvitations) return
    this.setData({ loadingInvitations: true, error: '' })
    try { this.setData({ invitations: await http.request(base + '/invitations') }) }
    catch (failure) { this.setData({ error: failure.message || '邀请加载失败' }) }
    finally { this.setData({ loadingInvitations: false }) }
  },
  openSharing() {
    if (!this.data.canShare || this.data.busy) return
    this.searchRevision = (this.searchRevision || 0) + 1
    this.accountRevision = (this.accountRevision || 0) + 1
    this.accountListRevision = (this.accountListRevision || 0) + 1
    this.setData({ sharing: true, accounts: [], accountsPage: 0, accountsTotal: 0, loadingAccounts: false, selectedAccount: null, group: null, owner: false, keyword: '', users: [], selectedUser: null, searched: false, error: '' })
    this.loadAccounts(true)
  },
  closeSharing() {
    if (this.data.busy) return
    this.searchRevision = (this.searchRevision || 0) + 1
    this.accountRevision = (this.accountRevision || 0) + 1
    this.accountListRevision = (this.accountListRevision || 0) + 1
    this.setData({ sharing: false, selectedAccount: null, selectedUser: null, group: null, searching: false, error: '' })
  },
  async loadAccounts(reset) {
    if (this.data.loadingAccounts) return
    const page = reset ? 1 : this.data.accountsPage + 1
    const revision = this.accountListRevision
    this.setData({ loadingAccounts: true, error: '' })
    try {
      const result = await http.request(base + '?' + http.query({ page, pageSize: 20 }))
      if (!this.data.sharing || revision !== this.accountListRevision) return
      const rows = (result.items || []).filter(item => !item.readOnly)
      this.setData({ accounts: reset ? rows : this.data.accounts.concat(rows), accountsPage: page, accountsTotal: result.total })
    } catch (failure) { if (this.data.sharing && revision === this.accountListRevision) this.setData({ error: failure.message || '账本加载失败' }) }
    finally { if (revision === this.accountListRevision) this.setData({ loadingAccounts: false }) }
  },
  moreAccounts() { if (this.data.accountsPage * 20 < this.data.accountsTotal) this.loadAccounts(false) },
  async selectAccount(event) {
    if (this.data.busy) return
    const account = this.data.accounts.find(item => item.id === event.currentTarget.dataset.id)
    if (!account) return
    this.searchRevision = (this.searchRevision || 0) + 1
    const revision = this.accountRevision = (this.accountRevision || 0) + 1
    this.setData({ selectedAccount: account, group: null, owner: false, keyword: '', users: [], selectedUser: null, searched: false, searching: false, error: '' })
    try {
      const group = await http.request(base + '/' + account.id + '/members')
      if (revision !== this.accountRevision || !this.data.sharing) return
      const statuses = { active: '共同编辑', pending: '待接受', rejected: '已拒绝', ended: '只读历史', revoked: '已撤销' }
      group.members = (group.members || []).map(item => Object.assign({}, item, { statusName: item.userId === group.ownerUserId ? '创建人' : statuses[item.status] || '已退出' }))
      this.setData({ group, owner: group.ownerUserId === getApp().globalData.profile.user.id })
    } catch (failure) { if (revision === this.accountRevision && this.data.sharing) this.setData({ error: failure.message || '账本信息加载失败' }) }
  },
  keywordInput(event) {
    this.searchRevision = (this.searchRevision || 0) + 1
    this.setData({ keyword: event.detail.value, users: [], selectedUser: null, searched: false, searching: false })
  },
  async searchUsers() {
    if (!this.data.canShare || this.data.busy || this.data.searching) return
    const keyword = this.data.keyword.trim()
    if (!keyword) return this.setData({ error: '请输入对方的登录账号' })
    const revision = this.searchRevision = (this.searchRevision || 0) + 1
    this.setData({ searching: true, users: [], selectedUser: null, searched: false, error: '' })
    try {
      const users = await http.request(base + '/users?' + http.query({ keyword }))
      if (revision !== this.searchRevision || !this.data.sharing) return
      this.setData({ users: (users || []).map(item => Object.assign({}, item, { organizationText: item.organizations && item.organizations.length ? item.organizations.join('、') : '无有效组织' })), searched: true })
    } catch (failure) { if (revision === this.searchRevision && this.data.sharing) this.setData({ error: failure.message || '账号搜索失败' }) }
    finally { if (revision === this.searchRevision) this.setData({ searching: false }) }
  },
  selectUser(event) {
    const user = this.data.users.find(item => item.id === event.detail.id)
    if (user) this.setData({ selectedUser: user, error: '' })
  },
  async sendInvitation() {
    const account = this.data.selectedAccount, user = this.data.selectedUser
    if (!account || !user || !this.data.owner || !this.data.canShare || this.data.busy || !this.data.group || this.data.group.endedAt) return
    if (!await ui.confirm('发送邀请会将账本转为共享；对方接受后可查看和编辑全部历史流水及附件，共同记录不会恢复为个人私有。确认发送邀请？')) return
    if (!this.data.sharing || this.data.busy || this.data.selectedAccount?.id !== account.id || this.data.selectedUser?.id !== user.id || !this.data.owner || !this.data.group || this.data.group.endedAt) return
    this.setData({ busy: true, error: '' })
    try {
      await http.request(base + '/' + account.id + '/invitations', { method: 'POST', data: { userName: user.userName } })
      this.setData({ sharing: false, selectedAccount: null, selectedUser: null, group: null, users: [] })
      wx.showToast({ title: '邀请已发送' })
    } catch (failure) { this.setData({ error: failure.message || '发送邀请失败' }) }
    finally { this.setData({ busy: false }) }
  },
  async replyInvitation(event) {
    if (!this.data.canShare || this.data.busy) return
    const id = event.currentTarget.dataset.id, accept = event.currentTarget.dataset.action === 'accept'
    this.setData({ busy: true, error: '' })
    try { await http.request(base + '/invitations/' + id + '/reply', { method: 'POST', data: { accept } }); await this.loadInvitations(); wx.showToast({ title: accept ? '已加入账本' : '已拒绝邀请' }) }
    catch (failure) { this.setData({ error: failure.message || '处理邀请失败' }) }
    finally { this.setData({ busy: false }) }
  },
  async removeMember(event) {
    const account = this.data.selectedAccount, group = this.data.group, user = event.currentTarget.dataset.user
    const member = group && group.members.find(item => item.userId === user)
    if (!account || !member || !this.data.canShare || this.data.busy || group.endedAt || user === group.ownerUserId || (!this.data.owner && user !== this.data.userId) || !['active', 'pending'].includes(member.status)) return
    const message = member.status === 'pending' ? '确认撤销此邀请？' : '结束共享后，所有成员只能查看历史，不能再新增或修改；历史记录和审计将保留。确认结束共享？'
    if (!await ui.confirm(message)) return
    this.setData({ busy: true, error: '' })
    try {
      await http.request(base + '/' + account.id + '/members/' + user, { method: 'DELETE' })
      this.setData({ busy: false })
      await this.selectAccount({ currentTarget: { dataset: { id: account.id } } })
      wx.showToast({ title: member.status === 'pending' ? '邀请已撤销' : '共享已结束', icon: 'none' })
    } catch (failure) { this.setData({ error: failure.message || '操作失败' }) }
    finally { this.setData({ busy: false }) }
  },
})
