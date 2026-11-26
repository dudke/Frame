// 复用 Web 契约 分享与关系权限由服务端校验
const http = require("./request"), session = require("./session"), ui = require("./ui"), files = require("./files"), sections = require("./couple-sections"), base = "/personal/couple";
const labels = {
    private: "仅自己",
    shared: "与伴侣共享",
    none: "不分享",
    dates: "仅分享日期",
    detail: "分享详细记录",
    countdown: "倒数日",
    countup: "累计天数",
    normal: "按普通月份",
    skip: "跳过",
    last: "使用最后一天",
    light: "少量",
    medium: "适中",
    heavy: "较多",
    todo: "待开始",
    doing: "进行中",
    done: "已完成"
};
const specs = {
    title: ["标题", "text"],
    notes: ["备注 / 正文", "textarea"],
    date: ["日期", "date"],
    endDate: ["结束日期", "date"],
    location: ["地点", "text"],
    annual: ["每年重复", "bool"],
    counter: ["计数方式", "select", ["countdown", "countup"]],
    milestones: ["里程碑提醒", "bool"],
    lunar: ["农历生日", "bool"],
    month: ["农历月", "number"],
    day: ["农历日", "number"],
    leapMonth: ["闰月", "bool"],
    leapPolicy: ["无闰月策略", "select", ["normal", "skip"]],
    shortPolicy: ["小月策略", "select", ["last", "skip"]],
    flow: ["流量", "select", ["light", "medium", "heavy"]],
    pain: ["疼痛 0–10", "number"],
    mood: ["心情", "text"],
    link: ["链接", "text"],
    priority: ["优先级", "number"],
    status: ["进度", "select", ["todo", "doing", "done"]],
    minimumBudget: ["预算下限", "number"],
    maximumBudget: ["预算上限", "number"],
    revealAtUtc: ["自动揭晓时间（本地时间）", "datetime"],
    unlockAtUtc: ["解锁时间（本地时间）", "datetime"],
    allDay: ["全天日程", "bool"],
    startsAtUtc: ["开始时间（本地时间）", "datetime"],
    endsAtUtc: ["结束时间（本地时间）", "datetime"],
    requireConfirmation: ["需要伴侣确认", "bool"],
    taste: ["口味", "text"],
    avoid: ["忌口", "text"],
    allergies: ["过敏信息", "text"],
    clothing: ["衣服尺码", "text"],
    shoe: ["鞋码", "text"],
    preferences: ["喜好", "text"],
    giftClues: ["礼物线索", "text"],
    reminder: ["开启提醒", "bool"],
    reminderTime: ["提醒时间", "time"],
    aheadDays: ["提前天数（逗号分隔）", "numbers"],
    remindBoth: ["同时提醒伴侣", "bool"],
    timeZone: ["时区", "text"],
    selectedIds: ["收录回忆", "ids"]
};
const extra = {
    anniversary: ["date", "annual", "counter", "milestones"],
    birthday: ["date", "lunar", "month", "day", "leapMonth", "leapPolicy", "shortPolicy"],
    event: ["date", "endDate", "allDay", "startsAtUtc", "endsAtUtc", "location", "requireConfirmation"],
    period: ["date", "endDate", "flow", "pain", "mood"],
    wish: ["date", "endDate", "priority", "status", "minimumBudget", "maximumBudget", "link"],
    gift: ["date", "maximumBudget", "revealAtUtc", "link"],
    capsule: ["unlockAtUtc"],
    question: ["date"],
    checklist: ["date", "status"],
    album: ["date", "endDate"],
    profile: ["taste", "avoid", "allergies", "clothing", "shoe", "preferences", "giftClues"]
};
function fresh(kind) {
    return {
        title: "",
        date: "",
        endDate: "",
        category: "custom",
        notes: "",
        visibility: kind === "period" ? "none" : ["gift", "capsule", "question"].includes(kind) ? "shared" : "private",
        annual: kind === "birthday",
        counter: "countdown",
        milestones: false,
        lunar: false,
        month: 1,
        day: 1,
        leapMonth: false,
        leapPolicy: "normal",
        shortPolicy: "last",
        flow: "medium",
        pain: 0,
        mood: "",
        link: "",
        priority: 2,
        status: "todo",
        reminder: false,
        aheadDays: [0],
        reminderTime: "09:00",
        timeZone: "Asia/Shanghai",
        remindBoth: false,
        source: "app",
        revision: 0,
        location: "",
        allDay: true,
        startsAtUtc: null,
        endsAtUtc: null,
        requireConfirmation: false,
        minimumBudget: 0,
        maximumBudget: 0,
        revealAtUtc: null,
        unlockAtUtc: null,
        selectedIds: [],
        taste: "",
        avoid: "",
        allergies: "",
        clothing: "",
        shoe: "",
        preferences: "",
        giftClues: ""
    };
}
module.exports = function (group) {
    return {
        data: {
            tabs: [],
            kind: "",
            code: "",
            rows: [],
            page: 1,
            total: 0,
            error: "",
            loading: false,
            saving: false,
            editor: false,
            inviteOpen: false,
            editLoading: false,
            form: {},
            fields: [],
            keyword: "",
            home: null,
            users: [],
            userIndex: -1,
            togetherDate: ui.date(),
            detail: null,
            interactions: [],
            interactionText: "",
            permissions: {},
            from: ui.month() + "-01",
            until: ui.date(new Date(new Date().getFullYear(), new Date().getMonth() + 1, 0)),
            statistics: null
        },
        onLoad(o) {
            const ids = group === "calendar" ? ["calendar", "anniversary", "birthday", "event"] : group === "plans" ? ["wish", "checklist", "gift"] : [group], tabs = sections.filter(x => ids.includes(x.id) && session.can(x.code + ":read"));
            if (!session.guard() || !tabs.length)
                return;
            const kind = tabs.some(x => x.id === o.tab) ? o.tab : tabs[0].id;
            this.setData({ tabs });
            this.activate(kind);
        },
        onUnload() {
            this.disposed = true;
            this.editRevision = (this.editRevision || 0) + 1;
            this.detailRevision = (this.detailRevision || 0) + 1;
        },
        activate(kind) {
            this.editRevision = (this.editRevision || 0) + 1;
            this.detailRevision = (this.detailRevision || 0) + 1;
            const item = sections.find(x => x.id === kind), permissions = {};
            ["create", "update", "delete", "respond", "invite", "unbind"].forEach(a => permissions[a] = session.can(item.code + ":" + a));
            this.setData({
                kind,
                code: item.code,
                permissions,
                rows: [],
                page: 1,
                total: 0,
                editor: false,
                detail: null,
                statistics: null,
                error: ""
            });
            this.load();
        },
        tab(e) {
            if (!this.data.saving && !this.data.loading && !this.data.editLoading)
                this.activate(e.currentTarget.dataset.id);
        },
        input(e) {
            this.setData({ [e.currentTarget.dataset.field]: e.detail.value });
        },
        search() {
            this.setData({ page: 1 });
            this.load();
        },
        async load() {
            if (this.disposed || !this.data.kind)
                return;
            if (this.data.loading) {
                this.reloadRequested = true;
                return;
            }
            this.reloadRequested = false;
            const query = () => JSON.stringify([this.data.kind, this.data.page, this.data.keyword, this.data.from, this.data.until]);
            const key = query(), k = this.data.kind;
            this.setData({ loading: true, error: "" });
            try {
                let patch;
                if (k === "home") {
                    const home = await http.request(base);
                    patch = { home, togetherDate: home.pair?.togetherDate || this.data.togetherDate };
                }
                else if (k === "reminders")
                    patch = { rows: await http.request(base + "/reminders") };
                else if (k === "calendar")
                    patch = { rows: await http.request(base + "/calendar?" + http.query({ from: this.data.from, until: this.data.until })) };
                else {
                    const r = await http.request(base + "/records?" + http.query({ kind: k, page: this.data.page, pageSize: 20, keyword: this.data.keyword }));
                    patch = { rows: r.items, total: r.total };
                    if (k === "period")
                        patch.statistics = await http.request(base + "/period-statistics");
                }
                if (!this.disposed && key === query())
                    this.setData(patch);
            }
            catch (e) {
                if (!this.disposed && key === query())
                    this.setData({ error: e.message || "加载失败，请重试" });
            }
            finally {
                if (!this.disposed) {
                    this.setData({ loading: false });
                    if (this.reloadRequested)
                        this.load();
                }
            }
        },
        async dictionary(type) {
            const rows = [];
            let page = 1;
            for (;;) {
                const batch = await http.request("/dorp/dictionary:" + type + "?page=" + page++ + "&pageSize=20");
                rows.push(...batch);
                if (batch.length < 20)
                    return rows;
            }
        },
        category(e) {
            const i = Number(e.detail.value);
            this.setData({ "form.category": this.data.categories[i].code, categoryIndex: i });
        },
        mood(e) {
            const i = Number(e.detail.value);
            this.setData({ "form.mood": this.data.moods[i].code, moodIndex: i });
        },
        fields() {
            const k = this.data.kind, keys = ["title", "notes"].concat((extra[k] || []).filter(id => id !== "mood")).concat(k === "profile" ? [] : ["reminder", "reminderTime", "aheadDays", "remindBoth", "timeZone"]);
            this.setData({ fields: keys.map(id => {
                    const [name, type, options] = specs[id];
                    const value = this.data.form[id];
                    return {
                        id,
                        name,
                        type,
                        options: options || [],
                        optionNames: (options || []).map(x => labels[x] || x),
                        displayValue: type === "datetime" ? ui.dateTime(value) : value,
                        index: options ? options.indexOf(value) : 0,
                        value: Array.isArray(value) ? value.join(",") : value
                    };
                }), visibilityOptions: k === "period" ? ["none", "dates", "detail"] : ["private", "shared"], visibilityNames: (k === "period" ? ["none", "dates", "detail"] : ["private", "shared"]).map(x => labels[x]), visibilityIndex: (k === "period" ? ["none", "dates", "detail"] : ["private", "shared"]).indexOf(this.data.form.visibility) });
        },
        async memories() {
            if (this.data.kind !== "album")
                return;
            try {
                const r = await http.request(base + "/memories?" + http.query({ from: this.data.form.date, until: this.data.form.endDate, }));
                this.setData({ memories: r.map(x => Object.assign({}, x, { selected: this.data.form.selectedIds.includes(x.id) })) });
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        selectMemories(e) {
            this.setData({ "form.selectedIds": e.detail.value });
        },
        async edit(e) {
            if (this.data.saving || this.data.editLoading)
                return;
            const id = e.currentTarget.dataset.id || "", kind = this.data.kind;
            if (!session.can(this.data.code + ":" + (id ? "update" : "create")))
                return;
            const revision = this.editRevision = (this.editRevision || 0) + 1;
            this.setData({ editLoading: true, error: "" });
            try {
                let form = fresh(kind);
                if (id) {
                    const r = await http.request(base + "/records/" + id);
                    if (!r.mine || r.readOnly)
                        return;
                    form = Object.assign(form, r.content, { revision: r.revision });
                }
                if (this.disposed || revision !== this.editRevision || kind !== this.data.kind)
                    return;
                this.editId = id;
                this.pending = null;
                this.setData({ form, editor: true, categories: [], moods: [], memories: [] });
                this.fields();
                const types = { anniversary: "anniversary_category", wish: "wish_category", event: "event_category", checklist: "checklist_category" };
                if (types[kind]) {
                    const categories = await this.dictionary("couple_" + types[kind]);
                    if (!this.disposed && revision === this.editRevision)
                        this.setData({ categories, categoryIndex: Math.max(0, categories.findIndex(x => x.code === form.category)) });
                }
                if (kind === "period") {
                    const moods = [{ code: "", name: "未选择" }].concat(await this.dictionary("couple_mood"));
                    if (!this.disposed && revision === this.editRevision)
                        this.setData({ moods, moodIndex: Math.max(0, moods.findIndex(x => x.code === form.mood)) });
                }
            }
            catch (e) {
                if (!this.disposed && revision === this.editRevision)
                    this.setData({ error: e.message || "编辑内容加载失败" });
            }
            finally {
                if (!this.disposed)
                    this.setData({ editLoading: false });
            }
        },
        field(e) {
            const id = e.currentTarget.dataset.field, type = specs[id][1];
            let value = e.detail.value;
            if (type === "bool")
                value = !!value;
            else if (type === "select")
                value = specs[id][2][Number(value)];
            else if (type === "number")
                value = value === "" ? 0 : Number(value);
            else if (type === "numbers")
                value = value.split(/[,，]/).filter(Boolean).map(Number);
            else if (type === "ids")
                value = value.split(/[,，]/).map(x => x.trim()).filter(Boolean);
            else if (type === "datetime") {
                const old = this.data.form[id] ? new Date(this.data.form[id]) : new Date(), part = e.currentTarget.dataset.part, date = part === "date" ? value : ui.date(old), time = part === "time" ? value : String(old.getHours()).padStart(2, "0") + ":" + String(old.getMinutes()).padStart(2, "0");
                value = new Date(date + "T" + time + ":00").toISOString();
            }
            this.setData({ ["form." + id]: value });
            if (type === "select" || type === "datetime")
                this.fields();
        },
        clearField(e) {
            const id = e.currentTarget.dataset.field;
            this.setData({ ["form." + id]: specs[id][1] === "datetime" ? null : "" });
            this.fields();
        },
        visibility(e) {
            const i = Number(e.detail.value);
            this.setData({ "form.visibility": this.data.visibilityOptions[i], visibilityIndex: i });
        },
        cancel() {
            if (this.data.saving)
                return;
            this.editRevision = (this.editRevision || 0) + 1;
            this.setData({ editor: false });
        },
        async save() {
            if (this.data.saving || !session.can(this.data.code + ":" + (this.editId ? "update" : "create")))
                return;
            const data = Object.assign({}, this.data.form, { source: "app" });
            if (!data.title.trim())
                return this.setData({ error: "请填写标题" });
            const fingerprint = JSON.stringify(data);
            if (!this.pending || this.pending.fingerprint !== fingerprint)
                this.pending = { fingerprint, data: Object.assign({}, data, { clientRequestId: ui.uuid() }) };
            this.setData({ saving: true, error: "" });
            try {
                await http.request(base + "/records/" + this.data.kind + (this.editId ? "/" + this.editId : ""), { method: this.editId ? "PUT" : "POST", data: this.pending.data });
                this.pending = null;
                this.setData({ editor: false, page: 1 });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async view(e) {
            const revision = this.detailRevision = (this.detailRevision || 0) + 1;
            try {
                const detail = await http.request(base + "/records/" + e.currentTarget.dataset.id);
                if (this.disposed || revision !== this.detailRevision)
                    return;
                const detailFields = ["date", "endDate", "visibility"].concat(extra[detail.kind] || []).filter((id, i, a) => a.indexOf(id) === i).filter(id => !["title", "notes", "selectedIds"].includes(id) && detail.content[id] !== undefined && detail.content[id] !== null && detail.content[id] !== "").map(id => ({ id, name: id === "visibility" ? "分享范围" : specs[id][0], value: typeof detail.content[id] === "boolean" ? (detail.content[id] ? "是" : "否") : labels[detail.content[id]] || (Array.isArray(detail.content[id]) ? detail.content[id].join(", ") : specs[id]?.[1] === "datetime" ? ui.dateTime(detail.content[id]) : String(detail.content[id])) }));
                this.setData({
                    detail,
                    detailFields,
                    interactions: [],
                    albumItems: [],
                    interactionId: "",
                    interactionText: ""
                });
                if (detail.kind === "album") {
                    const albumItems = await http.request(base + "/memories?" + http.query({ from: detail.content.date, until: detail.content.endDate, albumId: detail.id }));
                    if (!this.disposed && revision === this.detailRevision)
                        this.setData({ albumItems });
                }
                if (["question", "checklist", "event"].includes(detail.kind) && detail.bodyAvailable) {
                    const r = await http.request(base + "/records/" + detail.id + "/interactions");
                    if (!this.disposed && revision === this.detailRevision)
                        this.setData({ interactions: r.items });
                }
            }
            catch (e) {
                if (!this.disposed && revision === this.detailRevision)
                    this.setData({ error: e.message || "详情加载失败" });
            }
        },
        close() {
            this.detailRevision = (this.detailRevision || 0) + 1;
            this.setData({ detail: null });
        },
        async remove(e) {
            if (!session.can(this.data.code + ":delete") || this.data.saving || !await ui.confirm("删除这条记录？"))
                return;
            const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
            this.setData({ saving: true });
            try {
                await http.request(base + "/records/" + row.id + "?revision=" + row.revision, { method: "DELETE" });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async lifecycle(e) {
            const d = this.data.detail;
            if (!d || this.data.saving || !session.can(this.data.code + ":update") || !await ui.confirm("确认执行此操作？"))
                return;
            this.setData({ saving: true });
            try {
                this.setData({ detail: await http.request(base + "/records/" + d.id + "/lifecycle/" + e.currentTarget.dataset.action + "?revision=" + d.revision, { method: "POST" }) });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async interact(e) {
            const d = this.data.detail;
            if (!d || this.data.saving || !session.can(this.data.code + ":respond"))
                return;
            const kind = e.currentTarget.dataset.kind, text = e.currentTarget.dataset.text || this.data.interactionText;
            const editing = this.data.interactionId && this.interactionRow?.kind === kind ? this.interactionRow : null;
            const fingerprint = JSON.stringify([d.id, d.revision, kind, text, editing?.id]);
            if (!this.response || this.response.fingerprint !== fingerprint)
                this.response = { fingerprint, data: Object.assign({}, editing ? editing.content : { notes: "", assigneeId: null, dueDate: "", done: false, sort: 0 }, { text, revision: editing?.revision || 0, parentRevision: d.revision, source: "app", clientRequestId: ui.uuid() }) };
            this.setData({ saving: true });
            try {
                await http.request(base + "/records/" + d.id + "/interactions/" + kind + (editing ? "/" + editing.id : ""), { method: editing ? "PUT" : "POST", data: this.response.data });
                this.response = null;
                this.setData({ interactionText: "" });
                await this.view({ currentTarget: { dataset: { id: d.id } } });
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async toggleItem(e) {
            if (this.data.saving || !session.can(this.data.code + ":respond"))
                return;
            const d = this.data.detail, row = this.data.interactions.find(x => x.id === e.currentTarget.dataset.id);
            this.setData({ saving: true });
            try {
                await http.request(base + "/records/" + d.id + "/interactions/" + row.kind + "/" + row.id, { method: "PUT", data: Object.assign({}, row.content, { revision: row.revision, done: !row.content.done, parentRevision: d.revision, source: "app", clientRequestId: ui.uuid() }) });
                await this.view({ currentTarget: { dataset: { id: d.id } } });
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async removeFile(e) {
            if (this.data.saving || !session.can(this.data.code + ":update") || !await ui.confirm("删除这张照片？"))
                return;
            this.setData({ saving: true });
            try {
                await http.request(base + "/files/" + e.currentTarget.dataset.id, { method: "DELETE" });
                await this.view({ currentTarget: { dataset: { id: this.data.detail.id } } });
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        editInteraction(e) {
            const row = this.data.interactions.find(x => x.id === e.currentTarget.dataset.id);
            this.interactionRow = row;
            this.setData({ interactionId: row.id, interactionText: row.content.text });
        },
        async removeInteraction(e) {
            if (this.data.saving || !session.can(this.data.code + ":respond") || !await ui.confirm("删除这条回应？"))
                return;
            const row = this.data.interactions.find(x => x.id === e.currentTarget.dataset.id);
            this.setData({ saving: true });
            try {
                await http.request(base + "/records/" + this.data.detail.id + "/interactions/" + row.id + "?revision=" + row.revision, { method: "DELETE" });
                await this.view({ currentTarget: { dataset: { id: this.data.detail.id } } });
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async file(e) {
            try {
                await files.open(base + "/files/" + e.currentTarget.dataset.id, e.currentTarget.dataset.name);
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        async upload() {
            if (this.data.saving || !session.can(this.data.code + ":update"))
                return;
            const d = this.data.detail;
            if (!d?.mine || d.readOnly || !["wish", "capsule"].includes(d.kind))
                return;
            this.setData({ saving: true });
            try {
                if (!this.photoQueue || this.photoRecord !== d.id) {
                    const remaining = 5 - (d.files || []).length;
                    if (remaining < 1)
                        throw new Error("每条记录最多添加五张照片");
                    const photos = await ui.choosePhotos(remaining);
                    if (photos.length + (d.files || []).length > 5)
                        throw new Error("每条记录最多添加五张照片，请重新选择");
                    this.photoRecord = d.id;
                    this.photoQueue = photos.map(file => ({ file, key: ui.uuid() }));
                }
                while (this.photoQueue.length) {
                    const next = this.photoQueue[0];
                    await http.multipart(base + "/records/" + d.id + "/files", { clientRequestId: next.key }, [next.file], "POST", "file");
                    this.photoQueue.shift();
                }
                this.photoQueue = null;
                await this.view({ currentTarget: { dataset: { id: d.id } } });
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async read(e) {
            try {
                await http.request(base + "/reminders/" + e.currentTarget.dataset.id + "/read", { method: "POST" });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        async users() {
            if (!session.can("couple:invite"))
                return;
            try {
                const users = await http.request(base + "/users?keyword=" + encodeURIComponent(this.data.keyword));
                this.setData({ users: users.map(user => Object.assign({}, user, { label: user.name + ' (' + user.userName + ') · ' + user.organizations.join('、') })), userIndex: -1 });
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        pickUser(e) {
            this.setData({ userIndex: Number(e.detail.value) });
        },
        async together() {
            if (this.data.saving || !session.can("couple:update") || !this.data.home?.pair)
                return;
            this.setData({ saving: true });
            try {
                const data = { togetherDate: this.data.togetherDate, clientRequestId: ui.uuid(), source: "app" };
                await http.request(base + "/relationships/" + this.data.home.pair.id + "/date", { method: "PUT", data });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        openInvite() { if (this.data.permissions.invite && !this.data.saving) this.setData({ inviteOpen: true, error: "", keyword: "", users: [], userIndex: -1 }); },
        closeInvite() { if (!this.data.saving) this.setData({ inviteOpen: false }); },
        async invite() {
            if (!session.can("couple:invite") || this.data.saving)
                return;
            const user = this.data.users[this.data.userIndex];
            if (!user)
                return;
            const data = { userId: user.id, togetherDate: this.data.togetherDate, timeZone: "Asia/Shanghai", source: "app" };
            const fingerprint = JSON.stringify(data);
            if (!this.invitation || this.invitation.fingerprint !== fingerprint)
                this.invitation = { fingerprint, data: Object.assign({ clientRequestId: ui.uuid() }, data) };
            this.setData({ saving: true });
            try {
                await http.request(base + "/invitations", { method: "POST", data: this.invitation.data });
                this.invitation = null;
                this.setData({ inviteOpen: false });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        async relation(e) {
            const action = e.currentTarget.dataset.action;
            if (this.data.saving || !session.can("couple:" + (action === "unbind" ? "unbind" : "invite")))
                return;
            if (!await ui.confirm("确认" + (action === "unbind" ? "解除共享关系" : action === "accept" ? "接受邀请" : "撤销邀请") + "？"))
                return;
            this.setData({ saving: true });
            try {
                await http.request(base + "/" + (action === "unbind" ? "relationships/" : "invitations/") + e.currentTarget.dataset.id + "/" + action, { method: "POST", data: action === "accept" ? { clientRequestId: ui.uuid(), source: "app" } : undefined });
                await this.load();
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
    };
};
