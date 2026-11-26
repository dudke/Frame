const http = require('../../services/request')
const session = require('../../services/session')
const ui = require('../../services/ui')
Page({
  data: { notices: [], contacts: [], invitations: [], couples: [], games: [], error: '', busy: false, more: false, canHandle: false, canShare: false, canCouple: false, canPlay: false },
  onShow() { if (session.guard()) this.load() },
  async load() {
    this.setData({ busy: true, error: '', canHandle: session.can('chat-contacts:handle'), canShare: session.can('accounting-accounts:share'), canCouple: session.can('couple:invite'), canPlay: session.can('games-gomoku:play') })
    const profile = getApp().globalData.profile
    const results = await Promise.allSettled([
      profile.organizationId ? http.request('/notifications') : Promise.resolve([]),
      session.can('chat-contacts:read') ? http.request('/personal/chat/contacts/notifications') : Promise.resolve({ items: [] }),
      session.can('accounting-accounts:read') ? http.request('/personal/accounting/accounts/invitations') : Promise.resolve([]),
      session.can('couple:read') ? http.request('/personal/couple') : Promise.resolve(null),
      session.can('games-gomoku:read') ? http.request('/games/gomoku/online/invitations') : Promise.resolve([]),
    ])
    const home = results[3].status === 'fulfilled' ? results[3].value : null
    const names = ['系统通知', '联系人通知', '共同记账邀请', '共享空间邀请', '游戏邀请']
    const failures = results.map((result, index) => result.status === 'rejected' ? names[index] + '：' + (result.reason && result.reason.message || '加载失败') : '').filter(Boolean)
    this.setData({ notices: results[0].status === 'fulfilled' ? results[0].value : [], contacts: results[1].status === 'fulfilled' ? results[1].value.items : [], invitations: results[2].status === 'fulfilled' ? results[2].value : [], couples: home ? home.invites.filter(item => item.secondUserId === home.userId) : [], games: results[4].status === 'fulfilled' ? results[4].value : [], more: results[0].status === 'fulfilled' && results[0].value.length === 100, error: failures.length ? failures.join('；') + '，请刷新重试' : '', busy: false })
  },
  async more() { if (this.data.busy || !this.data.notices.length) return; this.setData({ busy: true }); try { const rows = await http.request('/notifications?before=' + this.data.notices[this.data.notices.length - 1].id); this.setData({ notices: this.data.notices.concat(rows), more: rows.length === 100 }) } catch (e) { this.setData({ error: e.message }) } finally { this.setData({ busy: false }) } },
  async read(e) { try { await http.request('/notifications/' + e.currentTarget.dataset.id + '/read', { method: 'PUT' }); await this.load() } catch (error) { this.setData({ error: error.message }) } },
  async reply(e) {
    if (this.data.busy) return
    const d = e.currentTarget.dataset, accept = d.accept === 'yes'
    this.setData({ busy: true, error: '' })
    try {
      if (d.kind === 'contact') await http.request('/personal/chat/contacts/' + d.id + '/handle', { method: 'POST', data: { version: d.version, accept, clientRequestId: ui.uuid() } })
      else if (d.kind === 'accounting') await http.request('/personal/accounting/accounts/invitations/' + d.id + '/reply', { method: 'POST', data: { accept } })
      else if (d.kind === 'couple') await http.request('/personal/couple/invitations/' + d.id + '/' + (accept ? 'accept' : 'revoke'), { method: 'POST', data: accept ? { clientRequestId: ui.uuid(), source: 'app' } : undefined })
      else await http.request('/games/gomoku/online/' + d.id + '/respond', { method: 'POST', data: { accept, version: d.version, clientRequestId: ui.uuid() } })
      await this.load(); wx.showToast({ title: accept ? '已同意' : '已拒绝' })
    } catch (error) { this.setData({ error: error.message, busy: false }) }
  },
})
