const http = require("../../../../services/request");
const session = require("../../../../services/session");
const ui = require("../../../../services/ui");
const files = require("../../../../services/files");
const calls = require("../../../../services/chat-calls");
const base = "/personal/chat/messages";
let recorder, recordingPage;

function getRecorder() {
    if (!recorder) {
        recorder = wx.getRecorderManager();
        recorder.onStart(() => {
            if (!recordingPage) return;
            if (recordingPage.discardRecording) return recorder.stop();
            recordingPage.setData({ recording: true, startingVoice: false });
        });
        recorder.onStop(result => {
            const page = recordingPage;
            recordingPage = null;
            if (page) page.recorded(result);
        });
        recorder.onError(() => {
            const page = recordingPage;
            recordingPage = null;
            if (page && !page.disposed) page.setData({ recording: false, startingVoice: false, sendError: "录音失败，请检查麦克风权限后重试" });
        });
    }
    return recorder;
}

Page({
    data: {
        historyMode: false, keyword: "", searchFrom: "", searchUntil: "", kindIndex: 0, kindNames: ["全部类型", "图片", "文件", "语音"], messages: [], images: {}, imageStates: {}, mediaErrors: {}, voiceLoading: "", inputFocus: false, inputCursor: 0, name: "会话", peerInitial: "聊", selfInitial: "我", body: "",
        loadingHistory: false, hasMore: false, canSend: false, recording: false, startingVoice: false,
        saving: false, filePending: false, error: "", sendError: "", playing: "", anchor: ""
    },
    onLoad(options) {
        if (!session.guard("chat-messages:read") || !/^\d+$/.test(options.id || options.contactId || "")) return;
        this.id = options.id;
        this.historyContact = options.history === "1" ? options.contactId : "";
        this.setData({ historyMode: options.history === "1" });
        this.fromContacts = options.from === "contacts";
        const app = getApp(), user = app.globalData.profile.user;
        this.accountId = user.id;
        this.media = new Map();
        const capsule = wx.getMenuButtonBoundingClientRect();
        const statusHeight = wx.getWindowInfo().statusBarHeight || 0;
        const barHeight = capsule.height ? capsule.height + 2 * Math.max(0, capsule.top - statusHeight) : 44;
        this.setData({
            statusHeight, barHeight, sideWidth: capsule.width ? capsule.width + 20 : 100,
            canSend: !this.data.historyMode && session.can("chat-messages:send"), selfInitial: (user.displayName || user.userName || "我").slice(0, 1),
            selfAvatar: user.avatarData || ""
        });
        const channel = this.getOpenerEventChannel();
        if (channel) channel.on("peer", peer => this.setPeer(peer));
        if (!this.data.selfAvatar) http.request("/auth/profile").then(profile => {
            if (!this.disposed) this.setData({ selfAvatar: profile.avatarData || "" });
        }).catch(() => {});
    },
    setPeer(peer) {
        const name = peer.name || "会话";
        this.contactId = /^\d+$/.test(peer.contactId || "") && String(peer.contactId) !== "0" ? peer.contactId : "";
        this.setData({ name, peerAvatar: peer.avatar || "", peerInitial: name.slice(0, 1), canDetail: !!this.contactId && session.can("chat-contacts:read") });
    },
    async onShow() {
        if (this.historyContact && !this.id) {
            try {
                const [conversation, peer] = await Promise.all([http.request(base + "/contact/" + this.historyContact), http.request("/personal/chat/contacts/" + this.historyContact)]);
                if (this.disposed) return;
                this.id = conversation.id;
                this.setPeer({ name: peer.remark || peer.name || peer.userName, avatar: peer.avatarData, contactId: peer.id });
                if (!this.id) this.setData({ error: "暂无聊天记录" });
            } catch (error) { if (!this.disposed) this.setData({ error: error.message }); return; }
        }
        if (!this.id || !session.guard("chat-messages:read")) return;
        this.visible = true;
        this.loadRecentImages(this.data.messages);
        if (this.data.historyMode) {
            if (!this.historyLoaded || this.historySearchPending) {
                this.historyLoaded = true;
                this.searchHistory();
            }
        }
        else this.poll();
        if (this.refreshPeer && this.contactId && session.can("chat-contacts:read")) {
            this.refreshPeer = false;
            const id = this.contactId;
            http.request("/personal/chat/contacts/" + id).then(row => {
                if (!this.disposed) this.setPeer({ name: row.remark || row.name || row.userName, avatar: row.avatarData, contactId: id });
            }).catch(() => {});
        }
    },
    onHide() {
        this.visible = false;
        clearTimeout(this.pollTimer);
        clearTimeout(this.historySearchTimer);
        this.historySearchTimer = null;
        this.stopAudio();
        if (recordingPage === this) {
            this.discardRecording = true;
            if (this.data.recording) recorder.stop();
        }
    },
    onUnload() {
        this.onHide();
        this.disposed = true;
        if (this.audio) this.audio.destroy();
    },
    back() {
        if ((!this.data.historyMode && this.fromContacts) || getCurrentPages().length <= 1)
            wx.switchTab({ url: "/pages/personal/chat/messages/index" });
        else wx.navigateBack();
    },
    detail() {
        if (!this.data.canDetail) return;
        this.refreshPeer = true;
        wx.navigateTo({ url: "/pages/personal/chat/contacts/index?detailId=" + this.contactId });
    },
    selfDetail() { wx.navigateTo({ url: "/pages/personal/profile/index" }); },
    input(e) { this.cursor = e.detail.cursor; this.setData({ body: e.detail.value }); },
    blurInput(e) { this.cursor = e.detail.cursor; this.setData({ inputFocus: false }); },
    confirmSend(e) {
        this.setData({ body: e.detail.value });
        this.send();
    },
    newline() {
        if (this.data.recording || this.data.startingVoice || this.data.body.length >= 4000) return;
        const body = this.data.body;
        const cursor = Number.isInteger(this.cursor) && this.cursor >= 0 ? Math.min(this.cursor, body.length) : body.length;
        this.cursor = cursor + 1;
        this.setData({ body: body.slice(0, cursor) + "\n" + body.slice(cursor), inputCursor: this.cursor, inputFocus: true });
    },
    async poll() {
        clearTimeout(this.pollTimer);
        const revision = this.pollRevision = (this.pollRevision || 0) + 1;
        await Promise.all([this.load(), this.loadCall()]);
        if (this.visible && revision === this.pollRevision)
            this.pollTimer = setTimeout(() => this.poll(), 5000);
    },
    async loadCall() {
        if (Date.now() < (this.callsRetryAt || 0)) return;
        try {
            const result = await calls.incoming();
            if (this.visible && !this.disposed) this.setData({ callsEnabled: result.enabled, incoming: result.incoming });
            if (!result.enabled) this.callsRetryAt = Date.now() + 30000;
        } catch (_) { this.callsRetryAt = Date.now() + 30000; }
    },
    async openCall(event) {
        if (this.data.callBusy || this.data.recording || this.data.startingVoice) return;
        const kind = event.currentTarget.dataset.kind;
        if (kind !== "join" && (!this.data.callsEnabled || !this.data.canSend)) return;
        const incoming = this.data.incoming;
        if (kind === "join" && !incoming) return;
        this.setData({ callBusy: true });
        try {
            if (kind === "join") await calls.join(incoming.id);
            else await calls.start(this.id, kind);
        } catch (error) { wx.showToast({ title: error.message || "无法打开通话", icon: "none" }); }
        finally { if (!this.disposed) this.setData({ callBusy: false }); }
    },
    present(item) {
        const attachment = item.attachment;
        let kind = "";
        if (attachment) {
            if (/^聊天语音-\d+\.(mp3|wav)$/i.test(attachment.fileName)) kind = "voice";
            else if (/^image\//i.test(attachment.contentType || "")) kind = "image";
            else kind = "file";
        }
        return Object.assign({}, item, { kind, mine: String(item.ownerUserId) === String(this.accountId), time: ui.dateTime(item.createdAt) });
    },
    async load(older = false) {
        if (!this.visible || this.fetching) return;
        const historyRevision = this.historyRevision;
        const current = this.data.messages.filter(item => !item.local);
        const edge = older ? current[0] : current[current.length - 1];
        if (older && !edge) return;
        this.fetching = true;
        if (older) this.setData({ loadingHistory: true });
        try {
            const cursor = edge ? "&" + (older ? "before" : "after") + "=" + edge.sequence : "";
            const result = await http.request(base + "/" + this.id + "?" + http.query({ pageSize: 20, kind: this.historyKind || "", filters: JSON.stringify(this.historyFilters || []) }) + cursor);
            if (this.disposed || !this.visible || historyRevision !== this.historyRevision) return;
            // 使用响应到达时的列表，保留请求途中新增的本地发送记录。
            const confirmed = new Set(result.items.map(item => item.clientRequestId));
            const latest = this.data.messages.filter(item => item.local ? !confirmed.has(item.clientRequestId) : Number(item.sequence) > Number(result.clearedSequence || 0));
            const cleared = latest.length < this.data.messages.length;
            const existing = latest.filter(item => !item.local);
            const pending = latest.filter(item => item.local);
            const seen = new Set(existing.map(item => item.id));
            const added = result.items.filter(item => !seen.has(item.id)).map(item => this.present(item));
            const messages = (older ? added.concat(existing) : existing.concat(added)).concat(pending);
            if (cleared || older || added.length || !edge) {
                const anchor = older ? edge : messages[messages.length - 1];
                this.setData({ messages, hasMore: older || !edge ? result.hasMore : this.data.hasMore,
                    anchor: anchor ? "msg-" + anchor.id : "" });
                this.loadRecentImages(added);
            }
            if (this.data.error) this.setData({ error: "" });
            const saved = messages.filter(item => !item.local);
            const last = saved[saved.length - 1];
            if (!this.data.historyMode && !older && last && this.lastRead !== last.id && session.can("chat-messages:read-state")) {
                await http.request(base + "/" + this.id + "/read", { method: "POST", data: { messageId: last.id } });
                this.lastRead = last.id;
                require("../../../../services/notifications").refresh();
            }
        } catch (error) {
            if (!this.disposed && this.visible && historyRevision === this.historyRevision) this.setData({ error: error.message || "读取消息失败" });
        } finally {
            this.fetching = false;
            if (!this.disposed && older) this.setData({ loadingHistory: false });
            if (this.historySearchPending && !this.historySearchTimer) this.searchHistory();
        }
    },
    historyInput(e) {
        const field = e.currentTarget.dataset.field;
        this.setData({ [field]: e.detail.value });
        this.queueHistorySearch(field === "keyword" ? 300 : 0);
    },
    queueHistorySearch(delay = 0) {
        clearTimeout(this.historySearchTimer);
        this.historySearchTimer = null;
        this.historyRevision = (this.historyRevision || 0) + 1;
        this.historySearchPending = true;
        if (delay) {
            this.historySearchTimer = setTimeout(() => {
                this.historySearchTimer = null;
                this.searchHistory();
            }, delay);
        } else this.searchHistory();
    },
    async searchHistory() {
        if (this.fetching || !this.visible || !this.id) return;
        this.historySearchPending = false;
        if (this.data.searchFrom && this.data.searchUntil && this.data.searchFrom > this.data.searchUntil) return this.setData({ error: "开始日期不能晚于结束日期" });
        const filters = [];
        if (this.data.keyword.trim()) filters.push({ field: "body", operator: "contains", values: [this.data.keyword.trim()] });
        if (this.data.searchFrom) filters.push({ field: "createdAt", operator: "gte", values: [new Date(this.data.searchFrom + "T00:00:00").toISOString()] });
        if (this.data.searchUntil) { const end = new Date(this.data.searchUntil + "T00:00:00"); end.setDate(end.getDate() + 1); filters.push({ field: "createdAt", operator: "lt", values: [end.toISOString()] }); }
        this.historyKind = ["", "image", "file", "voice"][Number(this.data.kindIndex)];
        this.historyFilters = filters;
        this.setData({ messages: [], anchor: "", hasMore: false, error: "" });
        await this.load();
    },
    resetHistory() { this.setData({ keyword: "", searchFrom: "", searchUntil: "", kindIndex: 0 }); this.queueHistorySearch(); },
    older() { if (this.data.hasMore && !this.historySearchPending) this.load(true); },
    attachmentPath(id) { return base + "/" + this.id + "/attachments/" + id; },
    localAttachment(attachment) {
        const id = attachment.id;
        if (!this.media.has(id)) {
            this.media.set(id, files.local(this.attachmentPath(id), attachment.fileName, attachment.length).catch(error => {
                this.media.delete(id);
                throw error;
            }));
        }
        return this.media.get(id);
    },
    loadRecentImages(items) {
        this.imageQueue = this.imageQueue || [];
        for (const item of items) {
            if (item.local || item.kind !== "image") continue;
            const key = "file" + item.attachment.id;
            if (this.data.images[key] || this.data.imageStates[key]) continue;
            this.setData({ ["imageStates." + key]: "loading" });
            this.imageQueue.push(item.attachment);
        }
        this.drainImages();
    },
    drainImages() {
        while (this.visible && !this.disposed && (this.imageWorkers || 0) < 3 && this.imageQueue?.length) {
            const attachment = this.imageQueue.shift();
            this.imageWorkers = (this.imageWorkers || 0) + 1;
            this.loadImage(attachment).catch(() => {}).finally(() => {
                this.imageWorkers -= 1;
                this.drainImages();
            });
        }
    },
    async loadImage(attachment, retry = true) {
        const key = "file" + attachment.id;
        if (!this.disposed) this.setData({ ["imageStates." + key]: "loading", ["mediaErrors." + key]: "" });
        try {
            const path = await this.localAttachment(attachment);
            if (!this.disposed) this.setData({ ["images." + key]: path, ["imageStates." + key]: "ready" });
            return path;
        } catch (error) {
            if (retry && this.visible && !this.disposed && (!error.status || error.status >= 500)) return this.loadImage(attachment, false);
            if (!this.disposed) this.setData({ ["imageStates." + key]: "failed", ["mediaErrors." + key]: error.message || "图片下载失败" });
            throw error;
        }
    },
    imageError(e) {
        const item = this.data.messages.find(message => message.id === e.currentTarget.dataset.id);
        if (!item) return;
        if (item.local) {
            this.setData({ messages: this.data.messages.map(message => message.id === item.id ? Object.assign({}, message, { preview: "" }) : message) });
            return;
        }
        // 忽略旧图片组件晚到的错误，防止清掉重试后已经替换的图片。
        const key = "file" + item.attachment.id;
        if (e.currentTarget.dataset.src !== this.data.images[key]) return;
        this.media.delete(item.attachment.id);
        this.setData({ ["images." + key]: "", ["imageStates." + key]: "failed", ["mediaErrors." + key]: "图片显示失败" });
        this.imageRetries = this.imageRetries || new Set();
        if (!this.imageRetries.has(key) && this.visible) {
            this.imageRetries.add(key);
            this.loadImage(item.attachment, false).catch(() => {});
        }
    },
    async attachment(e) {
        const item = this.data.messages.find(message => message.id === e.currentTarget.dataset.id);
        if (!item || !item.attachment) return;
        try {
            if (item.local) {
                if (item.preview) wx.previewImage({ urls: [item.preview] });
                return;
            }
            if (item.kind === "file") return await files.open(this.attachmentPath(item.attachment.id), item.attachment.fileName);
            if (item.kind === "image") {
                const path = await this.loadImage(item.attachment);
                if (this.visible && !this.disposed) wx.previewImage({ urls: [path] });
                return;
            }
            if (this.data.playing === item.id || this.data.voiceLoading === item.id) return this.stopAudio();
            this.stopAudio();
            const revision = this.playRevision;
            this.setData({ voiceLoading: item.id, ["mediaErrors.file" + item.attachment.id]: "" });
            const path = await this.localAttachment(item.attachment);
            if (revision !== this.playRevision || !this.visible || this.disposed) return;
            const audio = this.audio = wx.createInnerAudioContext();
            audio.onPlay(() => {
                if (revision === this.playRevision && !this.disposed) this.setData({ voiceLoading: "", playing: item.id });
            });
            audio.onEnded(() => { if (revision === this.playRevision) this.stopAudio(); });
            audio.onError(failure => {
                if (revision !== this.playRevision) return;
                this.media.delete(item.attachment.id);
                this.stopAudio();
                if (!this.disposed) this.setData({ ["mediaErrors.file" + item.attachment.id]: "语音播放失败" + (failure.errCode ? "（" + failure.errCode + "）" : "") + "，点击重新下载播放" });
            });
            audio.src = path;
            audio.play();
        } catch (error) {
            if (this.data.playing === item.id || this.data.voiceLoading === item.id) this.stopAudio();
            if (!this.disposed) this.setData({ ["mediaErrors.file" + item.attachment.id]: error.message || "打开附件失败，请重试" });
        }
    },
    stopAudio() {
        this.playRevision = (this.playRevision || 0) + 1;
        if (this.audio) {
            const audio = this.audio;
            this.audio = null;
            audio.stop();
            audio.destroy();
        }
        if (!this.disposed && (this.data.playing || this.data.voiceLoading)) this.setData({ playing: "", voiceLoading: "" });
    },
    async send() {
        const body = this.data.body;
        if (!this.data.canSend || this.data.saving || this.data.recording || this.data.startingVoice || this.choosing || !body.trim()) return;
        if (!this.pendingText || this.pendingText.body !== body) this.pendingText = { body, clientRequestId: ui.uuid() };
        this.setData({ saving: true, sendError: "" });
        try {
            await http.request(base + "/" + this.id + "/send", { method: "POST", data: this.pendingText });
            this.pendingText = null;
            if (!this.disposed && this.data.body === body) this.setData({ body: "" });
        } catch (error) {
            if (!this.disposed) this.setData({ sendError: error.message || "发送失败，请重试" });
        } finally {
            if (!this.disposed) this.setData({ saving: false });
        }
        this.load();
    },
    async pickImage(e) {
        if (!this.data.canSend || this.data.saving || this.data.recording || this.data.startingVoice || this.choosing) return;
        if (this.pendingFiles?.length) return;
        const source = e.currentTarget.dataset.source;
        this.choosing = true;
        try {
            const selected = await ui.photosFrom(source, source === "camera" ? 1 : 9);
            if (selected.length && !this.disposed) await this.sendFiles(selected);
        } catch (error) {
            if (!this.disposed) this.setData({ sendError: error.message || "选择图片失败" });
        } finally {
            this.choosing = false;
        }
    },
    async toggleRecord() {
        if (this.data.recording) return recorder.stop();
        if (!this.data.canSend || this.data.saving || this.data.startingVoice || recordingPage || this.choosing) return;
        if (this.pendingFiles?.length) return;
        this.setData({ startingVoice: true, sendError: "" });
        try {
            await new Promise((resolve, reject) => wx.authorize({ scope: "scope.record", success: resolve, fail: reject }));
            if (this.disposed || !this.visible || recordingPage) {
                if (!this.disposed) this.setData({ startingVoice: false });
                return;
            }
            this.stopAudio();
            this.discardRecording = false;
            getRecorder();
            recordingPage = this;
            recorder.start({ duration: 60000, format: "mp3", sampleRate: 16000, numberOfChannels: 1, encodeBitRate: 48000 });
        } catch (_) {
            if (recordingPage === this) recordingPage = null;
            if (!this.disposed) this.setData({ startingVoice: false, sendError: "请在微信设置里允许使用麦克风后重试" });
        }
    },
    recorded(result) {
        if (this.disposed) return;
        this.setData({ recording: false, startingVoice: false });
        if (this.discardRecording || !result.tempFilePath) return;
        if (result.duration < 500) return this.setData({ sendError: "录音太短，请重录" });
        this.sendFiles([{ path: result.tempFilePath, name: "聊天语音-" + Date.now() + ".mp3" }]);
    },
    retryFile() { this.sendFiles(); },
    discardFiles() {
        if (this.data.saving) return;
        this.pendingFiles = [];
        this.setData({ filePending: false, sendError: "", messages: this.data.messages.filter(item => !item.local || item.delivery === "已发送") });
    },
    delivery(pending, delivery) {
        if (this.disposed) return;
        this.setData({ messages: this.data.messages.map(item => item.local && item.clientRequestId === pending.sendKey ? Object.assign({}, item, { delivery }) : item) });
    },
    async sendFiles(selected = []) {
        if (this.disposed || this.data.saving || !session.can("chat-messages:send")) return;
        if (selected.length) {
            // 后端以不带连字符的 GUID 返回幂等键，用同一格式合并本地占位消息。
            this.pendingFiles = selected.map(file => ({ file, uploadKey: ui.uuid(), sendKey: ui.uuid().replace(/-/g, "") }));
            const placeholders = this.pendingFiles.map(pending => {
                const voice = /^聊天语音-/.test(pending.file.name);
                return { id: "local-" + pending.sendKey, clientRequestId: pending.sendKey, local: true, mine: true,
                    kind: voice ? "voice" : "image", preview: voice ? "" : pending.file.path,
                    attachment: { fileName: pending.file.name }, delivery: "等待发送", time: ui.dateTime(new Date().toISOString()) };
            });
            this.setData({ messages: this.data.messages.concat(placeholders), anchor: "msg-" + placeholders[placeholders.length - 1].id });
        }
        const queue = this.pendingFiles;
        if (!queue?.length) return;
        this.setData({ saving: true, sendError: "" });
        try {
            while (queue.length && !this.disposed) {
                const pending = queue[0];
                this.delivery(pending, "正在上传…");
                if (!pending.attachment) pending.attachment = await http.multipart(base + "/" + this.id + "/attachments", { clientRequestId: pending.uploadKey }, [pending.file], "POST", "file");
                if (this.disposed) return;
                if (/^image\//.test(pending.attachment.contentType || "")) {
                    this.media.set(pending.attachment.id, Promise.resolve(pending.file.path));
                    this.setData({ ["images.file" + pending.attachment.id]: pending.file.path });
                }
                this.delivery(pending, "正在发送…");
                await http.request(base + "/" + this.id + "/send", { method: "POST", data: {
                    body: "", attachmentId: pending.attachment.id, clientRequestId: pending.sendKey
                } });
                this.delivery(pending, "已发送");
                queue.shift();
                this.load();
            }
            if (!this.disposed) this.setData({ filePending: false });
        } catch (error) {
            queue.forEach(pending => this.delivery(pending, "未确认发送，请重试"));
            if (!this.disposed) this.setData({ filePending: true, sendError: "剩余 " + queue.length + " 个附件未确认发送。" + (error.message || "") });
        } finally {
            if (!this.disposed) this.setData({ saving: false });
        }
        this.load();
    }
});
