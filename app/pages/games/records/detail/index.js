const http = require('../../../../services/request'), session = require('../../../../services/session'), ui = require('../../../../services/ui');
Page({
    data: { loading: true, error: '', row: null, tiles: [], visualTiles: [], position: 0, lastIndex: -1, seconds: 0, playing: false, replaying: false, replayAvailable: false, speedIndex: 1, speedOptions: ['0.5×', '1×', '2×', '4×', '8×', '16×'], totalSteps: 0 },
    onLoad(options) { this.id = options.id; if (session.guard('games-records:read')) this.load(); },
    onHide() { this.pause(); },
    onUnload() { this.disposed = true; this.pause(); },
    async load() {
        if (!this.id) { this.setData({ loading: false, error: '记录标识缺失' }); return; }
        this.setData({ loading: true, error: '' });
        try {
            const row = require('../../../../services/games').record(await http.request('/games/records/' + encodeURIComponent(this.id) + '/replay'));
            if (this.disposed) return;
            const board = JSON.parse(row.board), size = row.game === 'gomoku' ? 225 : 16;
            if (!Array.isArray(board.cells) || board.cells.length !== size) throw new Error('记录棋盘不完整');
            this.board = board;
            // 仅完整且可还原最终棋盘的棋谱允许回放；旧记录仍显示真实终盘。
            const replay = Array(225).fill(0); let previous = 0;
            const valid = row.game === 'gomoku' && Array.isArray(board.steps) && board.steps.length === row.moves && board.steps.every((step, index) => {
                if (!Number.isInteger(step.index) || step.index < 0 || step.index >= 225 || replay[step.index] || !Number.isFinite(step.seconds) || step.seconds < previous) return false;
                replay[step.index] = index % 2 + 1; previous = step.seconds; return true;
            }) && replay.every((value, index) => value === board.cells[index]);
            this.setData({ row, maxTile: Math.max(...board.cells), startedText: ui.dateTime(row.startedAt), endedText: ui.dateTime(row.endedAt), replayAvailable: valid && board.steps.length > 0, totalSteps: valid ? board.steps.length : 0,
                blackName: board.online ? board.myColor === 1 ? '你' : '好友' : board.opponent === 'ai' ? '你' : '黑棋', whiteName: board.online ? board.myColor === 2 ? '你' : '好友' : board.opponent === 'ai' ? '电脑' : '白棋', modeName: board.online ? '好友联机' : board.opponent === 'ai' ? ({ low: '低难度', medium: '中难度', high: '高难度' }[board.difficulty] || '中难度') : '双人同屏' });
            this.finalBoard();
        } catch (e) { if (!this.disposed) this.setData({ error: e.message }); }
        finally { if (!this.disposed) this.setData({ loading: false }); }
    },
    pause() { clearTimeout(this.timer); if (!this.disposed) this.setData({ playing: false }); },
    finalBoard() {
        this.pause(); if (!this.board) return;
        const steps = this.board.steps || [];
        this.setData({ tiles: this.board.cells.map((value, index) => ({ value, index })), visualTiles: this.board.cells.flatMap((value, index) => value ? [{ value, index }] : []), lastIndex: steps.length ? steps[steps.length - 1].index : -1, seconds: this.data.row.durationSeconds, position: steps.length, replaying: false });
    },
    paint(position) {
        const cells = Array(225).fill(0), steps = this.board.steps;
        steps.slice(0, position).forEach((step, index) => { cells[step.index] = index % 2 + 1; });
        this.setData({ tiles: cells.map((value, index) => ({ value, index })), position, replaying: true, lastIndex: position ? steps[position - 1].index : -1, seconds: position ? steps[position - 1].seconds : 0 });
    },
    toggle() {
        if (this.data.playing) return this.pause();
        if (!this.data.replayAvailable) return;
        if (!this.data.replaying || this.data.position >= this.data.totalSteps) this.paint(0);
        this.setData({ playing: true }); this.schedule();
    },
    schedule() {
        clearTimeout(this.timer);
        if (!this.data.playing || this.data.position >= this.data.totalSteps) return this.pause();
        // 按棋谱时间间隔播放，长考最多停留三秒，倍速与暂停互不绑定。
        const next = this.board.steps[this.data.position], delay = Math.max(300, Math.min(3000, (next.seconds - this.data.seconds) * 1000)) / [0.5, 1, 2, 4, 8, 16][this.data.speedIndex];
        this.timer = setTimeout(() => { if (this.disposed) return; this.paint(this.data.position + 1); this.schedule(); }, delay);
    },
    speed(e) { this.setData({ speedIndex: Number(e.detail.value) }); if (this.data.playing) this.schedule(); },
    seek(e) { this.pause(); this.paint(Number(e.detail.value)); },
    step(e) { this.pause(); this.paint(Math.max(0, Math.min(this.data.totalSteps, this.data.position + Number(e.currentTarget.dataset.delta)))); },
    stopScroll() {}
});
