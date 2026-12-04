// 复用 Web 契约 分享与关系权限由服务端校验
const http = require("./request"), session = require("./session"), ui = require("./ui"), files = require("./files"), sections = require("./couple-kinds"), base = "/personal/couple";
const partnerFromHome = require("./couple-partner");
const deviceTimeZone = require('./couple-timezone');
const pageSize = 20;
const titles = { calendar: "纪念与日程", plans: "心愿与礼物", album: "回忆册", capsule: "时间胶囊" };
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
    notes: ["备注", "textarea"],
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
    revealAtUtc: ["自动揭晓", "datetime"],
    unlockAtUtc: ["解锁时间", "datetime"],
    allDay: ["全天日程", "bool"],
    startsAtUtc: ["开始时间", "datetime"],
    endsAtUtc: ["结束时间", "datetime"],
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
    aheadDays: ["提前天数", "numbers"],
    remindBoth: ["同时提醒伴侣", "bool"],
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
        date: kind === "question" ? ui.date() : "",
        endDate: "",
        category: "custom",
        notes: "",
        visibility: kind === "period" ? "detail" : "shared",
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
        reminder: ["anniversary", "birthday", "event"].includes(kind),
        aheadDays: [0],
        reminderTime: "09:00",
        timeZone: deviceTimeZone(),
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
        giftClues: "", eyeRecords: []
    };
}
module.exports = function (group) {
    return {
        data: {
            tabs: [],
            pageTitle: "共享空间",
            editorPage: false,
            hasProfile: false,
            kind: "",
            code: "",
            rows: [],
            page: 0,
            hasMore: false,
            total: 0,
            error: "",
            loading: false,
            saving: false,
            editor: false,
            inviteOpen: false,
            partnerPage: false,
            partner: null, partnerEditing: false, unbindOpen: false, unbindPassword: "", unbindError: "",
            partnerFields: [],
            editLoading: false,
            form: {}, editorFiles: [], pendingPhotos: [], avatarBusy: false,
            fields: [],
            keyword: "",
            searchFrom: "", searchUntil: "", creator: "", creatorIndex: 0, creatorNames: ["全部创建人", "我创建的", "对方创建的"], partnerNickname: "",
            home: null,
            users: [],
            userIndex: -1,
            togetherDate: ui.date(),
            detail: null,
            detailInList: false,
            detailOpeningId: "",
            interactions: [],
            interactionText: "",
            permissions: {},
            from: ui.month() + "-01",
            until: ui.date(new Date(new Date().getFullYear(), new Date().getMonth() + 1, 0)),
            statistics: null
        },
        onLoad(o = {}) {
            if (!session.guard('couple:read')) return;
            const tabs = sections.filter(x => x.group === group);
            if (o.id && !o.mode && group !== "profile" && group !== "home") o.mode = "detail";
            this.options = o;
            this.setData({ inviteOpen: o.mode === "invite", partnerPage: group === "home" && o.mode !== "invite", tabs, editorPage: o.mode === 'editor' || o.mode === 'detail', viewingRecord: o.mode === 'detail', pageTitle: titles[group] || tabs[0]?.name || "共享空间" });
            const kind = tabs.some(x => x.id === o.tab) ? o.tab : tabs.length > 1 ? 'all' : tabs[0]?.id;
            this.activate(this.data.editorPage && kind === 'all' ? tabs[0].id : kind);
        },
        onShow() {
            if (this.shown && !this.data.editorPage) this.load();
            this.shown = true;
        },
        onUnload() {
            this.disposed = true;
            this.editRevision = (this.editRevision || 0) + 1;
            this.detailRevision = (this.detailRevision || 0) + 1;
        },
        activate(kind) {
            this.editRevision = (this.editRevision || 0) + 1;
            this.detailRevision = (this.detailRevision || 0) + 1;
            const item = sections.find(x => x.id === kind) || { code: "couple" }, permissions = {};
            ["create", "update", "delete", "respond", "invite", "unbind"].forEach(a => permissions[a] = session.can(item.code + ":" + a));
            this.setData({
                kind,
                code: item.code,
                permissions,
                rows: [],
                page: 0,
                hasMore: false,
                total: 0,
                editor: false,
                detail: null,
                statistics: null,
                error: ""
            });
            if (this.data.editorPage) this.openEditor({ currentTarget: { dataset: { id: this.options.id || '' } } });
            else this.load();
        },
        tab(e) {
            if (!this.data.saving && !this.data.loading && !this.data.editLoading)
                this.activate(e.currentTarget.dataset.id);
        },
        input(e) {
            this.setData({ [e.currentTarget.dataset.field]: e.detail.value });
        },
        dateSearch(e) { if (this.data.loading) return; this.input(e); this.search(); },
        resetSearch() { this.setData({searchFrom:"",searchUntil:"",keyword:"",creator:"",creatorIndex:0}); this.search(); },
        search() {
            if (this.data.searchFrom && this.data.searchUntil && this.data.searchFrom > this.data.searchUntil) return this.setData({error:"开始日期不能晚于结束日期"});
            this.searchKeyword = this.data.keyword.trim();
            this.close();
            this.load();
        },
        async load(append = false) {
            if (this.disposed || !this.data.kind)
                return;
            if (this.data.loading) {
                if (!append) this.reloadRequested = true;
                return;
            }
            this.reloadRequested = false;
            const query = () => JSON.stringify([this.data.kind, this.searchKeyword, this.data.from, this.data.until, this.data.searchFrom, this.data.searchUntil, this.data.creator]);
            const key = query(), k = this.data.kind;
            const page = append ? this.data.page + 1 : 1;
            this.setData(append ? { loading: true, error: "" } : { loading: true, error: "", rows: [], total: 0, page: 0, hasMore: false });
            if (this.data.partnerPage) this.setData({ partner: null, partnerFields: [] });
            try {
                let patch;
                if (k === "home") {
                    const home = await http.request(base + (this.data.partnerPage ? "?partnerDetails=true" : ""));
                    const profile = home.partnerProfile;
                    const partnerFields = profile ? ["taste", "avoid", "allergies", "clothing", "shoe", "preferences", "giftClues", "notes"]
                        .filter(id => profile[id]).map(id => ({ id, name: specs[id][0], value: profile[id] })) : [];
                    patch = { home, partner: partnerFromHome(home), partnerFields, partnerNickname: home.pair?.partnerNickname || "", togetherDate: home.pair?.togetherDate || this.data.togetherDate };
                }
                else if (k === "reminders")
                    patch = { rows: await http.request(base + "/reminders") };
                else if (k === "calendar")
                    patch = { rows: await http.request(base + "/calendar?" + http.query({ from: this.data.from, until: this.data.until })) };
                else {
                    const r = await http.request(base + "/records?" + http.query({ kind: k === "all" ? this.data.tabs.map(x => x.id).join(",") : k, page, pageSize, keyword: this.searchKeyword || "", filters: JSON.stringify(this.queryFilters()) }));
                    const rows = r.items.map(row => {
                        const section = sections.find(x => x.id === row.kind);
                        return Object.assign({}, row, { kindName: section?.name || "记录", kindIcon: section?.icon || "≡", categoryName: row.categoryName === "custom" ? "自定义" : row.categoryName });
                    });
                    const known = new Set(append ? this.data.rows.map(row => row.id) : []);
                    patch = { rows: append ? this.data.rows.concat(rows.filter(row => !known.has(row.id))) : rows, total: r.total, page, hasMore: page * pageSize < r.total };
                    if (k === "profile") patch.hasProfile = r.hasOwnProfile || r.items.some(x => x.mine);
                    if (k === "period")
                        patch.statistics = await http.request(base + "/period-statistics");
                }
                if (!this.disposed && !this.reloadRequested && key === query())
                    {
                    if (patch.rows) patch.detailInList = patch.rows.some(row => row.id === this.data.detail?.id);
                    this.setData(patch);
                    if (k === "profile" && patch.rows?.length) await this.view({currentTarget:{dataset:{id:(patch.rows.find(row => row.mine) || patch.rows[0]).id}}});
                    if (this.options.id && !this.data.editorPage && !this.openedInitial) { this.openedInitial = true; await this.view({currentTarget:{dataset:{id:this.options.id}}}); }
                }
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
        creator(e) { if (this.data.loading) return; const i = Number(e.detail.value); this.setData({creatorIndex:i,creator:["","mine","partner"][i]}); this.search(); },
        queryFilters() {
            const filters=[];
            if(this.data.searchFrom) filters.push({field:"date",operator:"gte",values:[this.data.searchFrom]});
            if(this.data.searchUntil) filters.push({field:"date",operator:"lte",values:[this.data.searchUntil]});
            if(this.data.creator) filters.push({field:"creator",operator:"eq",values:[this.data.creator]});
            return filters;
        },
        addEyeRecord() { const records=this.data.form.eyeRecords || []; if(records.length >= 100)return this.setData({error:"最多保存 100 次检查"}); this.setData({"form.eyeRecords":records.concat({date:ui.date(),leftVision:"",rightVision:"",leftAstigmatism:null,rightAstigmatism:null})}); },
        eyeInput(e) { const {index,field}=e.currentTarget.dataset; const value=e.detail.value; this.setData({["form.eyeRecords["+index+"]."+field]:field.includes("Astigmatism") ? (value === "" ? null : value) : value}); },
        async notifyQuestion(e) {
            if(this.data.saving || !this.data.permissions.respond) return;
            const id=e.currentTarget.dataset.id;
            this.questionNotifications=this.questionNotifications || {};
            const request=this.questionNotifications[id] || (this.questionNotifications[id]={clientRequestId:ui.uuid(),source:"app"});
            this.setData({saving:true,error:""});
            try { await http.request(base+"/records/"+id+"/notify",{method:"POST",data:request}); delete this.questionNotifications[id]; wx.showToast({title:"已通知对方"}); }
            catch(e){ui.error(this,e);} finally{this.setData({saving:false});}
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
            const k = this.data.kind;
            const writing = !this.data.viewingRecord && k !== "profile";
            const details = k === "anniversary"
                ? ["date", "counter", "annual", "remindBoth", "milestones", "reminder", "reminderTime", "aheadDays"]
                : (extra[k] || []).filter(id => id !== "mood").concat("reminder", "remindBoth", "reminderTime", "aheadDays");
            const keys = k === "profile" ? ["notes"]
                : writing ? ["title", "notes", ...details] : ["title", ...details, "notes"];
            this.setData({ fields: keys.map(id => {
                    const [name, type, options] = specs[id];
                    const value = this.data.form[id];
                    return {
                        id,
                        name: k === "capsule" && id === "notes" ? "正文" : writing && k === "question" && id === "title" ? "问题" : name,
                        type,
                        half: ["bool", "number", "select", "time", "numbers", "date"].includes(type),
                        options: options || [],
                        optionNames: (options || []).map(x => labels[x] || x),
                        displayValue: type === "datetime" ? ui.dateTime(value) : value,
                        index: options ? options.indexOf(value) : 0,
                        readValue: type === "bool" ? (value ? "是" : "否") : type === "select" ? labels[value] || value : type === "datetime" ? ui.dateTime(value) || "" : Array.isArray(value) ? value.join("、") || "" : value === "" || value === null || value === undefined ? "" : String(value),
                        value: Array.isArray(value) ? value.join(",") : value
                    };
                }), visibilityOptions: k === "period" ? ["none", "dates", "detail"] : ["private", "shared"], visibilityNames: ["仅自己", "让对象回答"], visibilityIndex: (k === "period" ? ["none", "dates", "detail"] : ["private", "shared"]).indexOf(this.data.form.visibility) });
        },
        async chooseProfileAvatar(e) {
            if (this.data.saving || this.data.avatarBusy || this.data.viewingRecord || !e.detail.avatarUrl) return;
            this.setData({ avatarBusy: true, error: "" });
            try {
                const compressed = await new Promise((resolve, reject) => wx.compressImage({ src: e.detail.avatarUrl, quality: 70, compressedWidth: 160, compressedHeight: 160, success: resolve, fail: reject }));
                const file = await new Promise((resolve, reject) => wx.getFileSystemManager().readFile({ filePath: compressed.tempFilePath, encoding: "base64", success: resolve, fail: reject }));
                if (file.data.length > 87384) throw new Error("头像不能超过 64 KB，请重新选择");
                this.setData({ "form.avatarData": "data:image/" + (file.data.startsWith("/9j/") ? "jpeg" : "png") + ";base64," + file.data });
            } catch (error) { this.setData({ error: error.message || "头像读取失败，请重试" }); }
            finally { this.setData({ avatarBusy: false }); }
        },
        async pickEditorPhotos() {
            if (this.data.saving || this.data.viewingRecord || this.pickingPhotos) return;
            this.pickingPhotos = true;
            try {
                const remaining = 5 - (this.data.editorFiles || []).length - (this.data.pendingPhotos || []).length;
                if (remaining < 1) throw new Error("每条记录最多添加五张照片");
                const photos = await ui.choosePhotos(remaining);
                this.setData({ pendingPhotos: (this.data.pendingPhotos || []).concat(photos.map(file => ({ file, key: ui.uuid() }))) });
            } catch (error) { this.setData({ error: error.message || "选择图片失败" }); }
            finally { this.pickingPhotos = false; }
        },
        discardEditorPhoto(e) { if (!this.data.saving) this.setData({ pendingPhotos: this.data.pendingPhotos.filter(row => row.key !== e.currentTarget.dataset.key) }); },
        async removeEditorFile(e) {
            if (this.data.saving || this.data.viewingRecord || !await ui.confirm("删除这张图片？")) return;
            this.setData({ saving: true });
            try { await http.request(base + "/files/" + e.currentTarget.dataset.id, { method: "DELETE" }); this.setData({ editorFiles: this.data.editorFiles.filter(row => row.id !== e.currentTarget.dataset.id) }); }
            catch (error) { ui.error(this, error); } finally { this.setData({ saving: false }); }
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
        edit(e) {
            const id = e.currentTarget.dataset.id || '';
            const row = this.data.rows.find(x => x.id === id);
            const kind = row?.kind || (this.data.kind === 'all' ? this.data.tabs[0].id : this.data.kind);
            if (!session.can('couple:' + (id ? 'update' : 'create'))) return;
            if (kind === 'profile' && !id && this.data.hasProfile) return;
            wx.navigateTo({ url: '/pages/personal/couple/' + group + '/index?mode=editor&tab=' + kind + (id ? '&id=' + encodeURIComponent(id) : '') });
        },
        async editorType(e) {
            if (this.editId || this.data.saving || this.data.editLoading) return;
            const item = this.data.tabs.find(tab => tab.id === e.currentTarget.dataset.id);
            if (!item) return;
            if (this.data.kind === item.id) return;
            this.setData({ kind: item.id });
            await this.openEditor({ currentTarget: { dataset: {} } });
        },
        async openEditor(e) {
            if (this.data.saving || this.data.editLoading)
                return;
            const id = e.currentTarget.dataset.id || "", kind = this.data.kind;
            if (!session.can(this.data.code + ":" + (this.data.viewingRecord ? "read" : id ? "update" : "create")))
                return;
            const revision = this.editRevision = (this.editRevision || 0) + 1;
            this.setData({ editLoading: true, error: "" });
            try {
                let form = fresh(kind), record = null;
                if (id) {
                    const r = await http.request(base + "/records/" + id);
                    record = r;
                    if (r.kind !== kind || !this.data.viewingRecord && (!r.mine || r.readOnly))
                        throw new Error("这条记录不能修改");
                    form = Object.assign(form, r.content, { revision: r.revision });
                    if (this.data.viewingRecord) this.setData({detail:r,canEditRecord:r.mine && !r.readOnly && this.data.permissions.update && !(r.kind === "capsule" && r.lifecycle !== "draft")});
                }
                if (this.disposed || revision !== this.editRevision || kind !== this.data.kind)
                    return;
                this.editId = id;
                this.pending = null;
                this.setData({ form, editorFiles: record?.files || [], pendingPhotos: [], editor: true, categories: [], moods: [], memories: [], typeIndex: this.data.tabs.findIndex(x => x.id === kind), editingExisting: !!id });
                this.fields();
                if (this.data.viewingRecord) await this.view({currentTarget:{dataset:{id}}}, record);
                const types = { anniversary: "anniversary_category", wish: "wish_category", event: "event_category", checklist: "checklist_category" };
                if (types[kind]) {
                    const categories = await this.dictionary("couple_" + types[kind]);
                    if (!this.disposed && revision === this.editRevision) {
                        const categoryIndex = Math.max(0, categories.findIndex(x => x.code === form.category));
                        this.setData({ categories, categoryIndex });
                        if (!id && categories.length) this.setData({ "form.category": categories[categoryIndex].code });
                    }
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
            if (this.data.viewingRecord) return;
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
            if (this.data.viewingRecord) return;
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
            if (this.data.editorPage) wx.navigateBack();
            else this.setData({ editor: false });
        },
        async save() {
            if (this.data.viewingRecord) return;
            if (this.data.saving || this.data.avatarBusy || this.pickingPhotos || this.data.editLoading || !this.data.editor || !session.can(this.data.code + ":" + (this.editId ? "update" : "create")))
                return;
            const data = Object.assign({}, this.data.form, { source: "app", timeZone: deviceTimeZone(), visibility: this.data.kind === "question" ? this.data.form.visibility : this.data.kind === "period" ? "detail" : "shared" });
            if (this.data.kind !== "profile" && !data.title.trim())
                return this.setData({ error: "请填写标题" });
            if(this.data.kind === "profile") {
                delete data.title;
                data.eyeRecords=(data.eyeRecords || []).map(row=>({...row,leftAstigmatism:row.leftAstigmatism === null || row.leftAstigmatism === "" ? null : Number(row.leftAstigmatism),rightAstigmatism:row.rightAstigmatism === null || row.rightAstigmatism === "" ? null : Number(row.rightAstigmatism)}));
                if(data.eyeRecords.some(row=>!row.date || row.date > ui.date() || [row.leftAstigmatism,row.rightAstigmatism].some(v=>v!==null && (!Number.isFinite(v) || Math.abs(v)>20)))) return this.setData({error:"请核对检查日期和散光度数（屈光度 D）"});
            }
            const fingerprint = JSON.stringify(data);
            if (!this.pending || this.pending.fingerprint !== fingerprint)
                this.pending = { fingerprint, data: Object.assign({}, data, { clientRequestId: ui.uuid() }) };
            this.setData({ saving: true, error: "" });
            try {
                const saved = await http.request(base + "/records/" + this.data.kind + (this.editId ? "/" + this.editId : ""), { method: this.editId ? "PUT" : "POST", data: this.pending.data });
                this.editId = saved.id;
                this.setData({ "form.revision": saved.revision, editingExisting: true, editorFiles: saved.files || [] });
                this.pending = null;
                while (this.data.pendingPhotos?.length) {
                    const next = this.data.pendingPhotos[0];
                    const uploaded = await http.multipart(base + "/records/" + saved.id + "/files", { clientRequestId: next.key }, [next.file], "POST", "file");
                    this.setData({ pendingPhotos: this.data.pendingPhotos.slice(1), editorFiles: this.data.editorFiles.concat({ id: uploaded.id, name: next.file.name }) });
                }
                if (this.data.editorPage) { wx.showToast({ title: "已保存" }); wx.navigateBack(); return; }
                this.setData({ editor: false });
                await this.load();
            }
            catch (e) {
                ui.error(this, e);
            }
            finally {
                this.setData({ saving: false });
            }
        },
        enableRecordEdit() {
            if (!this.data.saving && this.data.canEditRecord && this.data.detail?.mine && !this.data.detail.readOnly) this.setData({viewingRecord:false});
        },
        toggleRecord(e) {
            if (this.data.saving) return;
            const id = e.currentTarget.dataset.id;
            if (!this.data.editorPage && this.data.kind !== "profile") {
                const kind = this.data.rows.find(row=>row.id === id)?.kind || this.data.kind;
                wx.navigateTo({url:"/pages/personal/couple/"+group+"/index?mode=detail&tab="+kind+"&id="+encodeURIComponent(id)}); return;
            }
            if (this.data.detail?.id === id || this.data.detailOpeningId === id) { this.close(); return; }
            return this.view(e);
        },
        async view(e, loadedRecord = null) {
            const revision = this.detailRevision = (this.detailRevision || 0) + 1;
            const id = e.currentTarget.dataset.id;
            this.setData({detailOpeningId:id, error:"", ...(this.data.detail?.id !== id ? {detail:null,interactions:[]} : {})});
            try {
                const detail = loadedRecord || await http.request(base + "/records/" + id);
                if (this.disposed || revision !== this.detailRevision)
                    return;
                const detailFields = ["date", "endDate"].concat(extra[detail.kind] || []).filter((id, i, a) => a.indexOf(id) === i).filter(id => !["title", "notes", "selectedIds"].includes(id) && detail.content[id] !== undefined && detail.content[id] !== null && detail.content[id] !== "").map(id => ({ id, name: id === "visibility" ? "分享范围" : specs[id][0], value: typeof detail.content[id] === "boolean" ? (detail.content[id] ? "是" : "否") : labels[detail.content[id]] || (Array.isArray(detail.content[id]) ? detail.content[id].join(", ") : specs[id]?.[1] === "datetime" ? ui.dateTime(detail.content[id]) : String(detail.content[id])) }));
                this.setData({
                    detail,
                    detailFields,
                    detailOpeningId:"",
                    detailInList:this.data.rows.some(row => row.id === detail.id),
                    profileGroups: detail.kind === "profile" ? [
                        {name:"饮食习惯",icon:"♧",ids:["taste","avoid","allergies"]},
                        {name:"穿戴尺码",icon:"◇",ids:["clothing","shoe"]},
                        {name:"喜好与心意",icon:"♡",ids:["preferences","giftClues"]}
                    ].map(group=>({...group,items:group.ids.map(id=>({id,name:specs[id][0],value:detail.content[id] || ""}))})) : [],
                    interactions: [],
                    albumItems: [],
                    interactionId: "",
                    interactionText: ""
                }, () => {
                    if (!this.data.editorPage && !this.disposed && revision === this.detailRevision && (this.data.kind === "profile" || !this.data.detailInList || !e.type)) wx.pageScrollTo({ selector: "#couple-record-detail", duration: this.data.kind === "profile" ? 0 : 160 });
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
                    this.setData({ error: e.message || "详情加载失败",detailOpeningId:"" });
            }
        },
        close() {
            this.detailRevision = (this.detailRevision || 0) + 1;
            this.setData({ detail: null, detailOpeningId:"", detailInList:false, interactions:[], interactionText:"", interactionId:"" });
        },
        async remove(e) {
            const row = this.data.rows.find(x => x.id === e.currentTarget.dataset.id);
            if (!row || !session.can(this.data.code + ":delete") || this.data.saving || !await ui.confirm("删除这条记录？")) return;
            this.setData({ saving: true });
            try {
                await http.request(base + "/records/" + row.id + "?revision=" + row.revision, { method: "DELETE" });
                if (this.data.detail?.id === row.id) this.close();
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
        cancelPartner() { if (!this.data.saving) this.setData({partnerEditing:false,partnerNickname:this.data.home.pair.partnerNickname || "",togetherDate:this.data.home.pair.togetherDate || "",error:""}); },
        editPartner() { if (!this.data.saving && this.data.permissions.update) this.setData({partnerEditing:true}); },
        closeUnbind() { if (!this.data.saving) this.setData({unbindOpen:false,unbindPassword:"",unbindError:""}); },
        async confirmUnbind() {
            if (this.data.saving || !this.data.permissions.unbind) return;
            if (!this.data.unbindPassword) return this.setData({unbindError:"请输入当前账号密码"});
            this.setData({saving:true,unbindError:""});
            try {
                await http.request(base + "/relationships/" + this.data.home.pair.id + "/unbind", {method:"POST",data:{password:this.data.unbindPassword}});
                this.setData({unbindOpen:false,unbindPassword:"",partnerEditing:false});
                await this.load(); wx.showToast({title:"已解除关系"});
            } catch(e) { this.setData({unbindError:e.message || "解除失败",unbindPassword:""}); }
            finally { this.setData({saving:false}); }
        },
        async together() {
            if (this.data.saving || !session.can("couple:update") || !this.data.home?.pair)
                return;
            this.setData({ saving: true });
            try {
                const data = { partnerNickname: this.data.partnerNickname, timeZone: deviceTimeZone(), togetherDate: this.data.togetherDate, clientRequestId: ui.uuid(), source: "app" };
                await http.request(base + "/relationships/" + this.data.home.pair.id + "/date", { method: "PUT", data });
                this.setData({partnerEditing:false}); await this.load(); wx.showToast({title:"已保存"});
            }
            catch (e) { ui.error(this,e); }
            finally { this.setData({saving:false}); }
        },
        openInvite() { if (this.data.permissions.invite && !this.data.saving) wx.navigateTo({ url: "/pages/personal/couple/home/index?mode=invite" }); },
        closeInvite() { if (!this.data.saving) wx.navigateBack(); },
        async invite() {
            if (!session.can("couple:invite") || this.data.saving)
                return;
            const user = this.data.users[this.data.userIndex];
            if (!user)
                return;
            const data = { userId: user.id, togetherDate: this.data.togetherDate, timeZone: deviceTimeZone(), source: "app" };
            const fingerprint = JSON.stringify(data);
            if (!this.invitation || this.invitation.fingerprint !== fingerprint)
                this.invitation = { fingerprint, data: Object.assign({ clientRequestId: ui.uuid() }, data) };
            this.setData({ saving: true });
            try {
                await http.request(base + "/invitations", { method: "POST", data: this.invitation.data });
                this.invitation = null;
                wx.showToast({ title: "邀请已发送" });
                wx.navigateBack();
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
            if (action === "unbind") { this.setData({unbindOpen:true,unbindPassword:"",unbindError:""}); return; }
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
        onReachBottom() {
            if (!this.data.detail && this.data.hasMore && !this.data.loading) this.load(true);
        },
        more() { this.onReachBottom(); },
        retry() { this.load(this.data.page > 0); }
    };
};
