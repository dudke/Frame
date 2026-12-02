const http = require("../../../../services/request"), session = require("../../../../services/session"), ui = require("../../../../services/ui");
const base = "/personal/chat/messages";
const calls = require("../../../../services/chat-calls");
Page({
    data: { rows: [], page: 1, total: 0, keyword: "", searchKeyword: "", canRead: false, canContacts: false, canPreferences: false },
    onShow() {
        if (!session.guard()) return;
        const tabBar = this.getTabBar && this.getTabBar();
        if (tabBar) tabBar.sync("/pages/personal/chat/messages/index");
        const canRead = session.can("chat-messages:read");
        this.setData({ canRead, canContacts: session.can("chat-contacts:read"), canPreferences: session.can("chat-messages:preferences") });
        this.visible = canRead;
        if (canRead) this.poll(false);
        else this.setData({ rows: [], total: 0, error: "" });
    },
    onHide() { this.visible = false; clearTimeout(this.timer); },
    onUnload() { this.onHide(); this.disposed = true; },
    async poll(quiet = true) {
        clearTimeout(this.timer);
        const revision = this.pollRevision = (this.pollRevision || 0) + 1;
        await Promise.all([this.load(quiet), this.loadCall()]);
        if (this.visible && revision === this.pollRevision) this.timer = setTimeout(() => this.poll(), 5000);
    },
    async loadCall() {
        if (Date.now() < (this.callsRetryAt || 0)) return;
        try {
            const result = await calls.incoming();
            if (this.visible && !this.disposed) this.setData({ incoming: result.incoming });
            if (!result.enabled) this.callsRetryAt = Date.now() + 30000;
        } catch (_) { this.callsRetryAt = Date.now() + 30000; }
    },
    async joinCall() {
        if (!this.data.incoming || this.data.callBusy) return;
        this.setData({ callBusy: true });
        try { await calls.join(this.data.incoming.id); }
        catch (error) { wx.showToast({ title: error.message || "无法加入通话", icon: "none" }); }
        finally { if (!this.disposed) this.setData({ callBusy: false }); }
    },
    input(e) { this.setData({ keyword: e.detail.value }); },
    search() {
        if (this.data.loading || this.data.saving) return;
        this.setData({ page: 1, searchKeyword: this.data.keyword.trim() });
        this.load();
    },
    async load(quiet = false) {
        if (!this.data.canRead || this.data.saving || this.fetching) return;
        this.fetching = true;
        const page = this.data.page, keyword = this.data.searchKeyword;
        if (!quiet) this.setData({ loading: true });
        try {
            const result = await http.request(base + "?" + http.query({ page, keyword }));
            if (this.disposed || !this.visible || page !== this.data.page || keyword !== this.data.searchKeyword) return;
            this.setData({ total: result.total, error: "", rows: result.items.map(row => {
                const user = row.user || {};
                const displayName = user.remark || user.name || user.userName || "账号不可用";
                let preview = row.last ? row.last.body || "[附件]" : "开始聊天";
                if (/^聊天语音-\d+\.(mp3|wav)$/i.test(preview)) preview = "[语音]";
                if (/^照片-\d+-\d+\.(png|jpe?g|gif|webp)$/i.test(preview)) preview = "[图片]";
                return Object.assign({}, row, { displayName, initial: displayName.slice(0, 1), preview, unreadText: row.unread > 99 ? "99+" : String(row.unread) });
            }) });
        } catch (error) {
            if (!this.disposed && this.visible) this.setData({ error: error.message || "读取会话失败" });
        } finally {
            this.fetching = false;
            if (!this.disposed && !quiet) this.setData({ loading: false });
            if (!this.disposed && this.visible && (page !== this.data.page || keyword !== this.data.searchKeyword)) this.load();
        }
    },
    contacts() { if (this.data.canContacts) wx.navigateTo({ url: "/pages/personal/chat/contacts/index" }); },
    open(e) {
        const row = this.data.rows.find(item => item.id === e.currentTarget.dataset.id);
        if (!row) return;
        wx.navigateTo({
            url: "/pages/personal/chat/conversation/index?id=" + row.id,
            success: result => result.eventChannel.emit("peer", { name: row.displayName, avatar: row.user && row.user.avatarData, contactId: row.contactId }),
        });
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
    async preferences(e) {
        if (!session.can("chat-messages:preferences") || this.data.saving || this.data.loading)
            return;
        const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id), hide = e.currentTarget.dataset.action === "hide";
        if (!row) return;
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
