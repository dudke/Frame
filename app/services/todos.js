const http = require("./request"), session = require("./session"), ui = require("./ui"), base = "/personal/todos/";
module.exports = function (kind) {
    const code = "todos-" + kind;
    return {
        data: {
            rows: [],
            page: 1,
            hasMore: false,
            loadMoreError: false,
            quickTitle: "",
            filterLists: [{ id: "", name: "全部清单" }],
            filterListIndex: 0,
            filterListId: "",
            historyAction: "",
            overdueCount: 0,
            total: 0,
            error: "",
            loading: false,
            saving: false,
            editor: false,
            form: {},
            lists: [],
            listIndex: 0,
            keyword: "",
            quick: "all",
            archived: false,
            detail: null,
            permissions: {},
            status: "",
            statusIndex: 0,
            priorityFilter: "",
            priorityIndex: 0,
            editLoading: false,
            actionNames: {
                complete: "已完成",
                reopen: "已重开",
                archive: "已归档",
                unarchive: "取消归档",
                delete: "已删除",
                create: "已创建",
                update: "已更新"
            }
        },
        onLoad(options) {
            if (!session.guard(code + ":read"))
                return;
            const permissions = {};
            ["create", "update", "delete", "complete", "reopen", "archive"].forEach(a => permissions[a] = session.can(code + ":" + a));
            this.setData({ permissions });
            this.load();
            if (kind === "tasks" && options && options.mode === "editor") this.edit();
        },
        onShow() {
            if (!session.can(code + ":read")) return;
            if (kind === "tasks") {
                this.updateDeadlines();
                clearInterval(this.deadlineTimer);
                this.deadlineTimer = setInterval(() => this.updateDeadlines(), 1000);
            }
        },
        onHide() {
            clearInterval(this.deadlineTimer);
        },
        onReachBottom() {
            this.more();
        },
        async onPullDownRefresh() {
            try { await this.load(); } finally { wx.stopPullDownRefresh(); }
        },
        onUnload() {
            clearInterval(this.deadlineTimer);
            this.disposed = true;
            this.editRevision = (this.editRevision || 0) + 1;
            this.detailRevision = (this.detailRevision || 0) + 1;
        },
        statusFilter(e) {
            const i = Number(e.detail.value);
            this.setData({ statusIndex: i, status: ["", "open", "completed"][i], page: 1 });
            this.load();
        },
        filterPriority(e) {
            const i = Number(e.detail.value);
            this.setData({ priorityIndex: i, priorityFilter: i === 0 ? "" : i - 1, page: 1 });
            this.load();
        },
        input(e) {
            this.setData({ ["form." + e.currentTarget.dataset.field]: e.detail.value });
        },
        searchInput(e) {
            this.setData({ keyword: e.detail.value });
        },
        search() {
            this.setData({ page: 1 });
            this.load();
        },
        filterList(e) {
            const index = Number(e.detail.value);
            this.setData({ filterListIndex: index, filterListId: this.data.filterLists[index].id, page: 1 });
            this.load();
        },
        historyFilter(e) {
            this.setData({ historyAction: e.currentTarget.dataset.action, page: 1 });
            this.load();
        },
        quickInput(e) { this.setData({ quickTitle: e.detail.value }); },
        async quickAdd() {
            const title = this.data.quickTitle.trim();
            if (!title || this.data.saving || this.data.editLoading || !session.can("todos-tasks:create")) return;
            await this.edit({ currentTarget: { dataset: {} } });
            if (this.data.editor) this.setData({ "form.title": title, quickTitle: "" });
        },
        updateDeadlines() {
            if (this.disposed || kind !== "tasks") return;
            const now = Date.now(), patch = {};
            this.data.rows.forEach((row, index) => {
                const overdue = row.status === "open" && !row.archived && !!row.dueAt && Date.parse(row.dueAt) < now;
                const reminderDue = row.status === "open" && !row.archived && !!row.remindAt && Date.parse(row.remindAt) <= now;
                if (row.overdue !== overdue) patch["rows[" + index + "].overdue"] = overdue;
                if (row.reminderDue !== reminderDue) patch["rows[" + index + "].reminderDue"] = reminderDue;
            });
            const count = this.data.rows.filter(row => row.status === "open" && !row.archived && row.dueAt && Date.parse(row.dueAt) < now).length;
            if (count !== this.data.overdueCount) patch.overdueCount = count;
            if (Object.keys(patch).length) this.setData(patch);
        },
        filter(e) {
            this.setData({ quick: e.currentTarget.dataset.quick, page: 1, archived: e.currentTarget.dataset.quick === "archived" });
            this.load();
        },
        async load(append = false) {
            append = append === true;
            if (this.disposed || !session.can(code + ":read"))
                return;
            if (this.data.loading) {
                if (!append) this.reloadRequested = true;
                return;
            }
            this.reloadRequested = false;
            const requestedPage = append ? this.data.page + 1 : 1;
            const query = () => http.query({
                pageSize: 20,
                keyword: this.data.keyword,
                quick: this.data.quick === "archived" ? "all" : this.data.quick,
                archived: this.data.archived,
                timeZone: "Asia/Shanghai",
                status: this.data.status || undefined,
                priority: this.data.priorityFilter === "" ? undefined : this.data.priorityFilter,
                listId: this.data.filterListId || undefined,
                filters: kind === "history" ? JSON.stringify([
                    ...(this.data.keyword.trim() ? [{ field: "title", operator: "contains", values: [this.data.keyword.trim()] }] : []),
                    ...(this.data.historyAction ? [{ field: "action", operator: "eq", values: [this.data.historyAction] }] : [])
                ]) : undefined
            });
            const key = query();
            this.setData({ loading: true, error: "", loadMoreError: false });
            try {
                const [r, options] = await Promise.all([http.request(base + kind + (kind === "lists" ? "" : "?" + key + "&page=" + requestedPage)), kind === "tasks" && !append ? this.listOptions() : Promise.resolve(null)]);
                if (!this.disposed && key === query()) {
                    if (options && this.data.filterListId && !options.some(item => item.id === this.data.filterListId)) {
                        this.setData({ filterListId: "", filterListIndex: 0 });
                        this.reloadRequested = true;
                        return;
                    }
                    const lists = options || this.data.filterLists.slice(1);
                    const items = (kind === "lists" ? r : r.items).map(row => Object.assign({}, row, {
                        listName: kind === "tasks" ? (row.listId ? (lists.find(item => item.id === row.listId) || {}).name || "未分类" : "未分类") : row.listName,
                        dueText: ui.dateTime(row.dueAt), remindText: ui.dateTime(row.remindAt),
                        createdText: ui.dateTime(row.createdAt), completedText: ui.dateTime(row.completedAt)
                    }));
                    const existingIds = new Set(this.data.rows.map(row => row.id));
                    const rows = append ? this.data.rows.concat(items.filter(row => !existingIds.has(row.id))) : items;
                    this.setData({ rows, total: kind === "lists" ? r.length : r.total, page: requestedPage,
                        hasMore: kind !== "lists" && requestedPage * 20 < r.total,
                        ...(options ? { filterLists: [{ id: "", name: "全部清单" }].concat(options), filterListIndex: this.data.filterListId ? options.findIndex(item => item.id === this.data.filterListId) + 1 : 0 } : {}) });
                    this.updateDeadlines();
                }
            }
            catch (e) {
                if (!this.disposed && key === query())
                    this.setData({ error: e.message || "加载失败，请重试", loadMoreError: append });
            }
            finally {
                if (!this.disposed) {
                    this.setData({ loading: false });
                    if (this.reloadRequested)
                        this.load();
                }
            }
        },
        listOptions() {
            // 列表与首页新增并发进入时共用请求，完成后释放，不缓存权限或清单。
            if (!this.listOptionsRequest)
                this.listOptionsRequest = http.request(base + "tasks/list-options").finally(() => { this.listOptionsRequest = null; });
            return this.listOptionsRequest;
        },
        async edit(e) {
            if (this.data.saving || this.data.editLoading)
                return;
            const id = e && e.currentTarget ? e.currentTarget.dataset.id || "" : "";
            if (!session.can(code + ":" + (id ? "update" : "create")))
                return;
            const revision = this.editRevision = (this.editRevision || 0) + 1;
            this.pending = null;
            this.setData({ error: "", editLoading: true });
            try {
                let form = {
                    id: "",
                    version: 0,
                    title: "",
                    notes: "",
                    name: "",
                    sort: 0,
                    listId: null,
                    priority: 0,
                    dueAt: null,
                    remindAt: null,
                    children: []
                }, lists = [];
                if (kind === "tasks") {
                    lists = [{ id: null, name: "未分类" }].concat(await this.listOptions());
                    if (id) {
                        const r = await http.request(base + "tasks/" + id);
                        form = Object.assign({}, r.task, { children: r.children });
                    }
                }
                else if (id)
                    form = Object.assign({}, this.data.rows.find(x => x.id === id));
                for (const field of ["dueAt", "remindAt"]) {
                    const date = form[field] ? new Date(form[field]) : null;
                    form[field + "Date"] = date ? ui.date(date) : "";
                    form[field + "Time"] = date ? String(date.getHours()).padStart(2, "0") + ":" + String(date.getMinutes()).padStart(2, "0") : "09:00";
                }
                if (!this.disposed && revision === this.editRevision)
                    this.setData({ form, lists, listIndex: Math.max(0, lists.findIndex(x => x.id === form.listId)), editor: true });
            }
            catch (e) {
                if (!this.disposed)
                    this.setData({ error: e.message || "编辑内容加载失败" });
            }
            finally {
                if (!this.disposed)
                    this.setData({ editLoading: false });
            }
        },
        cancel() {
            if (!this.data.saving)
                this.setData({ editor: false });
        },
        list(e) {
            const i = Number(e.detail.value);
            this.setData({ listIndex: i, "form.listId": this.data.lists[i].id });
        },
        priority(e) {
            this.setData({ "form.priority": Number(e.detail.value) });
        },
        date(e) {
            const field = e.currentTarget.dataset.field;
            this.setData({ ["form." + field]: e.detail.value ? new Date(e.detail.value + "T" + (this.data.form[field + "Time"] || "09:00") + ":00").toISOString() : null, ["form." + field + "Date"]: e.detail.value });
        },
        time(e) {
            const field = e.currentTarget.dataset.field, date = this.data.form[field + "Date"] || (this.data.form[field] ? ui.date(this.data.form[field]) : "");
            this.setData({ ["form." + field + "Time"]: e.detail.value });
            if (date)
                this.setData({ ["form." + field]: new Date(date + "T" + e.detail.value + ":00").toISOString() });
        },
        clearDate(e) {
            const f = e.currentTarget.dataset.field;
            this.setData({ ["form." + f]: null, ["form." + f + "Date"]: "", ["form." + f + "Time"]: "09:00" });
        },
        child(e) {
            const children = this.data.form.children.slice();
            children[Number(e.currentTarget.dataset.index)].title = e.detail.value;
            this.setData({ "form.children": children });
        },
        childDone(e) {
            const children = this.data.form.children.slice(), i = Number(e.currentTarget.dataset.index);
            children[i].completed = !children[i].completed;
            this.setData({ "form.children": children });
        },
        addChild() {
            this.setData({ "form.children": this.data.form.children.concat({ id: "0", title: "", completed: false }) });
        },
        removeChild(e) {
            this.setData({ "form.children": this.data.form.children.filter((_, i) => i !== Number(e.currentTarget.dataset.index)) });
        },
        async save() {
            if (this.data.saving)
                return;
            const f = this.data.form;
            if (!session.can(code + ":" + (f.id ? "update" : "create")))
                return;
            if (!(kind === "lists" ? f.name : f.title)?.trim())
                return this.setData({ error: kind === "lists" ? "请填写清单名称" : "请填写标题" });
            if (kind === "tasks" && f.children.some(child => !child.title.trim()))
                return this.setData({ error: "请填写子任务标题或移除空白子任务" });
            if (kind === "lists" && !Number.isInteger(Number(f.sort)))
                return this.setData({ error: "排序必须为整数" });
            const data = kind === "lists" ? { name: f.name, sort: Number(f.sort), version: f.version } : {
                title: f.title,
                notes: f.notes,
                listId: f.listId,
                priority: Number(f.priority),
                dueAt: f.dueAt,
                remindAt: f.remindAt,
                children: f.children,
                version: f.version
            };
            const fingerprint = JSON.stringify(data);
            if (!this.pending || this.pending.fingerprint !== fingerprint)
                this.pending = { fingerprint, data: Object.assign({ clientRequestId: ui.uuid() }, data) };
            this.setData({ saving: true, error: "" });
            try {
                await http.request(base + kind + (f.id ? "/" + f.id : ""), { method: f.id ? "PUT" : "POST", data: this.pending.data });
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
        async action(e) {
            if (this.data.saving)
                return;
            const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id), action = e.currentTarget.dataset.action;
            if (!session.can(code + ":" + (action === "unarchive" ? "archive" : action)))
                return;
            if (action === "delete" && !await ui.confirm(kind === "lists" ? "删除清单？任务将移到未分类。" : "删除这条待办？"))
                return;
            const key = row.id + ":" + row.version + ":" + action;
            if (!this.command || this.command.key !== key)
                this.command = { key, data: { version: row.version, action, clientRequestId: ui.uuid(), moveToUnlisted: true, targetListId: null } };
            this.setData({ saving: true });
            try {
                await http.request(base + kind + "/" + row.id + (kind === "lists" ? "/delete" : "/action"), { method: "POST", data: this.command.data });
                this.command = null;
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
            if (!session.can(code + ":read")) return;
            const revision = this.detailRevision = (this.detailRevision || 0) + 1;
            try {
                const detail = await http.request(base + kind + "/" + e.currentTarget.dataset.id);
                const row = detail.history || detail.task;
                detail.record = Object.assign({}, row, { listName: detail.history ? row.listName : (this.data.rows.find(item => item.id === row.id) || {}).listName, dueText: ui.dateTime(row.dueAt), remindText: ui.dateTime(row.remindAt), createdText: ui.dateTime(row.createdAt), completedText: ui.dateTime(row.completedAt) });
                if (!this.disposed && revision === this.detailRevision)
                    this.setData({ detail });
            }
            catch (e) {
                if (!this.disposed)
                    this.setData({ error: e.message || "快照加载失败" });
            }
        },
        close() {
            this.detailRevision = (this.detailRevision || 0) + 1;
            this.setData({ detail: null });
        },
        more() {
            if (this.data.hasMore && !this.data.loading) return this.load(true);
        }
    };
};
