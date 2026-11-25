const http = require("../../../../services/request"), session = require("../../../../services/session"), ui = require("../../../../services/ui"), files = require("../../../../services/files"), base = "/personal/chat/messages";
Page({
    data: {
        rows: [],
        messages: [],
        conversation: "",
        body: "",
        page: 1,
        total: 0,
        hasMore: false,
        error: "",
        loading: false,
        saving: false,
        keyword: "",
        searchKeyword: "",
        canSend: false,
        canPreferences: false,
        sendError: ""
    },
    onLoad(o) {
        if (!session.guard("chat-messages:read"))
            return;
        this.setData({ conversation: o.id || "", canSend: session.can("chat-messages:send"), canPreferences: session.can("chat-messages:preferences") });
        if (o.id) wx.setNavigationBarTitle({ title: o.name || "会话" });
    },
    onShow() {
        if (!session.guard("chat-messages:read"))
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
        await this.load();
        if (this.visible && !this.disposed)
            this.timer = setTimeout(() => this.poll(), 5000);
    },
    input(e) {
        this.setData({ [e.currentTarget.dataset.field]: e.detail.value });
    },
    search() {
        if (this.data.loading || this.data.saving) return;
        this.setData({ page: 1, searchKeyword: this.data.keyword.trim() });
        this.load();
    },
    async load() {
        if (this.data.loading || this.data.saving)
            return;
        this.setData({ loading: true, error: "" });
        try {
            if (this.data.conversation) {
                const conversation = this.data.conversation;
                const lastLoaded = this.data.messages[this.data.messages.length - 1];
                const r = await http.request(base + "/" + conversation + "?pageSize=50" + (lastLoaded ? "&after=" + lastLoaded.sequence : ""));
                if (this.disposed || conversation !== this.data.conversation)
                    return;
                const messages = this.data.messages.concat(r.items).filter((x, i, a) => a.findIndex(v => v.id === x.id) === i).map(x => Object.assign({}, x, { mine: x.ownerUserId === getApp().globalData.profile.user.id })).sort((a, b) => a.sequence.length - b.sequence.length || a.sequence.localeCompare(b.sequence));
                this.setData({ messages, hasMore: lastLoaded ? this.data.hasMore : r.hasMore });
                const last = messages[messages.length - 1];
                if (this.visible && last && this.lastRead !== last.id && session.can("chat-messages:read-state")) {
                    await http.request(base + "/" + this.data.conversation + "/read", { method: "POST", data: { messageId: last.id } });
                    this.lastRead = last.id;
                }
            }
            else {
                const r = await http.request(base + "?" + http.query({ page: this.data.page, keyword: this.data.searchKeyword }));
                if (!this.disposed)
                    this.setData({ rows: r.items.map(row => {
                        const user = row.user || {};
                        const displayName = user.remark || user.name || user.userName || "账号不可用";
                        return Object.assign({}, row, { displayName, initial: displayName.slice(0, 1), preview: row.last ? (row.last.body || "[附件]") : "开始聊天", unreadText: row.unread > 99 ? "99+" : String(row.unread) });
                    }), total: r.total });
            }
        }
        catch (e) {
            if (!this.disposed)
                ui.error(this, e);
        }
        finally {
            if (!this.disposed)
                this.setData({ loading: false });
        }
    },
    open(e) {
        if (this.data.loading || this.data.saving)
            return;
        this.pending = null;
        this.pendingFile = null;
        this.lastRead = null;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
        wx.setNavigationBarTitle({ title: row ? row.displayName : "会话" });
        this.setData({
            filePending: false,
            sendError: "",
            conversation: e.currentTarget.dataset.id,
            messages: [],
            body: "",
            error: ""
        });
        this.load();
    },
    back() {
        if (this.data.loading || this.data.saving)
            return;
        this.pending = null;
        this.pendingFile = null;
        this.setData({ filePending: false, sendError: "" });
        this.setData({ conversation: "", messages: [], body: "", error: "" });
        wx.setNavigationBarTitle({ title: "我的消息" });
        this.load();
    },
    menu(e) {
        if (!this.data.canPreferences || this.data.loading || this.data.saving) return;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
        if (!row) return;
        wx.showActionSheet({
            itemList: [row.member.pinned ? "取消置顶" : "置顶会话", "隐藏会话"],
            success: result => this.preferences({ currentTarget: { dataset: { id: row.id, action: result.tapIndex === 0 ? "pin" : "hide" } } })
        });
    },
    async older() {
        if (this.data.loading || !this.data.messages.length)
            return;
        this.setData({ loading: true });
        try {
            const r = await http.request(base + "/" + this.data.conversation + "?pageSize=50&before=" + this.data.messages[0].sequence);
            this.setData({ messages: r.items.map(x => Object.assign({}, x, { mine: x.ownerUserId === getApp().globalData.profile.user.id })).concat(this.data.messages).filter((x, i, a) => a.findIndex(v => v.id === x.id) === i).sort((a, b) => a.sequence.length - b.sequence.length || a.sequence.localeCompare(b.sequence)), hasMore: r.hasMore });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ loading: false });
        }
    },
    async send() {
        if (!session.can("chat-messages:send") || this.data.saving || this.data.loading || !this.data.body.trim())
            return;
        const body = this.data.body;
        if (!this.pending || this.pending.body !== body)
            this.pending = { body, clientRequestId: ui.uuid() };
        this.setData({ saving: true, error: "", sendError: "" });
        try {
            await http.request(base + "/" + this.data.conversation + "/send", { method: "POST", data: this.pending });
            this.pending = null;
            if (this.data.body === body)
                this.setData({ body: "" });
        }
        catch (e) {
            this.setData({ sendError: e.message || "操作失败，请重试" });
        }
        finally {
            this.setData({ saving: false });
        }
        await this.load();
    },
    async sendFile() {
        if (!session.can("chat-messages:send") || this.data.saving || this.data.loading)
            return;
        this.setData({ saving: true, error: "", sendError: "" });
        try {
            if (!this.pendingFile) {
                const selected = await ui.chooseAttachments(1);
                if (!selected.length)
                    return;
                this.pendingFile = { file: selected[0], uploadKey: ui.uuid(), sendKey: ui.uuid(), conversation: this.data.conversation };
            }
            const pending = this.pendingFile;
            if (!pending.attachment)
                pending.attachment = await http.multipart(base + "/" + pending.conversation + "/attachments", { clientRequestId: pending.uploadKey }, [pending.file], "POST", "file");
            await http.request(base + "/" + pending.conversation + "/send", { method: "POST", data: { body: "", attachmentId: pending.attachment.id, clientRequestId: pending.sendKey } });
            this.pendingFile = null;
            this.setData({ filePending: false });
        }
        catch (e) {
            this.setData({ sendError: e.message || "附件发送失败，请重试", filePending: !!this.pendingFile });
        }
        finally {
            this.setData({ saving: false });
        }
        await this.load();
    },
    async preferences(e) {
        if (!session.can("chat-messages:preferences") || this.data.saving || this.data.loading)
            return;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id), hide = e.currentTarget.dataset.action === "hide";
        if (hide && !await ui.confirm("隐藏这条会话？可以从联系人重新打开。"))
            return;
        this.setData({ saving: true, sendError: "" });
        try {
            await http.request(base + "/" + row.id + "/preferences", { method: "PUT", data: { version: row.member.version, pinned: hide ? row.member.pinned : !row.member.pinned, hidden: hide, clientRequestId: ui.uuid() } });
        }
        catch (e) {
            this.setData({ sendError: e.message || "操作失败，请重试" });
        }
        finally {
            this.setData({ saving: false });
        }
        this.load();
    },
    async attachment(e) {
        try {
            await files.open(base + "/" + this.data.conversation + "/attachments/" + e.currentTarget.dataset.id, e.currentTarget.dataset.name);
        }
        catch (e) {
            ui.error(this, e);
        }
    },
    prev() {
        if (this.data.loading || this.data.saving) return;
        if (this.data.page > 1) {
            this.setData({ page: this.data.page - 1 });
            this.load();
        }
    },
    next() {
        if (this.data.loading || this.data.saving) return;
        if (this.data.page * 20 < this.data.total) {
            this.setData({ page: this.data.page + 1 });
            this.load();
        }
    }
});
