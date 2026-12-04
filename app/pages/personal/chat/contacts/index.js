const http = require("../../../../services/request"), session = require("../../../../services/session"), ui = require("../../../../services/ui"), base = "/personal/chat/contacts";
const statusLabels = { active: "已添加", pending: "待处理", accepted: "已同意", rejected: "已拒绝", blocked: "已屏蔽" };
function present(row) {
    const displayName = row.remark || row.name || row.userName || "联系人";
    return Object.assign({}, row, { displayName, initial: displayName.slice(0, 1), statusText: statusLabels[row.status] || "" });
}
Page({
    data: {
        rows: [], page: 1, total: 0, tab: "contacts",
        tabs: [{ id: "contacts", name: "联系人", icon: "☏" }, { id: "requests", name: "新朋友", icon: "＋" }, { id: "blocks", name: "已屏蔽", icon: "⊘" }],
        keyword: "", searchValue: "",
        adding: false, findName: "", found: [], searched: false, finding: false,
        detail: null, detailLoading: false, remark: "", error: "", loading: false, saving: false, permissions: {}
    },
    onLoad(options) {
        if (!session.guard("chat-contacts:read")) return;
        const permissions = {};
        ["apply", "handle", "remark", "remove", "block"].forEach(action => permissions[action] = session.can("chat-contacts:" + action));
        permissions.history = session.can("chat-messages:read");
        permissions.send = session.can("chat-messages:send") && session.can("chat-messages:read");
        this.setData({ permissions });
        if (/^\d+$/.test(options.detailId || "")) {
            this.setData({ detailOnly: true });
            this.showDetail({ currentTarget: { dataset: { id: options.detailId } } });
        }
    },
    onShow() { if (session.guard("chat-contacts:read") && !this.data.detailOnly) this.load(); },
    onUnload() { this.disposed = true; this.loadVersion = (this.loadVersion || 0) + 1; },
    async onPullDownRefresh() { try { await this.load(); } finally { wx.stopPullDownRefresh(); } },
    input(e) {
        const field = e.currentTarget.dataset.field || "keyword";
        this.setData({ [field]: e.detail.value });
        if (field === "findName") this.setData({ found: [], searched: false });
    },
    search() { this.setData({ searchValue: this.data.keyword.trim(), page: 1 }); this.load(); },
    tab(e) {
        if (this.data.saving) return;
        this.setData({ tab: e.currentTarget.dataset.tab, page: 1, keyword: "", searchValue: "" });
        this.load();
    },
    async load() {
        const version = this.loadVersion = (this.loadVersion || 0) + 1;
        this.setData({ loading: true, error: "" });
        try {
            const result = await http.request(base + "/page?" + http.query({ page: this.data.page, pageSize: 20, tab: this.data.tab, keyword: this.data.searchValue }));
            if (this.disposed || version !== this.loadVersion) return;
            if (!result.items.length && result.total > 0 && this.data.page > 1) {
                this.setData({ page: Math.max(1, Math.ceil(result.total / 20)) });
                return this.load();
            }
            this.setData({ rows: result.items.map(present), total: result.total });
        } catch (error) {
            if (!this.disposed && version === this.loadVersion) this.setData({ error: error.message || "读取联系人失败" });
        } finally {
            if (!this.disposed && version === this.loadVersion) this.setData({ loading: false });
        }
    },
    add() { if (!this.data.saving) this.setData({ adding: true, findName: "", found: [], searched: false, error: "" }); },
    closeAdd() { if (!this.data.saving && !this.data.finding) this.setData({ adding: false }); },
    async find() {
        if (!session.can("chat-contacts:apply") || !this.data.findName.trim() || this.data.finding || this.data.saving) return;
        const name = this.data.findName.trim();
        this.setData({ finding: true, error: "", found: [], searched: false });
        try {
            const found = await http.request(base + "/find?name=" + encodeURIComponent(name));
            if (!this.disposed && this.data.findName.trim() === name) this.setData({ found: found.map(present), searched: true });
        } catch (error) { if (!this.disposed) this.setData({ error: error.message || "查找失败" }); }
        finally { if (!this.disposed) this.setData({ finding: false }); }
    },
    openContact(e) { if (this.data.tab === "contacts") this.showDetail(e); },
    async showDetail(e) {
        if (this.data.detailLoading || this.data.saving) return;
        this.setData({ detailLoading: true, error: "" });
        try {
            const detail = present(await http.request(base + "/" + e.currentTarget.dataset.id));
            if (!this.disposed) this.setData({ detail, remark: detail.remark || "" });
        } catch (error) { if (!this.disposed) this.setData({ error: error.message || "读取联系人失败" }); }
        finally { if (!this.disposed) this.setData({ detailLoading: false }); }
    },
    closeDetail() {
        if (this.data.saving) return;
        if (this.data.detailOnly) wx.navigateBack();
        else this.setData({ detail: null });
    },
    commandKey(action, data) {
        const fingerprint = JSON.stringify([action, data]);
        if (!this.pending || this.pending.fingerprint !== fingerprint) this.pending = { fingerprint, id: ui.uuid() };
        return this.pending.id;
    },
    async saveRemark() {
        const detail = this.data.detail;
        if (!detail || this.data.saving || !session.can("chat-contacts:remark")) return;
        const data = { version: detail.version, remark: this.data.remark.trim() };
        if (data.remark === (detail.remark || "")) return;
        data.clientRequestId = this.commandKey("remark:" + detail.id, data);
        this.setData({ saving: true, error: "" });
        try {
            await http.request(base + "/" + detail.id + "/remark", { method: "PUT", data });
            this.pending = null;
            this.setData({ detail: present(Object.assign({}, detail, { remark: data.remark, version: detail.version + 1 })) });
            wx.showToast({ title: "备注已保存", icon: "success" });
            if (!this.data.detailOnly) await this.load();
        } catch (error) { if (!this.disposed) this.setData({ error: error.message || "保存失败，请重试" }); }
        finally { if (!this.disposed) this.setData({ saving: false }); }
    },
    async act(e) {
        const d = e.currentTarget.dataset, action = d.action;
        if (this.data.saving || !session.can("chat-contacts:" + (action === "unblock" ? "block" : action))) return;
        if (["remove", "block", "unblock"].includes(action) && !await ui.confirm(action === "remove" ? "删除此联系人并清除自己这边的聊天记录？对方的记录不会删除，之后需要重新申请添加才能聊天。" : action === "block" ? "屏蔽此联系人？双方将无法发送消息。" : "确认取消屏蔽此联系人？")) return;
        const data = { version: Number(d.version) || 0 };
        if (action === "handle") data.accept = d.accept === "yes";
        else data.targetUserId = d.user;
        data.clientRequestId = this.commandKey(action + ":" + (d.id || d.user), data);
        this.setData({ saving: true, error: "" });
        try {
            await http.request(base + (action === "handle" ? "/" + d.id + "/handle" : "/" + action), { method: "POST", data });
            this.pending = null;
            if (action === "apply") this.setData({ found: this.data.found.map(row => Object.assign({}, row, { requested: row.id === d.user || row.requested })) });
            else if (!this.data.detailOnly) this.setData({ detail: null });
            wx.showToast({ title: action === "apply" ? "申请已发送" : action === "remove" ? "联系人已删除" : "操作成功", icon: "success" });
            require("../../../../services/notifications").refresh();
            if (this.data.detailOnly) wx.navigateBack();
            else await this.load();
        } catch (error) { if (!this.disposed) this.setData({ error: error.message || "操作失败，请重试" }); }
        finally { if (!this.disposed) this.setData({ saving: false }); }
    },
    history(e) {
        if (session.can("chat-messages:read") && !this.data.saving) wx.navigateTo({ url: "/pages/personal/chat/conversation/index?contactId=" + e.currentTarget.dataset.id + "&history=1" });
    },
    async chat(e) {
        if (!session.can("chat-messages:send") || !session.can("chat-messages:read") || this.data.saving) return;
        this.setData({ saving: true, error: "" });
        try {
            const data = { targetUserId: e.currentTarget.dataset.user };
            data.clientRequestId = this.commandKey("open", data);
            const id = await http.request("/personal/chat/messages/open", { method: "POST", data });
            this.pending = null;
            const contact = this.data.detail || this.data.rows.find(row => row.targetUserId === data.targetUserId);
            wx.navigateTo({
                url: "/pages/personal/chat/conversation/index?id=" + id + "&from=contacts",
                success: result => result.eventChannel.emit("peer", contact ? { name: contact.displayName, avatar: contact.avatarData, contactId: contact.id } : {}),
            });
        } catch (error) { if (!this.disposed) this.setData({ error: error.message || "打开会话失败" }); }
        finally { if (!this.disposed) this.setData({ saving: false }); }
    },
    prev() { if (!this.data.loading && this.data.page > 1) { this.setData({ page: this.data.page - 1 }); this.load(); } },
    next() { if (!this.data.loading && this.data.page * 20 < this.data.total) { this.setData({ page: this.data.page + 1 }); this.load(); } }
});
