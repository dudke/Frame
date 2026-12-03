// 棋盘即时更新；后台仅保留一个在途命令和一个最新快照，失败沿用原幂等键重试。
const http = require('./request'), session = require('./session'), ui = require('./ui');
const ai = require('./gomoku-ai');
const DIRECTIONS = ['left', 'right', 'up', 'down'];
// 页面退出后仍排空在途存档；本次小程序进程内重新进入可接回失败的快照。
const recovering = new Map();
function spawn(cells) {
    const next = cells.slice(), empty = [];
    next.forEach((v, i) => { if (!v) empty.push(i); });
    if (empty.length) next[empty[Math.floor(Math.random() * empty.length)]] = Math.random() < .9 ? 2 : 4;
    return next;
}
function slide(cells, direction) {
    const next = Array(16).fill(0), motions = [];
    let score = 0;
    for (let line = 0; line < 4; line++) {
        const indexes = Array.from({ length: 4 }, (_, i) => direction === 'left' ? line * 4 + i : direction === 'right' ? line * 4 + 3 - i : direction === 'up' ? i * 4 + line : (3 - i) * 4 + line);
        const sources = indexes.filter(i => cells[i]);
        let target = 0;
        for (let i = 0; i < sources.length; i++) {
            const from = sources[i], to = indexes[target++];
            next[to] = cells[from]; motions.push({ from, to });
            if (cells[from] === cells[sources[i + 1]]) {
                next[to] *= 2; score += next[to];
                motions.push({ from: sources[++i], to });
            }
        }
    }
    return { cells: next, score, motions, changed: next.some((v, i) => v !== cells[i]) };
}
function winner(cells) {
    for (let i = 0; i < cells.length; i++) if (cells[i] && ai.wins(cells, i, cells[i])) return cells[i];
    return 0;
}
function resultLabel(game, board, result) {
    if (result === 'abandoned') return '已结束游玩';
    if (game !== 'gomoku') return board.cells.some(x => x >= 2048) ? '挑战成功' : '本局结束';
    const color = board.timeoutWinner || winner(board.cells);
    return !color ? '本局和棋' : board.opponent === 'ai' ? (color === 1 ? '你获胜了' : '电脑获胜') : (color === 1 ? '黑棋获胜' : '白棋获胜');
}
function page(game) {
    const code = 'games-' + game, size = game === 'gomoku' ? 225 : 16;
    return {
        data: {
            tiles: Array.from({ length: size }, (_, index) => ({ index, value: 0 })), visualTiles: [],
            score: 0, maxTile: 0, moves: 0, seconds: 0, busy: false, syncing: false, unsaved: false,
            error: '', finished: false, hasSession: false, canPlay: false, victory: false,
            opponent: 'ai', difficulty: 'medium', thinking: false, lastIndex: -1, thinkSeconds: 60, turnSeconds: 60,
            difficulties: [{ code: 'low', label: '低' }, { code: 'medium', label: '中' }, { code: 'high', label: '高' }]
        },
        onLoad() {
            this.actor = String(getApp().globalData.profile?.user.id || '');
            this.recoveryKey = this.actor + ':' + game;
            this.startKey = ui.uuid(); this.aiRevision = 0; this.tileId = 0;
            if (session.guard(code + ':read')) {
                this.setData({ canPlay: session.can(code + ':play') });
                if (this.data.canPlay) this.load();
            }
        },
        sameActor() { return String(getApp().globalData.profile?.user.id || '') === this.actor; },
        valid() { return !this.disposed && this.sameActor(); },
        update(values) { if (this.valid()) this.setData(values); },
        onShow() {
            this.visible = true; this.lastTick = Date.now();
            clearInterval(this.timer);
            this.timer = setInterval(() => {
                const now = Date.now(), elapsed = Math.floor((now - this.lastTick) / 1000);
                if (!elapsed) return;
                this.lastTick += elapsed * 1000;
                if (!this.valid() || !this.row || this.data.finished || this.data.busy || this.data.error) return;
                this.setData({ seconds: this.data.seconds + elapsed });
                if (game === 'gomoku' && this.board && this.board.turnDeadline) {
                    const remaining = Math.max(0, Math.ceil((this.board.turnDeadline - now) / 1000));
                    this.setData({ turnSeconds: remaining });
                    if (!remaining) { this.timeoutTurn(); return; }
                }
                if (this.data.seconds >= (this.lastTimeSave || 0) + 15) {
                    this.lastTimeSave = this.data.seconds;
                    this.queueSave();
                }
            }, 1000);
            this.scheduleAi();
        },
        onHide() {
            this.visible = false; this.cancelAi(); clearInterval(this.timer);
            this.settleAnimation(); this.flush();
        },
        onUnload() {
            this.visible = false; this.cancelAi(); clearInterval(this.timer);
            if (this.pending || this.latest || this.sending) recovering.set(this.recoveryKey, this);
            this.settleAnimation(); this.flush(); this.disposed = true;
        },
        cancelAi() {
            this.aiRevision++; this.update({ thinking: false });
        },
        settleAnimation() {
            clearTimeout(this.animationTimer); this.animating = false; this.queuedDirection = null;
            if (game === 'twenty-forty-eight' && this.board) this.render2048();
        },
        render2048() {
            this.visuals = this.board.cells.flatMap((value, index) => value ? [{ id: ++this.tileId, index, value }] : []);
            this.update({ visualTiles: this.visuals });
        },
        paint(board, score, moves, result, reset = false) {
            const previous = this.board;
            this.board = board;
            const finished = !!result, victory = game === 'twenty-forty-eight' && !finished && !board.continued && board.cells.some(x => x >= 2048);
            const patch = { score, moves, finished, victory, resultLabel: finished ? resultLabel(game, board, result) : '', hasSession: true };
            if (game === 'twenty-forty-eight') patch.maxTile = Math.max(...board.cells);
            if (game === 'gomoku') {
                if (reset || !previous) patch.tiles = board.cells.map((value, index) => ({ value, index }));
                else board.cells.forEach((value, index) => { if (previous.cells[index] !== value) patch['tiles[' + index + '].value'] = value; });
                patch.lastIndex = board.steps?.length ? board.steps[board.steps.length - 1].index : -1;
                patch.opponent = board.opponent === 'ai' ? 'ai' : 'local';
                patch.difficulty = ['low', 'medium', 'high'].includes(board.difficulty) ? board.difficulty : 'medium';
                patch.thinkSeconds = board.thinkSeconds || 60;
                patch.turnSeconds = board.turnDeadline ? Math.max(0, Math.ceil((board.turnDeadline - Date.now()) / 1000)) : 60;
            }
            this.update(patch);
            if (game === 'twenty-forty-eight' && reset) this.render2048();
            if (finished && !this.notifiedEnd) {
                this.notifiedEnd = true; this.cancelAi();
                const summary = moves + ' 步 · ' + this.data.seconds + ' 秒。';
                const recordNote = game === 'gomoku' && moves === 0 ? '本局未落子，不计入我的记录。' : '成绩正在同步，可在页面查看保存状态。';
                wx.showModal({ title: patch.resultLabel, content: summary + recordNote, showCancel: false, confirmText: '知道了' });
            } else if (victory && !this.notifiedVictory) {
                this.notifiedVictory = true;
                wx.showModal({ title: '达到 2048！', content: '继续合并，挑战更高的数字。', confirmText: '继续挑战', cancelText: '记录胜利', success: r => {
                    if (!this.valid() || !this.data.victory) return;
                    if (r.confirm) this.continueGame(); else if (r.cancel) this.finish();
                } });
            }
        },
        assign(row) {
            if (!this.valid()) return;
            this.cancelAi(); this.settleAnimation(); this.row = row;
            this.notifiedEnd = !!row.endedAt; this.notifiedVictory = false;
            this.lastTimeSave = row.durationSeconds;
            this.setData({ seconds: row.durationSeconds, error: '', unsaved: false });
            this.paint(JSON.parse(row.board), row.score, row.moves, row.endedAt ? 'ended' : null, true);
            this.scheduleAi();
        },
        async load() {
            if (!this.valid() || this.data.busy || this.sending || !session.can(code + ':play')) return;
            if ((this.pending || this.latest) && !await ui.confirm('仍有未同步的进度，确定放弃并读取云端存档？')) return;
            if (!this.valid() || this.sending || this.data.busy) return;
            this.cancelAi(); this.settleAnimation(); clearTimeout(this.saveTimer);
            this.saveTimer = null;
            this.pending = null; this.latest = null; this.setData({ busy: true, error: '' });
            try {
                const previous = recovering.get(this.recoveryKey);
                if (previous && previous !== this) {
                    const saved = await previous.flush();
                    if (!this.valid()) return;
                    if (!saved && (previous.pending || previous.latest)) {
                        this.row = previous.row; this.board = previous.board;
                        this.pending = previous.pending; this.latest = previous.latest;
                        previous.pending = null; previous.latest = null;
                        this.tileId = previous.tileId; this.visuals = previous.visuals;
                        this.notifiedEnd = previous.notifiedEnd; this.notifiedVictory = previous.notifiedVictory;
                        this.lastTimeSave = previous.lastTimeSave;
                        this.setData(Object.assign({}, previous.data, { busy: true, syncing: false, thinking: false, unsaved: true, canPlay: session.can(code + ':play'), error: previous.data.error || '上次的进度尚未同步，请重试' }));
                        recovering.delete(this.recoveryKey);
                        return;
                    }
                    recovering.delete(this.recoveryKey);
                }
                const row = await http.request('/games/sessions/' + game);
                if (!this.valid()) return;
                this.startBoard = null; this.startKey = ui.uuid();
                if (row) this.assign(row);
                else {
                    this.row = null; this.board = null;
                    this.setData({ tiles: Array.from({ length: size }, (_, index) => ({ index, value: 0 })), visualTiles: [], score: 0, maxTile: 0, moves: 0, seconds: 0, finished: false, hasSession: false, victory: false, unsaved: false, lastIndex: -1 });
                }
            } catch (e) { this.update({ error: e.message }); }
            finally { this.update({ busy: false }); this.scheduleAi(); }
        },
        async start() { return this.begin(); },
        async endGomoku() {
            if (game !== 'gomoku' || !this.playable() || this.changing) return;
            const id = this.row.id;
            this.changing = true;
            try {
                if (!await ui.confirm('确定结束本局？')
                    || !this.playable() || this.row.id !== id) return;
                this.paint(this.board, this.data.score, this.data.moves, 'abandoned');
                this.queueSave('abandoned');
                await this.flush();
            } finally {
                this.changing = false;
                this.scheduleAi();
            }
        },
        async begin(settings) {
            if (!this.valid() || !session.can(code + ':play') || this.data.busy || this.changing) return;
            this.changing = true; this.cancelAi();
            try {
                if ((this.data.error || this.pending || this.latest || this.sending) && !await this.retry()) return;
                if (this.row && !this.data.finished && !await ui.confirm('结束当前对局并重新开始？')) return;
                if (!this.valid()) return;
                this.setData({ busy: true }); this.settleAnimation();
                // 确认弹窗期间仍可能产生后台存档，先排空再结束旧局。
                if (!await this.flush()) return;
                if (this.row && !this.data.finished) {
                    this.queueSave('abandoned');
                    if (!await this.flush()) return;
                }
                this.startBoard = this.startBoard || Object.assign({ game, rulesVersion: 1, cells: game === 'gomoku' ? Array(225).fill(0) : spawn(spawn(Array(16).fill(0))) }, game === 'gomoku' ? { steps: [], opponent: this.data.opponent, difficulty: this.data.difficulty, thinkSeconds: this.data.thinkSeconds, turnDeadline: Date.now() + this.data.thinkSeconds * 1000 } : {}, settings);
                const row = await http.request('/games/sessions', { method: 'POST', data: { game, rulesVersion: 1, board: JSON.stringify(this.startBoard), clientRequestId: this.startKey } });
                if (!this.valid()) return;
                this.startBoard = null; this.startKey = ui.uuid(); this.assign(row);
            } catch (e) { this.update({ error: e.message }); }
            finally { this.changing = false; this.update({ busy: false }); this.scheduleAi(); }
        },
        queueSave(result) {
            if (!this.row || !this.board || !this.sameActor()) return;
            // 快照不可变；发送中的请求和 clientRequestId 始终保持原样。
            this.latest = { board: JSON.stringify(this.board), score: this.data.score, moves: this.data.moves, durationSeconds: this.data.seconds, result: result || (this.latest && this.latest.result) || null };
            this.update({ unsaved: true });
            if (!this.saveTimer) this.saveTimer = setTimeout(() => { this.saveTimer = null; this.flush(); }, result ? 0 : 320);
        },
        async flush() {
            clearTimeout(this.saveTimer); this.saveTimer = null;
            if (this.sending) return this.sending;
            if (!this.sameActor() || !session.can(code + ':play')) return false;
            if (!this.row) return !this.pending && !this.latest;
            if (!this.pending && !this.latest) return true;
            this.update({ syncing: true });
            this.sending = (async () => {
                try {
                    while ((this.pending || this.latest) && this.sameActor() && session.can(code + ':play')) {
                        if (!this.pending) {
                            const snapshot = this.latest; this.latest = null;
                            this.pending = { path: '/games/sessions/' + this.row.id + (snapshot.result ? '/finish' : ''), method: snapshot.result ? 'POST' : 'PUT', data: Object.assign({ clientRequestId: ui.uuid(), version: this.row.version }, snapshot) };
                        }
                        const command = this.pending;
                        const row = await http.request(command.path, command);
                        if (!this.sameActor()) return false;
                        // 只接收版本与服务端状态，旧响应不能覆盖玩家已走出的新棋盘。
                        this.row = row; this.pending = null;
                        if (command.data.result === 'abandoned') this.update({ finished: true, resultLabel: '已结束游玩' });
                    }
                    if (!this.sameActor() || this.pending || this.latest) return false;
                    this.update({ error: '', unsaved: false });
                    return true;
                } catch (e) {
                    this.cancelAi(); this.update({ error: e.message || '存档同步失败，请重试' });
                    return false;
                } finally {
                    this.sending = null; this.update({ syncing: false });
                    if (!this.pending && !this.latest && recovering.get(this.recoveryKey) === this) recovering.delete(this.recoveryKey);
                }
            })();
            return this.sending;
        },
        async retry() {
            const saved = await this.flush();
            if (saved) { this.update({ error: '' }); this.scheduleAi(); }
            return saved;
        },
        playable() { return this.valid() && session.can(code + ':play') && this.row && !this.row.endedAt && !this.data.finished && !this.data.victory && !this.data.busy && !this.data.error; },
        touchStart(e) { this.touch = e.touches.length === 1 ? e.touches[0] : null; },
        touchCancel() { this.touch = null; },
        stopScroll() {},
        touchEnd(e) {
            if (!this.touch || !e.changedTouches.length) return;
            const p = e.changedTouches[0], dx = p.clientX - this.touch.clientX, dy = p.clientY - this.touch.clientY;
            this.touch = null;
            if (Math.max(Math.abs(dx), Math.abs(dy)) > 18) this.moveDirection(Math.abs(dx) > Math.abs(dy) ? dx > 0 ? 'right' : 'left' : dy > 0 ? 'down' : 'up');
        },
        move(e) { this.moveDirection(e.currentTarget.dataset.direction); },
        moveDirection(direction) {
            if (game !== 'twenty-forty-eight' || !DIRECTIONS.includes(direction) || !this.playable()) return;
            if (this.animating) { this.queuedDirection = direction; return; }
            const next = slide(this.board.cells, direction);
            if (!next.changed) return;
            const cells = spawn(next.cells), over = !DIRECTIONS.some(d => slide(cells, d).changed);
            const visuals = this.visuals || [];
            const moving = next.motions.map(({ from, to }) => Object.assign({}, visuals.find(x => x.index === from), { index: to }));
            this.animating = true;
            this.setData({ visualTiles: moving });
            this.paint(Object.assign({}, this.board, { cells }), this.data.score + next.score, this.data.moves + 1, over ? (cells.some(x => x >= 2048) ? 'won' : 'lost') : null);
            this.queueSave(over ? (cells.some(x => x >= 2048) ? 'won' : 'lost') : null);
            this.animationTimer = setTimeout(() => {
                this.animating = false;
                this.visuals = cells.flatMap((value, index) => {
                    if (!value) return [];
                    const existing = moving.find(x => x.index === index);
                    return [{ id: existing ? existing.id : ++this.tileId, index, value, fresh: !existing, merged: moving.filter(x => x.index === index).length > 1 }];
                });
                this.update({ visualTiles: this.visuals });
                const queued = this.queuedDirection; this.queuedDirection = null;
                if (queued && this.visible) this.moveDirection(queued);
            }, 110);
        },
        place(e) {
            if (game !== 'gomoku' || !this.playable() || this.data.thinking || (this.data.opponent === 'ai' && this.data.moves % 2)) return;
            this.placeAt(Number(e.currentTarget.dataset.index));
        },
        placeAt(index) {
            if (!this.playable() || !Number.isInteger(index) || index < 0 || index >= 225 || this.board.cells[index]) return;
            if (this.board.turnDeadline && this.board.turnDeadline <= Date.now()) { this.timeoutTurn(); return; }
            const cells = this.board.cells.slice(), color = this.data.moves % 2 === 0 ? 1 : 2;
            cells[index] = color;
            const won = ai.wins(cells, index, color), result = won ? (color === 1 ? 'black' : 'white') : cells.includes(0) ? null : 'draw';
            const next = Object.assign({}, this.board, { cells });
            if (this.board.turnDeadline) next.turnDeadline = Date.now() + (this.board.thinkSeconds || 60) * 1000;
            // 旧的无棋谱存档不伪造走棋顺序，新局保存完整棋谱。
            if (Array.isArray(this.board.steps)) next.steps = this.board.steps.concat({ index, seconds: this.data.seconds });
            this.paint(next, 0, this.data.moves + 1, result);
            this.queueSave(result); this.scheduleAi();
        },
        timeoutTurn() {
            if (!this.playable()) return;
            const color = this.data.moves % 2 === 0 ? 2 : 1, result = color === 1 ? 'black' : 'white';
            this.paint(Object.assign({}, this.board, { timeoutWinner: color }), 0, this.data.moves, result);
            this.queueSave(result);
        },
        scheduleAi() {
            if (game !== 'gomoku' || this.changing || !this.visible || !this.playable() || this.data.opponent !== 'ai' || this.data.moves % 2 !== 1 || this.data.thinking) return;
            const revision = ++this.aiRevision, cells = this.board.cells;
            this.setData({ thinking: true });
            const cancelled = () => revision !== this.aiRevision || !this.visible || !this.playable() || this.board.cells !== cells;
            ai.chooseMove(cells, this.data.difficulty, cancelled).then(index => {
                if (cancelled()) {
                    if (revision === this.aiRevision) this.update({ thinking: false });
                    return;
                }
                this.setData({ thinking: false });
                if (index >= 0) this.placeAt(index);
            });
        },
        async chooseOpponent(e) {
            const opponent = e.currentTarget.dataset.mode;
            if (!['ai', 'local'].includes(opponent) || opponent === this.data.opponent || this.data.busy) return;
            if (!this.data.hasSession || this.data.finished) this.setData({ opponent });
            else await this.begin({ opponent, difficulty: this.data.difficulty });
        },
        async chooseDifficulty(e) {
            const difficulty = e.currentTarget.dataset.level;
            if (!['low', 'medium', 'high'].includes(difficulty) || difficulty === this.data.difficulty || this.data.busy) return;
            if (!this.data.hasSession || this.data.finished) this.setData({ difficulty });
            else await this.begin({ opponent: 'ai', difficulty });
        },
        continueGame() {
            if (!this.valid() || !session.can(code + ':play') || !this.data.victory || this.data.busy || this.data.error) return;
            this.paint(Object.assign({}, this.board, { continued: true }), this.data.score, this.data.moves);
            this.queueSave();
        },
        finish() {
            if (!this.valid() || !session.can(code + ':play') || !this.data.victory || this.data.busy || this.data.error) return;
            this.paint(this.board, this.data.score, this.data.moves, 'won'); this.queueSave('won');
        },
        online() { wx.navigateTo({ url: '/pages/games/gomoku/index?mode=online' }); }
    };
}
const resultNames = { won: '胜利', lost: '游戏结束', black: '黑棋获胜', white: '白棋获胜', draw: '和棋', abandoned: '已结束游玩' };
function record(row) { return Object.assign({}, row, { gameName: row.game === 'gomoku' ? '五子棋' : '2048', resultName: resultNames[row.result] || row.result }); }
module.exports = { page, record };
