const http = require('../../../services/request'), session = require('../../../services/session'), ui = require('../../../services/ui');
const games = ['', 'twenty-forty-eight', 'gomoku'], results = ['', 'won', 'lost', 'black', 'white', 'draw', 'abandoned'];
Page({
    data: { rows: [], page: 0, total: 0, hasMore: false, loading: false, error: '', canDelete: false, gameIndex: 0, resultIndex: 0, onlineIndex: 0, fromDay: '', toDay: '',
        gameOptions: ['全部游戏', '2048', '五子棋'], resultOptions: ['全部结果', '胜利', '游戏结束', '黑棋获胜', '白棋获胜', '和棋', '已结束游玩'], onlineOptions: ['全部模式', '联机', '非联机'] },
    onLoad(options) { this.setData({ gameIndex: Math.max(0, games.indexOf(options.game || '')) }); },
    onShow() { if (session.guard('games-records:read')) { this.setData({ canDelete: session.can('games-records:delete') }); this.load(true); } },
    onUnload() { this.disposed = true; this.revision = (this.revision || 0) + 1; },
    onReachBottom() { if (!this.data.loading && this.data.hasMore) this.load(); },
    async onPullDownRefresh() { try { await this.load(true); } finally { wx.stopPullDownRefresh(); } },
    filter(e) { this.setData({ [e.currentTarget.dataset.field]: Number(e.detail.value) }); this.load(true); },
    date(e) { this.setData({ [e.currentTarget.dataset.field]: e.detail.value }); this.load(true); },
    clearDates() { this.setData({ fromDay: '', toDay: '' }); this.load(true); },
    async load(reset = false) {
        if (this.data.loading && !reset) return;
        const revision = this.revision = (this.revision || 0) + 1;
        if (this.data.fromDay && this.data.toDay && this.data.fromDay > this.data.toDay) { this.setData({ error: '开始日期不能晚于结束日期', loading: false }); return; }
        const page = reset ? 1 : this.data.page + 1, filters = [];
        if (this.data.fromDay) filters.push({ field: 'startedAt', operator: 'gte', values: [new Date(this.data.fromDay + 'T00:00:00').toISOString()] });
        if (this.data.toDay) { const end = new Date(this.data.toDay + 'T00:00:00'); end.setDate(end.getDate() + 1); filters.push({ field: 'startedAt', operator: 'lt', values: [end.toISOString()] }); }
        this.setData(Object.assign({ loading: true, error: '' }, reset ? { rows: [], page: 0, total: 0, hasMore: false } : {}));
        try {
            const r = await http.request('/games/records?' + http.query({ page, pageSize: 20, game: games[this.data.gameIndex], result: results[this.data.resultIndex], online: ['', 'true', 'false'][this.data.onlineIndex], filters: JSON.stringify(filters) }));
            if (this.disposed || revision !== this.revision) return;
            const rows = r.items.map(row => Object.assign(require('../../../services/games').record(row), { timeText: ui.dateTime(row.startedAt), modeName: row.clientReported ? '非联机' : '好友联机' }));
            const known = new Set(this.data.rows.map(row => row.id));
            this.setData({ rows: reset ? rows : this.data.rows.concat(rows.filter(row => !known.has(row.id))), total: r.total, page, hasMore: r.items.length > 0 && page * 20 < r.total });
        } catch (e) { if (!this.disposed && revision === this.revision) ui.error(this, e); }
        finally { if (!this.disposed && revision === this.revision) this.setData({ loading: false }); }
    },
    open(e) { wx.navigateTo({ url: '/pages/games/records/detail/index?id=' + encodeURIComponent(e.currentTarget.dataset.id) }); },
    retry() { this.load(this.data.page === 0); },
    async remove(e) {
        if (this.removing || !session.can('games-records:delete')) return;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
        if (!row) return;
        this.removing = true;
        try {
            if (!await ui.confirm('删除这条游戏记录？')) return;
            await http.request('/games/records/' + row.id + '/delete', { method: 'POST', data: { version: row.version, clientRequestId: ui.uuid() } });
            if (!this.disposed) await this.load(true);
        } catch (e) { if (!this.disposed) ui.error(this, e); }
        finally { this.removing = false; }
    }
});
