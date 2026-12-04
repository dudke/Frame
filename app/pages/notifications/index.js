const http = require('../../services/request'), session = require('../../services/session'), ui = require('../../services/ui'), notifications = require('../../services/notifications');
function notificationRows(value) {
  const { withReadState } = notifications;
  return {
    care: value.care,
    contacts: withReadState('contact', value.contacts),
    invitations: withReadState('accounting', value.invitations),
    notebooks: withReadState('notebook', value.notebooks),
    todoLists: withReadState('todoList', value.todoLists),
    couples: withReadState('couple', value.couples),
    games: withReadState('game', value.games)
  };
}
Page({
  data: { notices: [], notebooks: [], todoLists: [], care: [], contacts: [], invitations: [], couples: [], games: [], error: '', busy: false, more: false, canHandle: false, canShare: false, canCouple: false, canPlay: false },
  onLoad(options) { this.focus = options.focus || ''; },
  onShow() {
    if (!session.guard()) return;
    this.visible = true; this.load();
    this.unsubscribe = notifications.subscribe(value => {
      if (!this.visible) return;
      this.setData(notificationRows(value));
      const changed = this.systemCount !== undefined && this.systemCount !== value.systemCount;
      this.systemCount = value.systemCount;
      if (changed && !this.data.busy) this.load();
    });
  },
  onHide() { this.visible = false; if (this.unsubscribe) this.unsubscribe(); },
  onUnload() { this.disposed = true; if (this.unsubscribe) this.unsubscribe(); },
  async load() {
    if (this.data.busy) return;
    this.setData({ busy: true, error: '', canNotebook: session.can("notebooks:share"), canTodoList: session.can("todos-lists:share"), canHandle: session.can('chat-contacts:handle'), canShare: session.can('accounting-accounts:share'), canCouple: session.can('couple:invite'), canPlay: session.can('games-gomoku:play') });
    try {
      const results = await Promise.allSettled([getApp().globalData.profile.organizationId ? http.request('/notifications') : Promise.resolve([]), notifications.refresh()]);
      if (this.disposed) return;
      const notices = results[0].status === 'fulfilled' ? results[0].value : [], shared = results[1].status === 'fulfilled' ? results[1].value : null;
      const errors = [results[0].status === 'rejected' ? results[0].reason.message : '', shared ? shared.error : '邀请读取失败'].filter(Boolean);
      this.setData(Object.assign({ notices, more: notices.length === 100, error: errors.join('；') }, shared ? notificationRows(shared) : {}), () => {
        if (/^(notice|contact|accounting|couple|game|care|notebook|todoList)-\d+$/.test(this.focus)) wx.pageScrollTo({ selector: '#' + this.focus, duration: 250, fail() {} });
        this.focus = '';
      });
    } finally { if (!this.disposed) this.setData({ busy: false }); }
  },
  async readCare(e) {
    const row = this.data.care.find(x => String(x.id) === String(e.currentTarget.dataset.id));
    if (!row) return;
    try {
      if (!row.readAt) {
        await http.request('/personal/couple/reminders/' + row.id + '/read', { method: 'POST' });
        await notifications.refresh();
      }
      if (row.targetUrl && /^\/pages\/personal\/couple\/(calendar|plans|album|capsule|question|period|pregnancy|profile)\/index\?id=\d+(&tab=[a-z]+)?$/.test(row.targetUrl)) wx.navigateTo({ url: row.targetUrl });
      else wx.showModal({ title: row.title || '通知详情', content: row.content || '', showCancel: false });
    } catch (error) { this.setData({ error: error.message }); }
  },
  async more() {
    if (this.data.busy || !this.data.notices.length) return;
    this.setData({ busy: true });
    try { const rows = await http.request('/notifications?before=' + this.data.notices[this.data.notices.length - 1].id); if (!this.disposed) this.setData({ notices: this.data.notices.concat(rows), more: rows.length === 100 }); }
    catch (e) { if (!this.disposed) this.setData({ error: e.message }); }
    finally { if (!this.disposed) this.setData({ busy: false }); }
  },
  async openNotice(e) {
    const row = this.data.notices.find(x => String(x.id) === String(e.currentTarget.dataset.id));
    if (!row) return;
    wx.showModal({ title: row.title || '通知详情', content: row.content || '', showCancel: false });
    if (row.readAt) return;
    try {
      await http.request('/notifications/' + row.id + '/read', { method: 'PUT' });
      if (!this.disposed) this.setData({ notices: this.data.notices.map(item => item.id === row.id ? Object.assign({}, item, { readAt: new Date().toISOString() }) : item) });
      await notifications.refresh();
    } catch (error) { if (!this.disposed) this.setData({ error: error.message }); }
  },
  openInvitation(e) {
    const { kind, id } = e.currentTarget.dataset;
    const item = notifications.openInvitation(kind, id);
    if (item) wx.showModal({ title: item.title, content: item.content, showCancel: false });
  },
  openGame(e) {
    if (!session.can('games-gomoku:read')) return;
    notifications.openInvitation('game', e.currentTarget.dataset.id);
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
      else if (d.kind === 'notebook' || d.kind === 'todoList') await http.request((d.kind === 'notebook' ? '/personal/notes/notebooks' : '/personal/todos/lists') + '/invitations/' + d.id + '/reply', { method: 'POST', data: { accept } });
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
