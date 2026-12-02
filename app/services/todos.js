const http = require("./request"), session = require("./session"), ui = require("./ui"), base = "/personal/todos/";
const listPreference = require("./todo-list-preference");
const taskFiles = require("./files");
const attachmentLimit = 9;
const isImage = name => /\.(png|jpe?g|gif|webp)$/i.test(name);

module.exports = function (kind, capturePage = false, archivePage = false) {
    const code = "todos-" + kind;
    return {
        data: {
            rows: [],
            page: 1,
            hasMore: false,
            loadMoreError: false,
            viewOnly: false,
            canManageLists: false,
            dateFilterLabel: kind === "history" ? "操作日期" : "创建日期",
            archivePage,
            fromDay: "",
            toDay: "",
            pinnedOnly: false,
            taskQuick: "",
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
            editorWritable: false,
            defaultListId: "",
            form: {},
            attachments: [],
            pendingAttachments: [],
            removedAttachmentIds: [],
            pickingAttachments: false,
            lists: [],
            listIndex: 0,
            keyword: "",
            detail: null,
            permissions: {},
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
            this.setData({ permissions, canReadTasks: session.can("todos-tasks:read") });
            if (kind === "lists") this.setData({ defaultListId: listPreference.getDefault() });
            const taskId = /^\d+$/.test(options?.id || "") ? options.id : "";
            if (capturePage) {
                this.taskId = taskId;
                this.setData({ viewOnly: !!taskId, canManageLists: session.can("todos-lists:read") && session.can("todos-lists:create") });
                if (taskId) wx.setNavigationBarTitle({ title: "待办详情" });
                else if (!session.guard("todos-tasks:create")) return;
                this.openEditor(taskId);
                return;
            }
            if (kind === "tasks" && taskId) {
                wx.redirectTo({ url: "/pages/personal/todos/capture/index?id=" + taskId });
                return;
            }
            if (kind === "tasks" && !archivePage) {
                const routeList = /^\d+$/.test(options?.listId || "") ? options.listId : "";
                this.setData({ filterListId: routeList || listPreference.getDefault() });
            }
            this.load();
        },
        onShow() {
            if (capturePage) {
                if (this.reloadListsAfterReturn) {
                    this.reloadListsAfterReturn = false;
                    this.openEditor();
                }
                return;
            }
            if (!session.can(code + ":read")) return;
            if (this.hasShown) this.load();
            this.hasShown = true;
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
            const selected = this.data.filterLists[index];
            if (!selected) return;
            this.setData({ filterListIndex: index, filterListId: selected.id, page: 1 });
            this.load();
        },
        historyFilter(e) {
            const action = e.currentTarget.dataset.action;
            this.setData({ historyAction: this.data.historyAction === action ? "" : action, page: 1 });
            this.load();
        },
        pinFilter() { this.setData({ pinnedOnly: !this.data.pinnedOnly, page: 1 }); this.load(); },
        filterTaskQuick(e) {
            const quick = e.currentTarget.dataset.quick;
            this.setData({ taskQuick: this.data.taskQuick === quick ? "" : quick });
            this.load();
        },
        filterDate(e) {
            const field = e.currentTarget.dataset.field;
            if (field !== "fromDay" && field !== "toDay") return;
            const fromDay = field === "fromDay" ? e.detail.value : this.data.fromDay;
            const toDay = field === "toDay" ? e.detail.value : this.data.toDay;
            if (fromDay && toDay && fromDay > toDay) {
                wx.showToast({ title: "开始日期不能晚于结束日期", icon: "none" });
                return;
            }
            this.setData({ fromDay, toDay });
            this.load();
        },
        clearDateFilter() {
            this.setData({ fromDay: "", toDay: "" });
            this.load();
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
        async load(append = false) {
            append = append === true;
            if (this.disposed || capturePage || !session.can(code + ":read"))
                return;
            if (this.data.loading) {
                if (!append) this.reloadRequested = true;
                return;
            }
            this.reloadRequested = false;
            const requestedPage = append ? this.data.page + 1 : 1;
            const query = () => {
                const filters = [];
                const { fromDay, toDay, keyword, historyAction, taskQuick } = this.data;
                const noDeadline = kind === "tasks" && taskQuick === "no-deadline";
                const highPriority = kind === "tasks" && taskQuick === "high-priority";
                if (noDeadline) filters.push({ field: "dueAt", operator: "isNull", values: [] });
                if (kind !== "lists" && fromDay) {
                    const from = new Date(fromDay + "T00:00:00+08:00");
                    filters.push({ field: "createdAt", operator: "gte", values: [from.toISOString()] });
                }
                if (kind !== "lists" && toDay) {
                    // 半开区间，包含结束日期当天。
                    const until = new Date(Date.parse(toDay + "T00:00:00+08:00") + 86400000);
                    filters.push({ field: "createdAt", operator: "lt", values: [until.toISOString()] });
                }
                if (kind === "history") {
                    if (keyword.trim()) filters.push({ field: "title", operator: "contains", values: [keyword.trim()] });
                    if (historyAction && historyAction !== "overdue-complete") filters.push({ field: "action", operator: "eq", values: [historyAction] });
                }
                return http.query({
                    pageSize: 20,
                    keyword: this.data.keyword,
                    pinnedOnly: kind === "tasks" ? this.data.pinnedOnly : undefined,
                    quick: kind === "tasks" && !noDeadline && !highPriority ? taskQuick : undefined,
                    status: archivePage ? historyAction || undefined : noDeadline ? "open" : undefined,
                    archived: archivePage ? true : undefined,
                    priority: highPriority ? 3 : undefined,
                    includeArchived: undefined,
                    overdueCompleted: kind === "history" && historyAction === "overdue-complete" ? true : undefined,
                    timeZone: "Asia/Shanghai",
                    listId: this.data.filterListId || undefined,
                    filters: filters.length ? JSON.stringify(filters) : undefined
                });
            };
            const key = query();
            this.setData({ loading: true, error: "", loadMoreError: false });
            try {
                const [r, options] = await Promise.all([http.request(base + kind + (kind === "lists" ? "/page?pageSize=20&page=" + requestedPage : "?" + key + "&page=" + requestedPage)), kind === "tasks" && !append ? this.listOptions() : Promise.resolve(null)]);
                if (!this.disposed && key === query()) {
                    if (options && this.data.filterListId && !options.some(item => item.id === this.data.filterListId)) {
                        this.setData({ filterListId: "", filterListIndex: 0 });
                        this.reloadRequested = true;
                        return;
                    }
                    const lists = options || this.data.filterLists.slice(1);
                    const items = r.items.map(row => Object.assign({}, row, {
                        listName: kind === "tasks" ? (row.listId ? (lists.find(item => item.id === row.listId) || {}).name || "未分类" : "未分类") : row.listName,
                        overdueCompleted: kind === "history" && row.action === "complete" && Date.parse(row.completedAt) > Date.parse(row.dueAt),
                        dueText: ui.dateTime(row.dueAt), remindText: ui.dateTime(row.remindAt),
                        createdText: ui.dateTime(row.createdAt), completedText: ui.dateTime(row.completedAt)
                    }));
                    const existingIds = new Set(this.data.rows.map(row => row.id));
                    const rows = append ? this.data.rows.concat(items.filter(row => !existingIds.has(row.id))) : items;
                    this.setData({ rows, total: r.total, page: requestedPage,
                        hasMore: requestedPage * 20 < r.total,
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
        edit(e) { return this.openEditor(capturePage ? this.taskId : e?.currentTarget?.dataset.id || ""); },
        async openEditor(id = "") {
            if (this.data.saving || this.data.editLoading)
                return;
            if (kind === "tasks" && !capturePage) return;
            const writable = !this.data.viewOnly && session.can(code + ":" + (id ? "update" : "create"));
            if (!writable && !(kind === "tasks" && id && session.can(code + ":read"))) return;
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
                    priority: kind === "tasks" ? 1 : 0,
                    startAt: kind === "tasks" && !id ? new Date().toISOString() : null,
                    dueAt: null,
                    remindAt: null,
                    children: []
                }, lists = [], attachments = [];
                if (kind === "tasks") {
                    const [options, detail] = await Promise.all([
                        this.listOptions(),
                        id ? http.request(base + "tasks/" + id) : Promise.resolve(null)
                    ]);
                    lists = options;
                    if (detail) {
                        lists = [{ id: null, name: "未分类" }].concat(options);
                        form = { ...detail.task, children: detail.children };
                        attachments = (detail.attachments || []).map(file => ({ ...file, image: isImage(file.fileName) }));
                        lists = lists.filter(list => !list.isShared || list.id === form.listId);
                    } else {
                        const defaultId = listPreference.getDefault();
                        const preferred = options.find(list => list.id === defaultId)
                            || options.find(list => !list.isShared) || options[0];
                        form.listId = preferred?.id || null;
                    }
                }
                else if (id)
                    form = Object.assign({}, this.data.rows.find(x => x.id === id));
                for (const field of ["startAt", "dueAt", "remindAt"]) {
                    const date = form[field] ? new Date(form[field]) : null;
                    form[field + "Date"] = date ? ui.date(date) : "";
                    form[field + "Time"] = date ? String(date.getHours()).padStart(2, "0") + ":" + String(date.getMinutes()).padStart(2, "0") : "09:00";
                }
                if (!this.disposed && revision === this.editRevision)
                    this.setData({ form, lists, attachments, pendingAttachments: [], removedAttachmentIds: [], editorWritable: writable, sharedListLocked: !!id && lists.some(list => list.id === form.listId && list.isShared), listIndex: Math.max(0, lists.findIndex(x => x.id === form.listId)), editor: true });
            }
            catch (e) {
                if (!this.disposed)
                    this.setData({ error: e.message || (kind === "tasks" && id ? "待办详情加载失败" : "编辑内容加载失败") });
            }
            finally {
                if (!this.disposed)
                    this.setData({ editLoading: false });
            }
        },
        cancel() {
            if (this.data.saving) return;
            if (capturePage) wx.navigateBack();
            else this.setData({ editor: false });
        },
        openListManagement() {
            if (!capturePage || this.data.viewOnly || this.data.lists.length || !this.data.canManageLists) return;
            wx.navigateTo({
                url: "/pages/personal/todos/lists/index",
                success: () => { this.reloadListsAfterReturn = true; },
                fail: () => { this.setData({ error: "无法打开待办清单" }); }
            });
        },
        list(e) {
            const i = Number(e.detail.value);
            const target = this.data.lists[i];
            if (!target || this.data.sharedListLocked || (this.data.form.id && target.isShared)) return;
            this.setData({ listIndex: i, "form.listId": target.id });
        },
        priority(e) {
            if (!this.data.editorWritable || this.data.saving) return;
            this.setData({ "form.priority": Number(e.detail.value) + 1 });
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
        async pickAttachments(e) {
            if (!this.data.editorWritable || this.data.saving || this.data.pickingAttachments) return;
            const remaining = attachmentLimit - this.data.attachments.length - this.data.pendingAttachments.length;
            if (remaining <= 0) { wx.showToast({ title: "最多可添加 9 个附件", icon: "none" }); return; }
            const photos = e.currentTarget.dataset.kind === "image";
            const revision = this.editRevision;
            this.setData({ pickingAttachments: true, error: "" });
            try {
                const picked = await (photos ? ui.choosePhotos(remaining) : ui.chooseFiles(remaining));
                if (!this.disposed && revision === this.editRevision && this.data.editor) {
                    this.setData({ pendingAttachments: this.data.pendingAttachments.concat(picked.map(file => ({
                        ...file, key: ui.uuid(), image: photos || isImage(file.name)
                    }))) });
                }
            } catch (error) {
                if (!this.disposed && revision === this.editRevision) ui.error(this, error);
            } finally {
                if (!this.disposed) this.setData({ pickingAttachments: false });
            }
        },
        removePendingAttachment(e) {
            if (!this.data.editorWritable || this.data.saving) return;
            const key = e.currentTarget.dataset.key;
            this.setData({ pendingAttachments: this.data.pendingAttachments.filter(file => file.key !== key) });
        },
        removeAttachment(e) {
            if (!this.data.editorWritable || this.data.saving) return;
            const id = e.currentTarget.dataset.id;
            if (!this.data.attachments.some(file => file.id === id)) return;
            this.setData({ attachments: this.data.attachments.filter(file => file.id !== id),
                removedAttachmentIds: this.data.removedAttachmentIds.concat(id) });
        },
        previewPendingImage(e) {
            const path = e.currentTarget.dataset.path;
            if (this.data.pendingAttachments.some(file => file.path === path && file.image)) wx.previewImage({ urls: [path] });
        },
        async previewAttachment(e) {
            const file = this.data.attachments.find(item => item.id === e.currentTarget.dataset.id);
            if (!file || !this.data.form.id) return;
            try { await taskFiles.open(base + "tasks/" + this.data.form.id + "/attachments/" + file.id, file.fileName); }
            catch (error) { if (!this.disposed) ui.error(this, error); }
        },
        async save() {
            if (!this.data.editorWritable || this.data.saving || this.data.pickingAttachments)
                return;
            const f = this.data.form;
            if (kind === "tasks" && !f.id && !this.data.lists.some(list => list.id === f.listId))
                return this.setData({ error: "请先选择待办清单" });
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
                startAt: f.startAt,
                removedAttachmentIds: this.data.removedAttachmentIds,
                dueAt: f.dueAt,
                remindAt: f.remindAt,
                children: f.children,
                version: f.version
            };
            const files = kind === "tasks" ? this.data.pendingAttachments : [];
            const fingerprint = JSON.stringify({ data, files });
            if (!this.pending || this.pending.fingerprint !== fingerprint)
                this.pending = { fingerprint, data: Object.assign({ clientRequestId: ui.uuid() }, data) };
            this.setData({ saving: true, error: "" });
            try {
                const path = base + kind + (f.id ? "/" + f.id : "");
                const method = f.id ? "PUT" : "POST";
                if (files.length) await http.multipart(path + "/capture", { payload: JSON.stringify(this.pending.data) }, files, method);
                else await http.request(path, { method, data: this.pending.data });
                this.pending = null;
                this.setData({ editor: false, page: 1 });
                if (capturePage) wx.navigateBack();
                else await this.load();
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
            const { id, action } = e.currentTarget.dataset;
            const fromDetail = capturePage && this.data.viewOnly && this.data.form.id === id;
            const row = fromDetail ? this.data.form : this.data.rows.find(x => x.id === id);
            if (!row || !session.can(code + ":" + (action === "unarchive" ? "archive" : action === "pin" || action === "unpin" ? "update" : action)))
                return;
            if (action === "delete") {
                const message = kind === "lists" ? "删除清单？任务将移到未分类。" : "删除这条待办？";
                if (!await ui.confirm(message) || this.data.saving) return;
            }
            const key = row.id + ":" + row.version + ":" + action;
            if (!this.command || this.command.key !== key)
                this.command = { key, data: { version: row.version, action, clientRequestId: ui.uuid(), moveToUnlisted: true, targetListId: null } };
            this.setData({ saving: true, error: "" });
            try {
                await http.request(base + kind + "/" + row.id + (kind === "lists" ? "/delete" : "/action"), { method: "POST", data: this.command.data });
                this.command = null;
                if (action === "pin" || action === "unpin") wx.showToast({ title: action === "pin" ? "已置顶" : "已取消置顶" });
                if (action === "delete" && kind === "lists" && listPreference.getDefault() === id) {
                    listPreference.setDefault("");
                    this.setData({ defaultListId: "" });
                }
                if (fromDetail) {
                    this.setData({ "form.archived": action === "archive", "form.version": row.version + 1 });
                    wx.showToast({ title: action === "archive" ? "已归档" : "已取消归档" });
                } else await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        view(e) { return this.viewTask(e.currentTarget.dataset.id); },
        async viewTask(id) {
            if (!session.can(code + ":read")) return;
            if (kind === "tasks") {
                wx.navigateTo({ url: "/pages/personal/todos/capture/index?id=" + encodeURIComponent(id) });
                return;
            }
            const revision = this.detailRevision = (this.detailRevision || 0) + 1;
            try {
                const detail = await http.request(base + kind + "/" + id);
                const row = detail.history;
                detail.record = Object.assign({}, row, { dueText: ui.dateTime(row.dueAt), remindText: ui.dateTime(row.remindAt), createdText: ui.dateTime(row.createdAt), completedText: ui.dateTime(row.completedAt) });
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
