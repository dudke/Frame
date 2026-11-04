const http = require("../../../../services/request"), session = require("../../../../services/session"), ui = require("../../../../services/ui"), base = "/personal/chat/contacts";
Page({
    data: {
        rows: [],
        page: 1,
        total: 0,
        tab: "contacts",
        tabs: ["contacts", "requests", "blocks"],
        found: [],
        keyword: "",
        error: "",
        loading: false,
        saving: false,
        permissions: {}
    },
    onLoad() {
        if (!session.guard("chat-contacts:read"))
            return;
        const permissions = {};
        ["apply", "handle", "remove", "block"].forEach(a => permissions[a] = session.can("chat-contacts:" + a));
        permissions.send = session.can("chat-messages:send") && session.can("chat-messages:read");
        this.setData({ permissions });
        this.load();
    },
    input(e) {
        this.setData({ keyword: e.detail.value });
    },
    tab(e) {
        this.setData({ tab: e.currentTarget.dataset.tab, page: 1 });
        this.load();
    },
    async load() {
        if (this.data.loading)
            return;
        this.setData({ loading: true, error: "" });
        try {
            const r = await http.request(base + "/page?" + http.query({ page: this.data.page, pageSize: 20, tab: this.data.tab }));
            this.setData({ rows: r.items, total: r.total });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ loading: false });
        }
    },
    async find() {
        if (!session.can("chat-contacts:apply") || !this.data.keyword.trim())
            return;
        try {
            this.setData({ found: await http.request(base + "/find?name=" + encodeURIComponent(this.data.keyword)) });
        }
        catch (e) {
            ui.error(this, e);
        }
    },
    async act(e) {
        const d = e.currentTarget.dataset, action = d.action;
        if (this.data.saving || !session.can("chat-contacts:" + (action === "unblock" ? "block" : action)))
            return;
        if (["remove", "block"].includes(action) && !await ui.confirm("确认" + (action === "remove" ? "移除联系人" : "屏蔽此联系人") + "？"))
            return;
        this.setData({ saving: true, error: "" });
        const data = { targetUserId: d.user, version: Number(d.version) || 0, clientRequestId: ui.uuid(), accept: d.accept === "yes" };
        try {
            await http.request(base + (action === "handle" ? "/" + d.id + "/handle" : "/" + action), { method: "POST", data });
            this.setData({ found: [] });
            await this.load();
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ saving: false });
        }
    },
    async chat(e) {
        if (!session.can("chat-messages:send") || !session.can("chat-messages:read") || this.data.saving)
            return;
        this.setData({ saving: true });
        try {
            const id = await http.request("/personal/chat/messages/open", { method: "POST", data: { targetUserId: e.currentTarget.dataset.user, clientRequestId: ui.uuid() } });
            wx.navigateTo({ url: "/pages/personal/chat/messages/index?id=" + id });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ saving: false });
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
});
