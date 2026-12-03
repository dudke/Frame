const http = require('../../services/request'), session = require('../../services/session'), ui = require('../../services/ui'), notifications = require('../../services/notifications');
Page({
  data: { notices: [], care: [], contacts: [], invitations: [], couples: [], games: [], error: '', busy: false, more: false, canHandle: false, canShare: false, canCouple: false, canPlay: false },
  onLoad(options) { this.focus = options.focus || ''; },
  onShow() {
    if (!session.guard()) return;
    this.visible = true; this.load();
    this.unsubscribe = notifications.subscribe(value => {
      if (!this.visible) return;
      this.setData({ care: value.care, contacts: value.contacts, invitations: value.invitations, couples: value.couples, games: value.games });
      const changed = this.systemCount !== undefined && this.systemCount !== value.systemCount;
      this.systemCount = value.systemCount;
      if (changed && !this.data.busy) this.load();
    });
  },
  onHide() { this.visible = false; if (this.unsubscribe) this.unsubscribe(); },
  onUnload() { this.disposed = true; if (this.unsubscribe) this.unsubscribe(); },
  async load() {
    if (this.data.busy) return;
    this.setData({ busy: true, error: '', canHandle: session.can('chat-contacts:handle'), canShare: session.can('accounting-accounts:share'), canCouple: session.can('couple:invite'), canPlay: session.can('games-gomoku:play') });
    try {
      const results = await Promise.allSettled([getApp().globalData.profile.organizationId ? http.request('/notifications') : Promise.resolve([]), notifications.refresh()]);
      if (this.disposed) return;
      const notices = results[0].status === 'fulfilled' ? results[0].value : [], shared = results[1].status === 'fulfilled' ? results[1].value : null;
      const errors = [results[0].status === 'rejected' ? results[0].reason.message : '', shared ? shared.error : '邀请读取失败'].filter(Boolean);
      this.setData(Object.assign({ notices, more: notices.length === 100, error: errors.join('；') }, shared ? { care: shared.care, contacts: shared.contacts, invitations: shared.invitations, couples: shared.couples, games: shared.games } : {}), () => {
        if (/^(notice|contact|accounting|couple|game|care)-\d+$/.test(this.focus)) wx.pageScrollTo({ selector: '#' + this.focus, duration: 250, fail() {} });
        this.focus = '';
      });
      notifications.markSeen();
    } finally { if (!this.disposed) this.setData({ busy: false }); }
  },
  async readCare(e) { try { const row=this.data.care.find(x=>String(x.id)===String(e.currentTarget.dataset.id)); if(row?.targetUrl && /^\/pages\/personal\/couple\/question\/index\?id=\d+$/.test(row.targetUrl)) { await http.request('/personal/couple/reminders/'+row.id+'/read',{method:'POST'}); wx.navigateTo({url:row.targetUrl}); return; } await http.request('/personal/couple/reminders/' + e.currentTarget.dataset.id + '/read', { method: 'POST' }); await this.load(); } catch (error) { this.setData({ error: error.message }); } },
  async more() {
    if (this.data.busy || !this.data.notices.length) return;
    this.setData({ busy: true });
    try { const rows = await http.request('/notifications?before=' + this.data.notices[this.data.notices.length - 1].id); if (!this.disposed) this.setData({ notices: this.data.notices.concat(rows), more: rows.length === 100 }); }
    catch (e) { if (!this.disposed) this.setData({ error: e.message }); }
    finally { if (!this.disposed) this.setData({ busy: false }); }
  },
  async read(e) { try { await http.request('/notifications/' + e.currentTarget.dataset.id + '/read', { method: 'PUT' }); await this.load(); } catch (e) { this.setData({ error: e.message }); } },
  openGame(e) {
    if (!session.can('games-gomoku:read')) return;
    const id = String(e.currentTarget.dataset.id), pages = getCurrentPages();
    const existing = pages.map((page, index) => ({ page, index })).reverse().find(item => item.page.route === 'pages/games/gomoku/index' && item.page.mode === 'online' && item.page.data.active && String(item.page.data.active.id) === id);
    if (existing) wx.navigateBack({ delta: pages.length - 1 - existing.index });
    else wx.navigateTo({ url: '/pages/games/gomoku/index?mode=online&matchId=' + encodeURIComponent(id) });
  },
  async reply(e) {
    if (this.data.busy) return;
    const d = e.currentTarget.dataset, accept = d.accept === 'yes';
    this.setData({ busy: true, error: '' });
    try {
      if (d.kind === 'contact') await http.request('/personal/chat/contacts/' + d.id + '/handle', { method: 'POST', data: { version: d.version, accept, clientRequestId: ui.uuid() } });
      else if (d.kind === 'accounting') await http.request('/personal/accounting/accounts/invitations/' + d.id + '/reply', { method: 'POST', data: { accept } });
      else if (d.kind === 'couple') await http.request('/personal/couple/invitations/' + d.id + '/' + (accept ? 'accept' : 'revoke'), { method: 'POST', data: accept ? { clientRequestId: ui.uuid(), source: 'app' } : undefined });
      else {
        const fingerprint = JSON.stringify([d.id, d.version, accept]);
        if (!this.command || this.command.fingerprint !== fingerprint) this.command = { fingerprint, data: { accept, version: d.version, clientRequestId: ui.uuid() } };
        await http.request('/games/gomoku/online/' + d.id + '/respond', { method: 'POST', data: this.command.data }); this.command = null;
      }
      this.setData({ busy: false }); await this.load();
      if (d.kind === 'game' && accept) this.openGame(e); else wx.showToast({ title: accept ? '已同意' : '已拒绝' });
    } catch (e) { this.setData({ error: e.message, busy: false }); await notifications.refresh(); }
  }
});
