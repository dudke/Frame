// 重试复用原请求和幂等键 避免重复走棋
// 棋盘规则与 Web 端版本一致
const http = require("./request"), session = require("./session"), ui = require("./ui");
function spawn(cells) {
    const next = cells.slice(), empty = next.map((v, i) => v === 0 ? i : -1).filter(i => i >= 0);
    if (empty.length)
        next[empty[Math.floor(Math.random() * empty.length)]] = Math.random() < 0.9 ? 2 : 4;
    return next;
}
function slide(cells, direction) {
    const next = cells.slice();
    let score = 0;
    for (let line = 0; line < 4; line++) {
        const indexes = Array.from({ length: 4 }, (_, i) => direction === "left" ? line * 4 + i : direction === "right" ? line * 4 + 3 - i : direction === "up" ? i * 4 + line : (3 - i) * 4 + line), values = indexes.map(i => cells[i]).filter(Boolean), merged = [];
        for (let i = 0; i < values.length; i++) {
            if (values[i] === values[i + 1]) {
                merged.push(values[i] * 2);
                score += values[i] * 2;
                i++;
            }
            else
                merged.push(values[i]);
        }
        indexes.forEach((i, j) => next[i] = merged[j] || 0);
    }
    return { cells: next, score, changed: next.some((v, i) => v !== cells[i]) };
}
function winner(cells) {
    for (let r = 0; r < 15; r++)
        for (let c = 0; c < 15; c++) {
            const stone = cells[r * 15 + c];
            if (!stone)
                continue;
            for (const [dr, dc] of [[0, 1], [1, 0], [1, 1], [1, -1]]) {
                let n = 1;
                for (; n < 5; n++) {
                    const y = r + dr * n, x = c + dc * n;
                    if (y < 0 || y >= 15 || x < 0 || x >= 15 || cells[y * 15 + x] !== stone)
                        break;
                }
                if (n === 5)
                    return stone;
            }
        }
    return 0;
}
function page(game) {
    const code = "games-" + game;
    return {
        data: {
            cells: [], tiles: [],
            score: 0,
            moves: 0,
            seconds: 0,
            busy: false,
            error: "",
            finished: false,
            hasSession: false,
            canPlay: false,
            victory: false
        },
        onLoad() {
            this.actor = String(getApp().globalData.profile?.user.id || "");
            this.startKey = ui.uuid();
            if (session.guard(code + ":read")) {
                this.setData({ canPlay: session.can(code + ":play") });
                if (this.data.canPlay)
                    this.load();
            }
        },
        valid() {
            return !this.disposed && String(getApp().globalData.profile?.user.id || "") === this.actor;
        },
        onShow() {
            this.visible = true;
            clearInterval(this.timer);
            this.timer = setInterval(() => {
                if (this.valid() && this.visible && this.row && !this.data.finished && !this.data.busy && !this.pending) {
                    this.setData({ seconds: this.data.seconds + 1 });
                    if (this.data.seconds % 15 === 0)
                        this.save(this.board, this.data.score, this.data.moves);
                }
            }, 1000);
        },
        onHide() {
            this.visible = false;
            clearInterval(this.timer);
        },
        onUnload() {
            this.disposed = true;
            clearInterval(this.timer);
        },
        assign(row) {
            if (!this.valid())
                return;
            const justFinished = !!row.endedAt && this.row && String(this.row.id) === String(row.id) && !this.row.endedAt;
            const reachedTarget = game === 'twenty-forty-eight' && !this.data.victory;
            this.row = row;
            this.board = JSON.parse(row.board);
            this.setData({
                cells: this.board.cells, tiles: this.board.cells.map((value,index)=>({value,index})),
                score: row.score,
                moves: row.moves,
                seconds: row.durationSeconds,
                finished: !!row.endedAt,
                resultLabel: row.endedAt ? (game === "gomoku" ? (winner(this.board.cells) === 1 ? "黑棋获胜" : winner(this.board.cells) === 2 ? "白棋获胜" : this.board.cells.includes(0) ? "已结束游玩" : "和棋") : (this.board.cells.some(x => x >= 2048) ? "胜利" : "游戏结束")) : "",
                hasSession: true,
                victory: game === "twenty-forty-eight" && this.board.cells.some(x => x >= 2048) && !this.board.continued && !row.endedAt
            });
            if(justFinished)wx.showModal({title:this.data.resultLabel,content:'本局已保存 · '+row.moves+' 步 · '+row.durationSeconds+' 秒'+(game==='twenty-forty-eight'?' · '+row.score+' 分':''),confirmText:'知道了',showCancel:false});
            else if(reachedTarget && this.data.victory)wx.showModal({title:'达到 2048！',content:'可以继续挑战更高分，也可以记录本局胜利。',confirmText:'继续挑战',cancelText:'记录胜利',success:result=>{if(!this.valid())return;if(result.confirm)this.continueGame();else if(result.cancel)this.finish()}});
        },
        async load() {
            if (this.data.busy || !session.can(code + ":play"))
                return;
            if (this.pending && !await ui.confirm("放弃重试并重新读取服务端存档？"))
                return;
            this.pending = null;
            this.setData({ busy: true, error: "" });
            try {
                const row = await http.request("/games/sessions/" + game);
                if (row)
                    this.assign(row);
                else if (this.valid()) {
                    this.row = null;
                    this.board = null;
                    this.setData({
                        cells: [], tiles: [],
                        score: 0,
                        moves: 0,
                        seconds: 0,
                        finished: false,
                        hasSession: false,
                        victory: false
                    });
                }
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                if (this.valid())
                    this.setData({ busy: false });
            }
        },
        async start() {
            if (!session.can(code + ":play") || this.data.busy || this.pending)
                return;
            if (this.row && !this.data.finished) {
                if (!await ui.confirm("结束当前对局并重新开始？"))
                    return;
                if (!await this.save(this.board, this.data.score, this.data.moves, "abandoned"))
                    return;
            }
            this.setData({ busy: true, error: "" });
            this.startBoard = this.startBoard || { game, rulesVersion: 1, cells: game === "gomoku" ? Array(225).fill(0) : spawn(spawn(Array(16).fill(0))) };
            try {
                this.assign(await http.request("/games/sessions", { method: "POST", data: { game, rulesVersion: 1, board: JSON.stringify(this.startBoard), clientRequestId: this.startKey } }));
                this.startBoard = null;
                this.startKey = ui.uuid();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                if (this.valid())
                    this.setData({ busy: false });
            }
        },
        async save(board, score, moves, result) {
            if (!session.can(code + ":play") || !this.row || this.data.busy || this.pending || !this.valid())
                return false;
            this.pending = { path: "/games/sessions/" + this.row.id + (result ? "/finish" : ""), method: result ? "POST" : "PUT", data: {
                    clientRequestId: ui.uuid(),
                    version: this.row.version,
                    board: JSON.stringify(board),
                    score,
                    moves,
                    durationSeconds: this.data.seconds,
                    result: result || null
                } };
            return this.retry();
        },
        async retry() {
            if (!this.pending || this.data.busy || !this.valid())
                return false;
            this.setData({ busy: true, error: "" });
            try {
                const command = this.pending;
                const row = await http.request(command.path, command);
                this.assign(row);
                this.pending = null;
                return true;
            }
            catch (e) {
                ui.error(this, e);
                return false;
            }
            finally {
                if (this.valid())
                    this.setData({ busy: false });
            }
        },
        touchStart(e) {
            this.touch = e.touches[0];
        },
        touchEnd(e) {
            if (!this.touch)
                return;
            const p = e.changedTouches[0], dx = p.clientX - this.touch.clientX, dy = p.clientY - this.touch.clientY;
            this.touch = null;
            if (Math.max(Math.abs(dx), Math.abs(dy)) > 25)
                this.moveDirection(Math.abs(dx) > Math.abs(dy) ? dx > 0 ? "right" : "left" : dy > 0 ? "down" : "up");
        },
        move(e) {
            this.moveDirection(e.currentTarget.dataset.direction);
        },
        moveDirection(direction) {
            if (game !== "twenty-forty-eight" || !this.row || this.data.finished || this.data.victory || this.data.busy || this.pending)
                return;
            const next = slide(this.data.cells, direction);
            if (!next.changed)
                return;
            const cells = spawn(next.cells), over = !["left", "right", "up", "down"].some(d => slide(cells, d).changed);
            this.save(Object.assign({}, this.board, { cells }), this.data.score + next.score, this.data.moves + 1, over ? (cells.some(x => x >= 2048) ? "won" : "lost") : null);
        },
        place(e) {
            if (game !== "gomoku" || !this.row || this.data.finished || this.data.busy || this.pending)
                return;
            const i = Number(e.currentTarget.dataset.index), cells = this.data.cells.slice();
            if (cells[i])
                return;
            cells[i] = this.data.moves % 2 === 0 ? 1 : 2;
            const w = winner(cells);
            this.save(Object.assign({}, this.board, { cells }), 0, this.data.moves + 1, w ? (w === 1 ? "black" : "white") : cells.includes(0) ? null : "draw");
        },
        continueGame() {
            this.save(Object.assign({}, this.board, { continued: true }), this.data.score, this.data.moves);
        },
        finish() {
            this.save(this.board, this.data.score, this.data.moves, "won");
        },
        online() {
            wx.navigateTo({ url: "/pages/games/gomoku/index?mode=online" });
        }
    };
}
const resultNames = {
    won: "胜利",
    lost: "游戏结束",
    black: "黑棋获胜",
    white: "白棋获胜",
    draw: "和棋",
    abandoned: "已结束游玩"
};
function record(row) {
    return Object.assign({}, row, { gameName: row.game === "gomoku" ? "五子棋" : "2048", resultName: resultNames[row.result] || row.result });
}
module.exports = { page, record };
