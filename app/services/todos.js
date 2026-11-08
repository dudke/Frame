const http = require("./request"), session = require("./session"), ui = require("./ui"), base = "/personal/todos/";
module.exports = function (kind) {
    const code = "todos-" + kind;
    return {
        data: {
            rows: [],
            page: 1,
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
        onLoad() {
            if (!session.guard(code + ":read"))
                return;
            const permissions = {};
            ["create", "update", "delete", "complete", "reopen", "archive", "reminders"].forEach(a => permissions[a] = session.can(code + ":" + a));
            this.setData({ permissions });
            this.load();
        },
        onUnload() {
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
        filter(e) {
            this.setData({ quick: e.currentTarget.dataset.quick, page: 1, archived: e.currentTarget.dataset.quick === "archived" });
            this.load();
        },
        async load() {
            if (this.disposed)
                return;
            if (this.data.loading) {
                this.reloadRequested = true;
                return;
            }
            this.reloadRequested = false;
            const query = () => http.query({
                page: this.data.page,
                pageSize: 20,
                keyword: this.data.keyword,
                quick: this.data.quick === "archived" ? "all" : this.data.quick,
                archived: this.data.archived,
                timeZone: "Asia/Shanghai",
                status: this.data.status || undefined,
                priority: this.data.priorityFilter === "" ? undefined : this.data.priorityFilter
            });
            const key = query();
            this.setData({ loading: true, error: "" });
            try {
                const [r, options] = await Promise.all([http.request(base + kind + (kind === "lists" ? "" : "?" + key)), kind === "tasks" ? http.request(base + "tasks/list-options").catch(() => null) : Promise.resolve(null)]);
                if (!this.disposed && key === query())
                    this.setData({ rows: kind === "lists" ? r : kind === "tasks" ? r.items.map(row => Object.assign({}, row, { listName: row.listId ? ((options || []).find(item => item.id === row.listId) || {}).name || "" : "未分类", dueText: row.dueAt ? ui.dateTime(row.dueAt) : "", remindText: row.remindAt ? ui.dateTime(row.remindAt) : "" })) : r.items, total: kind === "lists" ? r.length : r.total });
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
        async reminders(e) {
            if (!session.can("todos-tasks:reminders"))
                return;
            const page = e?.currentTarget?.dataset?.next ? this.data.reminderPage + 1 : 1;
            try {
                const r = await http.request(base + "tasks/reminders?page=" + page + "&pageSize=20");
                this.setData({ reminderRows: r.items, reminderPage: page, reminderTotal: r.total, showReminders: true });
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        async readReminder(e) {
            if (!session.can("todos-tasks:reminders"))
                return;
            try {
                await http.request(base + "tasks/reminders/" + e.currentTarget.dataset.id + "/read", { method: "POST" });
                this.reminders();
            }
            catch (e) {
                ui.error(this, e);
            }
        },
        closeReminders() {
            this.setData({ showReminders: false });
        },
        async edit(e) {
            if (this.data.saving || this.data.editLoading)
                return;
            const id = e.currentTarget.dataset.id || "";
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
                    lists = [{ id: null, name: "未分类" }].concat(await http.request(base + "tasks/list-options"));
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
                return this.setData({ error: "请填写标题" });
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
            const revision = this.detailRevision = (this.detailRevision || 0) + 1;
            try {
                const detail = await http.request(base + kind + "/" + e.currentTarget.dataset.id);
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
