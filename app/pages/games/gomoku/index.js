const local = require('../../../services/games').page('gomoku'), online = require('../../../services/gomoku-online');
Page(Object.assign({}, local, {
    data: Object.assign({}, local.data, online.data, { onlineMode: false, thinkDialog: false, thinkInput: '60' }),
    onLoad(options) {
        this.mode = options.mode === 'online' || options.matchId ? 'online' : 'local';
        this.setData({ onlineMode: this.mode === 'online' });
        (this.mode === 'online' ? online : local).onLoad.call(this, options);
    },
    onShow() { (this.mode === 'online' ? online : local).onShow.call(this); },
    onHide() { (this.mode === 'online' ? online : local).onHide.call(this); },
    onUnload() { (this.mode === 'online' ? online : local).onUnload.call(this); },
    load() { return (this.mode === 'online' ? online : local).load.call(this); },
    start() { return this.mode === 'online' ? online.startMatch.call(this) : local.start.call(this); },
    online() { this.setData({ friendDialog: true, friendError: '' }); this.contacts(true); },
    async inviteFriend(e) {
        if (this.data.busy || !this.data.canPlay) return;
        if (this.mode !== 'online' && !await this.flush()) return;
        const targetUserId = e.currentTarget.dataset.id;
        if (!targetUserId) return;
        // 在本页切换联机棋盘；本地存档先排空，邀请失败时仍可回到原棋局。
        if (this.mode !== 'online') { local.onHide.call(this); this.mode = 'online'; online.onLoad.call(this); this.setData({ onlineMode: true, active: null }); }
        if (await this.send('invite', { targetUserId, setup: true })) this.setData({ friendDialog: false });
        online.onShow.call(this);
    },
    async localMode() {
        if (this.data.busy) return;
        online.onHide.call(this); this.mode = 'local'; this.setData({ onlineMode: false, error: '' });
        local.onLoad.call(this); local.onShow.call(this);
    },
    editThink() {
        if (this.data.busy || !this.data.canPlay || (this.mode === 'online' ? !this.data.active || this.data.active.status !== 'ready' : this.data.hasSession && !this.data.finished)) return;
        this.setData({ thinkDialog: true, thinkInput: String(this.data.thinkSeconds || 60) });
    },
    thinkInput(e) { this.setData({ thinkInput: e.detail.value }); },
    closeThink() { this.setData({ thinkDialog: false }); },
    async saveThink() {
        const seconds = Number(this.data.thinkInput);
        if (!Number.isInteger(seconds) || seconds < 10 || seconds > 600) return wx.showToast({ title: '请输入 10 至 600 秒', icon: 'none' });
        if (this.mode === 'online') { if (!await this.send('settings', { thinkSeconds: seconds })) return; }
        else this.setData({ thinkSeconds: seconds });
        this.setData({ thinkDialog: false });
    },
    stopTap() {},
    poll: online.poll, updateClock: online.updateClock, matchFinished: online.matchFinished,
    contacts: online.contacts, moreFriends: online.moreFriends, closeFriends: online.closeFriends,
    select: online.select, act: online.act, send: online.send, chooseFirst: online.chooseFirst, confirmChoice: online.confirmChoice
}));
