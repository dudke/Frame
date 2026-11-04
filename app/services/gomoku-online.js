const http = require("./request"), session = require("./session"), ui = require("./ui"), base = "/games/gomoku/online";
module.exports = {
    data: {
        rows: [], statusNames:{pending:"等待接受",active:"进行中",declined:"已拒绝",cancelled:"已取消",expired:"已过期",finished:"已结束"},
        active: null,
        friends: [],
        friend: 0,
        page: 1,
        total: 0,
        friendPage: 1,
        friendTotal: 0,
        error: "",
        busy: false,
        canPlay: false
    },
    onLoad() {
        this.disposed = false;
        if (session.guard("games-gomoku:read")) {
            this.setData({ canPlay: session.can("games-gomoku:play") });
            if (session.can("chat-contacts:read"))
                this.contacts();
        }
    },
    onShow() {
        if (!session.guard("games-gomoku:read"))
            return;
        this.visible = true;
        this.poll();
    },
    onHide() {
        this.visible = false;
        clearTimeout(this.timer);
    },
    onUnload() {
        this.disposed = true;
        this.visible = false;
        clearTimeout(this.timer);
    },
    async poll() {
        clearTimeout(this.timer);
        if (!this.visible || this.disposed)
            return;
        if (!this.data.busy)
            await this.load();
        if (this.visible && !this.disposed)
            this.timer = setTimeout(() => this.poll(), 3000);
    },
    async load() {
        if (this.fetching || !session.can("games-gomoku:read"))
            return;
        this.fetching = true;
        try {
            const r = await http.request(base + "?page=" + this.data.page);
            const selected = this.data.active;
            const summary = selected && r.items.find(x => x.id === selected.id);
            const active = selected && (!summary || summary.version !== selected.version || summary.status !== selected.status)
                ? await http.request(base + "/" + selected.id) : selected;
            if (!this.disposed && this.data.active?.id === selected?.id) {
                if (active) active.tiles = active.cells.map((value, index) => ({ value, index }));
                this.setData({ rows: r.items, total: r.total, active, myTurn: active && active.status === "active" && (active.moves % 2 === 0 ? 1 : 2) === active.myColor });
                if(active && active.status==='finished' && selected.status!=='finished')this.matchFinished(active);
            }
        }
        catch (e) {
            if (!this.disposed)
                ui.error(this, e);
        }
        finally {
            this.fetching = false;
        }
    },
    async contacts() {
        try {
            const r = await http.request("/personal/chat/contacts/page?tab=contacts&page=" + this.data.friendPage + "&pageSize=20");
            if (!this.disposed)
                this.setData({ friends: r.items.filter(x => !x.blocked), friendTotal: r.total, friend: 0 });
        }
        catch (e) {
            ui.error(this, e);
        }
    },
    matchFinished(active){
        if(this.notifiedMatch===String(active.id))return;
        this.notifiedMatch=String(active.id);
        wx.showModal({title:active.winner===0?'本局和棋':active.winner===active.myColor?'你获胜了':'好友获胜',content:'与 '+active.opponentName+' 的对局已结束，共 '+active.moves+' 步。记录已保存。',showCancel:false});
    },
    selectFriend(e) {
        this.setData({ friend: Number(e.detail.value) });
    },
    moreFriends() {
        if (this.data.friendPage * 20 < this.data.friendTotal) {
            this.setData({ friendPage: this.data.friendPage + 1 });
            this.contacts();
        }
    },
    firstFriends() {
        this.setData({ friendPage: 1 });
        this.contacts();
    },
    async select(e) {
        if (this.fetching || this.data.busy)
            return;
        this.fetching = true;
        try {
            const active = await http.request(base + "/" + e.currentTarget.dataset.id);
            if (this.disposed) return;
            active.tiles = active.cells.map((value, index) => ({ value, index }));
            this.setData({ active, myTurn: active.status === "active" && (active.moves % 2 === 0 ? 1 : 2) === active.myColor });
        } catch (e) {
            if (!this.disposed) ui.error(this, e);
        } finally {
            this.fetching = false;
        }
    },
    async act(e) {
        const action = e.currentTarget.dataset.action;
        if (!session.can("games-gomoku:play") || this.data.busy || this.fetching)
            return;
        if (action === "resign" && !await ui.confirm("确定认输并结束本局？"))
            return;
        const active = this.data.active, extra = action === "invite" ? { targetUserId: this.data.friends[this.data.friend]?.targetUserId } : action === "respond" ? { accept: e.currentTarget.dataset.accept === "yes" } : action === "move" ? { index: Number(e.currentTarget.dataset.index) } : {};
        if (action === "invite" && !extra.targetUserId)
            return;
        if (action === "move" && (!this.data.myTurn || active.cells[extra.index]))
            return;
        const fingerprint = JSON.stringify([action, active?.id, active?.version, extra]);
        if (!this.command || this.command.fingerprint !== fingerprint)
            this.command = { fingerprint, data: Object.assign({ version: active?.version, clientRequestId: ui.uuid() }, extra) };
        this.setData({ busy: true, error: "" });
        try {
            const r = await http.request(base + (action === "invite" ? "" : "/" + active.id + "/" + action), { method: "POST", data: this.command.data });
            if (!this.disposed)
                this.setData({ active: Object.assign({},r,{tiles:r.cells.map((value,index)=>({value,index}))}) });
            if(!this.disposed && r.status==='finished' && active?.status!=='finished')this.matchFinished(r);
            this.command = null;
            await this.load();
        }
        catch (e) {
            ui.error(this, e);
            await this.load();
        }
        finally {
            if (!this.disposed)
                this.setData({ busy: false });
        }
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
};
