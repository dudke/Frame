const http = require('./request'), session = require('./session'), ui = require('./ui'), base = '/games/gomoku/online';
function showMatch(page, active) {
    if (page.disposed || !active) return;
    const previous = page.data.active && Object.assign({}, page.data.active);
    if (previous && previous.id === active.id && active.version < previous.version) return;
    if (active.serverNow) page.serverOffset = Date.parse(active.serverNow) - Date.now();
    const patch = { myTurn: active.status === 'active' && (active.moves % 2 === 0 ? 1 : 2) === active.myColor, thinkSeconds: active.thinkSeconds || 60 };
    if (!previous || previous.id !== active.id) patch.active = Object.assign({}, active, { tiles: active.cells.map((value, index) => ({ value, index })) });
    else {
        Object.keys(active).forEach(key => { if (key !== 'cells' && key !== 'tiles') patch['active.' + key] = active[key]; });
        active.cells.forEach((value, index) => { if (previous.cells[index] !== value) { patch['active.cells[' + index + ']'] = value; patch['active.tiles[' + index + '].value'] = value; } });
    }
    page.setData(patch); page.updateClock();
    if (previous && previous.id === active.id && previous.thinkSeconds !== active.thinkSeconds) wx.showToast({ title: '思考时间已改为 ' + active.thinkSeconds + ' 秒', icon: 'none', duration: 3000 });
    if (active.status === 'finished' && (!previous || previous.status !== 'finished')) page.matchFinished(active);
    if (active.status === 'confirming' && (!previous || previous.status !== 'confirming')) wx.showModal({ title: '请重新选择先手', content: active.message, showCancel: false, confirmText: '确认重选', success: result => {
        if (result.confirm && !page.disposed && page.data.canPlay && page.data.active && page.data.active.status === 'confirming' && page.data.active.round === active.round) page.confirmChoice();
    } });
}
module.exports = {
    data: { rows: [], statusNames: { pending: '等待接受', ready: '准备就绪', choosing: '选择先手', confirming: '等待双方确认', active: '进行中', paused: '已暂停', declined: '已拒绝', cancelled: '已取消', expired: '已过期', finished: '已结束' }, active: null, friends: [], friend: 0, friendPage: 0, friendTotal: 0, friendLoading: false, friendDialog: false, friendError: '', error: '', busy: false, canPlay: false, countdown: 0, thinkSeconds: 60, seconds: 0, myTurn: false },
    onLoad(options = {}) {
        this.disposed = false; this.targetMatch = options.matchId || '';
        if (session.guard('games-gomoku:read')) this.setData({ canPlay: session.can('games-gomoku:play') });
    },
    onShow() {
        if (!session.guard('games-gomoku:read')) return;
        this.visible = true; this.poll(); clearInterval(this.clockTimer);
        this.clockTimer = setInterval(() => this.updateClock(), 250);
    },
    onHide() { this.visible = false; clearTimeout(this.timer); clearInterval(this.clockTimer); },
    onUnload() { this.disposed = true; this.visible = false; clearTimeout(this.timer); clearInterval(this.clockTimer); },
    updateClock() {
        const active = this.data.active; if (!active || this.disposed) return;
        const now = active.pausedAt ? Date.parse(active.pausedAt) : Date.now() + (this.serverOffset || 0);
        const deadline = active.status === 'choosing' ? active.choiceDeadline : ['active', 'paused'].includes(active.status) ? active.turnDeadline : null;
        const countdown = deadline ? Math.max(0, Math.ceil((Date.parse(deadline) - now) / 1000)) : 0;
        const end = active.pausedAt || active.endedAt;
        const seconds = active.startedAt ? Math.max(0, Math.floor(((end ? Date.parse(end) : now) - Date.parse(active.startedAt)) / 1000 - (active.pausedSeconds || 0))) : 0;
        if (countdown !== this.data.countdown || seconds !== this.data.seconds) this.setData({ countdown, seconds });
    },
    async poll() {
        clearTimeout(this.timer); if (!this.visible || this.disposed) return;
        if (!this.data.busy) await this.load();
        if (this.visible && !this.disposed) this.timer = setTimeout(() => this.poll(), this.data.active && ['choosing', 'confirming', 'active', 'paused'].includes(this.data.active.status) ? 1000 : 3000);
    },
    async load() {
        if (this.fetching || this.disposed || !session.can('games-gomoku:read')) return;
        this.fetching = true;
        const generation = this.mode;
        try {
            let id = this.targetMatch || this.data.active && this.data.active.id;
            if (!id) {
                const r = await http.request(base + '?page=1&pageSize=20');
                if (this.disposed || this.mode !== generation) return;
                const live = r.items.filter(row => ['pending', 'ready', 'choosing', 'confirming', 'active', 'paused'].includes(row.status));
                this.setData({ rows: live }); id = live[0] && live[0].id;
            }
            if (id) {
                const selected = this.data.active, version = selected && selected.version;
                const active = await http.request(base + '/' + encodeURIComponent(id));
                if (!this.disposed && this.mode === generation && !this.data.busy && (!this.data.active || this.data.active.version === version)) { showMatch(this, active); this.targetMatch = ''; }
            }
        } catch (e) { if (!this.disposed && this.mode === generation) this.setData({ error: e.message }); }
        finally { this.fetching = false; }
    },
    async contacts(reset = false) {
        if (this.data.friendLoading || !session.can('chat-contacts:read')) return;
        const page = reset ? 1 : this.data.friendPage + 1;
        this.setData({ friendLoading: true, friendError: '' });
        try {
            const r = await http.request('/personal/chat/contacts/page?tab=contacts&page=' + page + '&pageSize=20');
            if (!this.disposed) this.setData({ friends: (reset ? [] : this.data.friends).concat(r.items.filter(x => !x.blocked)), friendPage: page, friendTotal: r.total });
        } catch (e) { if (!this.disposed) this.setData({ friendError: e.message }); }
        finally { if (!this.disposed) this.setData({ friendLoading: false }); }
    },
    moreFriends() { if (this.data.friendPage * 20 < this.data.friendTotal) this.contacts(); },
    closeFriends() { if (!this.data.busy) this.setData({ friendDialog: false }); },
    matchFinished(active) {
        if (this.notifiedMatch === String(active.id)) return;
        this.notifiedMatch = String(active.id);
        const reason = active.message && active.message.includes('超时') ? active.message + '。' : '';
        const summary = active.moves === 0 ? '本局未落子，不计入我的记录。' : '共 ' + active.moves + ' 步，记录已保存。';
        wx.showModal({ title: active.winner === 0 ? '本局和棋' : active.winner === active.myColor ? '你获胜了' : '好友获胜', content: reason + summary, showCancel: false });
    },
    async select(e) { this.targetMatch = String(e.currentTarget.dataset.id); await this.load(); },
    startMatch() {
        if (!this.data.active || this.data.active.status !== 'ready' || this.data.busy || !this.data.canPlay) return;
        wx.showActionSheet({ itemList: ['随机先行', '指定先行'], success: r => this.send('start', { mode: r.tapIndex === 0 ? 'random' : 'specified' }) });
    },
    chooseFirst(e) { this.send('choose', { first: Number(e.currentTarget.dataset.first), round: this.data.active.round }); },
    confirmChoice() { this.send('confirm', { round: this.data.active.round }); },
    act(e) {
        const d = e.currentTarget.dataset, action = d.action;
        return this.send(action, action === 'respond' || action === 'pause-response' ? { accept: d.accept === 'yes' } : action === 'move' ? { index: Number(d.index) } : {});
    },
    async send(action, extra = {}) {
        if (!session.can('games-gomoku:play') || this.data.busy || this.disposed) return false;
        if (action === 'resign' && !await ui.confirm('确定认输并结束本局？')) return false;
        const active = this.data.active && Object.assign({}, this.data.active, { cells: this.data.active.cells.slice(), tiles: this.data.active.tiles.map(tile => Object.assign({}, tile)) });
        if (action !== 'invite' && !active) return false;
        if (action === 'move' && (!this.data.myTurn || !Number.isInteger(extra.index) || extra.index < 0 || extra.index >= 225 || active.cells[extra.index])) return false;
        const fingerprint = JSON.stringify([action, action === 'invite' ? null : active && active.id, action === 'invite' ? null : active && active.version, extra]);
        if (!this.command || this.command.fingerprint !== fingerprint) this.command = { fingerprint, data: Object.assign({ version: active && active.version, clientRequestId: ui.uuid() }, extra) };
        this.setData({ busy: true, error: '', friendError: '' });
        if (action === 'move') { const cells = active.cells.slice(); cells[extra.index] = active.myColor; showMatch(this, Object.assign({}, active, { cells, moves: active.moves + 1, lastIndex: extra.index })); }
        try {
            const r = await http.request(base + (action === 'invite' ? '' : '/' + active.id + '/' + action), { method: 'POST', data: this.command.data });
            if (this.disposed) return false;
            showMatch(this, r); this.command = null;
            return true;
        } catch (e) {
            if (!this.disposed) {
                this.setData({ error: e.message, friendError: action === 'invite' ? e.message : '' });
                if (active) { showMatch(this, active); try { showMatch(this, await http.request(base + '/' + active.id)); } catch (_) { /* 保留原幂等命令供重试。 */ } }
            }
            return false;
        } finally { if (!this.disposed) this.setData({ busy: false }); }
    }
};
