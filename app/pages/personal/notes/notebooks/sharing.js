const noteBooks = require('../../../../services/note-books')
const session = require('../../../../services/session')
const http = require('../../../../services/request')
const ui = require('../../../../services/ui')
const base = '/personal/notes/notebooks'
const bookPath = id => base + '/' + id
module.exports = {
  data: {
    canShare: false, books: [], invitations: [], sharedBook: null, members: [],
    sharing: false, loading: false, shareBusy: false, shareError: '', error: '',
    keyword: '', users: [], selectedUser: null, searching: false, searched: false,
  },
  showSharing() {
    if (!session.guard()) return
    if (!session.can('notebooks:read')) { this.setData({ error: '当前账号没有便签本查看权限' }); return }
    this.setData({ canShare: session.can('notebooks:share') })
    this.loadInvitations()
  },
  async openSharing() {
    if (!this.data.canShare) return
    this.setData({ sharing: true, sharedBook: null })
    await this.loadShareBooks()
    const last = noteBooks.preferred(this.data.books)
    if (this.data.books.some(book => book.id === last))
      await this.selectBook({ currentTarget: { dataset: { id: last } } })
  },
  closeSharing() {
    if (!this.data.shareBusy && !this.data.searching && !this.data.loading)
      this.setData({ sharing: false, sharedBook: null, shareError: '', error: '' })
  },
  async loadShareBooks() {
    this.setData({ loading: true, error: '' })
    try {
      const result = await http.request(base)
      const user = getApp().globalData.profile.user.id
      this.setData({ books: result.books.map(book => ({ ...book, isOwner: book.createdByUserId === user })) })
    } catch (failure) { ui.error(this, failure) }
    finally { this.setData({ loading: false }) }
  },
  async loadInvitations() {
    try { this.setData({ invitations: await http.request(base + '/invitations') }) }
    catch (failure) { ui.error(this, failure) }
  },
  async selectBook(event) {
    const book = this.data.books.find(item => item.id === event.currentTarget.dataset.id)
    if (!this.data.canShare || !book || this.data.shareBusy || this.data.searching) return
    this.setData({ sharedBook: book, members: [], keyword: '', users: [], selectedUser: null, searched: false, shareError: '' })
    if (book.isOwner) await this.shareAction(async () => this.setData({ members: await http.request(bookPath(book.id) + '/members') }))
  },
  keywordInput(event) {
    this.setData({ keyword: event.detail.value, users: [], selectedUser: null, searched: false })
  },
  async searchUsers() {
    const keyword = this.data.keyword.trim()
    if (!keyword || this.data.searching || this.data.shareBusy || !this.data.sharedBook?.isOwner) return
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
      if (this.data.sharedBook) this.setData({ shareError: failure.message })
      else ui.error(this, failure)
    } finally { this.setData({ shareBusy: false }) }
  },
  async invite() {
    const { sharedBook, selectedUser } = this.data
    if (!sharedBook?.isOwner || !selectedUser || !await ui.confirm('对方接受邀请后，可以共同编辑本内已有及新增便签和附件。退出共享后，便签仍保留在共享便签本中。发送邀请？')) return
    await this.shareAction(async () => {
      await http.request(bookPath(sharedBook.id) + '/invitations', { method: 'POST', data: { userName: selectedUser.userName } })
      this.setData({ selectedUser: null, users: [], keyword: '', searched: false })
      wx.showToast({ title: '邀请已发送' })
      this.setData({ members: await http.request(bookPath(sharedBook.id) + '/members') })
      await this.loadShareBooks()
    })
  },
  reply(event) {
    const { id, action } = event.currentTarget.dataset
    return this.shareAction(async () => {
      await http.request(base + '/invitations/' + id + '/reply', { method: 'POST', data: { accept: action === 'accept' } })
      await Promise.all([this.loadShareBooks(), this.loadInvitations()])
    })
  },
  async removeMember(event) {
    const { id, user } = event.currentTarget.dataset
    const leaving = !user
    if (!await ui.confirm(leaving ? '退出后将无法访问此便签本，已有便签仍保留。确认退出？' : '撤销后对方将无法访问此便签本。确认撤销？')) return
    await this.shareAction(async () => {
      await http.request(bookPath(id) + '/members/' + (user || getApp().globalData.profile.user.id), { method: 'DELETE' })
      if (leaving) { this.setData({ sharedBook: null }); await this.loadShareBooks() }
      else this.setData({ members: await http.request(bookPath(id) + '/members') })
    })
  },
}
