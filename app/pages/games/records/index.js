const http = require("../../../services/request"), session = require("../../../services/session"), ui = require("../../../services/ui");
Page({
    data: {
        rows: [],
        page: 1,
        total: 0,
        error: "",
        loading: false,
        canDelete: false,
        game: "",
        gameIndex: 0,
        result: "",
        resultIndex: 0,
        gameOptions: ["全部游戏", "2048", "五子棋"],
        resultOptions: ["全部结果", "胜利", "游戏结束", "黑棋获胜", "白棋获胜", "和棋", "已结束游玩"]
    },
    onLoad(options){
        const index=['','twenty-forty-eight','gomoku'].indexOf(options.game||'');
        if(index>=0)this.setData({game:options.game||'',gameIndex:index});
    },
    onShow() {
        if (session.guard("games-records:read")) {
            this.setData({ canDelete: session.can("games-records:delete") });
            this.load();
        }
    },
    game(e) {
        const i = Number(e.detail.value);
        this.setData({ gameIndex: i, game: ["", "twenty-forty-eight", "gomoku"][i], page: 1 });
        this.load();
    },
    result(e) {
        const i = Number(e.detail.value);
        this.setData({ resultIndex: i, result: ["", "won", "lost", "black", "white", "draw", "abandoned"][i], page: 1 });
        this.load();
    },
    async load() {
        if (this.data.loading)
            return;
        this.setData({ loading: true, error: "" });
        try {
            const r = await http.request("/games/records?" + http.query({ page: this.data.page, pageSize: 20, game: this.data.game, result: this.data.result }));
            this.setData({ rows: r.items.map(require("../../../services/games").record), total: r.total });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ loading: false });
        }
    },
    async remove(e) {
        if (!session.can("games-records:delete") || this.data.loading || !await ui.confirm("删除这条游戏记录？"))
            return;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
        this.setData({ loading: true });
        try {
            await http.request("/games/records/" + row.id + "/delete", { method: "POST", data: { version: row.version, clientRequestId: ui.uuid() } });
            this.setData({ page: 1 });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ loading: false });
        }
        this.load();
    },
    prev() {
        if (this.data.page > 1) {
            this.setData({ page: this.data.page - 1 });
            this.load();
        }
    },
    next() {
        if (this.data.page * 20 < this.data.total) {
            this.setData({ page: this.data.page + 1 });
            this.load();
        }
    }
});
