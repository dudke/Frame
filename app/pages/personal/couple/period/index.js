const http = require('../../../../services/request');
const session = require('../../../../services/session');
const ui = require('../../../../services/ui');
const dates = require('../../../../services/couple-dates');
const deviceTimeZone = require('../../../../services/couple-timezone');
const base = '/personal/couple';
Page({
    data: { month: dates.today().slice(0, 7), today: dates.today(), selected: dates.today(), weekdays: ['日','一','二','三','四','五','六'], cells: [], records: [], forecast: null, error: '', loading: false, saving: false, editor: false, canCreate: false, canUpdate: false, canDelete: false, visibilityNames: ['仅自己', '仅分享日期', '分享详细记录'], visibilityIndex: 0, form: {}, start: '', end: '', phase: '', chance: '', selectedRecord: null },
    onLoad(o) {
        this.options = o;
        const today = dates.today();
        this.setData({ today, month: today.slice(0, 7), selected: today, editor: o.mode === 'editor', canCreate: session.can('couple:create'), canUpdate: session.can('couple:update'), canDelete: session.can('couple:delete') });
        this.renderCalendar();
    },
    onShow() { if (session.guard('couple:read') && !this.data.saving) this.load(); },
    onUnload() { this.disposed = true; },
    async load() {
        if (this.data.loading) return;
        this.setData({ loading: true, error: '' });
        try {
            const records = await http.request(base + '/period-history');
            if (this.disposed) return;
            this.setData({ records, forecast: dates.forecast(records) });
            if (this.data.editor && !this.initialized) {
                const id = this.options.id;
                let form = { title: '经期记录', date: '', endDate: '', cycleLength: records[0]?.cycleLength || 28, visibility: 'detail', flow: 'medium', pain: 0, mood: '', notes: '', reminder: true, aheadDays: [2, 0], reminderTime: '09:00', timeZone: deviceTimeZone(), remindBoth: false, source: 'app', revision: 0 };
                if (id) {
                    const detail = await http.request(base + '/records/' + encodeURIComponent(id));
                    if (detail.readOnly || detail.kind !== 'period') throw new Error('这条记录不能修改');
                    form = Object.assign(form, detail.content, { revision: detail.revision });
                }
                form.cycleLength = Number(form.cycleLength) >= 15 && Number(form.cycleLength) <= 60 ? Number(form.cycleLength) : 28;
                if (this.disposed) return;
                this.setData({ form, visibilityIndex: Math.max(0, ['none','dates','detail'].indexOf(form.visibility)), start: form.date, end: form.endDate, month: (form.date || this.data.today).slice(0, 7), selected: form.date || this.data.today });
                this.initialized = true;
            }
            if (this.options.id && !this.data.editor && !this.openedNotice) {
                const detail = await http.request(base + '/records/' + encodeURIComponent(this.options.id));
                if (detail.kind !== 'period') throw new Error('记录类型不匹配');
                if (this.disposed) return;
                this.setData({ month: detail.content.date.slice(0, 7), selected: detail.content.date, detail });
                this.openedNotice = true;
            }
            this.renderCalendar();
        } catch (e) { if (!this.disposed) this.setData({ error: e.message || '加载失败' }); }
        finally { if (!this.disposed) this.setData({ loading: false }); }
    },
    renderCalendar() {
        const { records, forecast: prediction, editor, start, end, selected } = this.data;
        const cells = dates.month(this.data.month).map(cell => {
            const n = dates.day(cell.date), actual = records.find(r => cell.date && cell.date >= r.date && cell.date <= (r.endDate || dates.today()));
            const chosen = editor && cell.date && start && cell.date >= start && cell.date <= (end || start);
            const predicted = !editor && prediction && n >= prediction.start && n <= prediction.end;
            return Object.assign(cell, { style: chosen || !editor && actual ? 'actual' : predicted ? 'predicted' : '', selected: cell.date === selected, today: cell.date === dates.today(), disabled: editor && cell.date > dates.today() });
        });
        const actual = records.find(r => selected >= r.date && selected <= (r.endDate || dates.today()));
        const n = dates.day(selected), pastPrediction = prediction && dates.day(dates.today()) > prediction.end;
        let phase = '暂无足够记录', chance = '无法仅凭日期判断个人怀孕概率，也不存在可保证避孕的安全期。';
        if (actual) phase = '已记录经期';
        else if (prediction && n >= prediction.start && n <= prediction.end) phase = pastPrediction ? '原预计经期 · 尚未确认' : '预计经期';
        else if (prediction && !prediction.irregular && n >= prediction.fertileFrom && n <= prediction.fertileUntil && !pastPrediction) { phase = '可能易孕时段'; chance = '若排卵发生在预测范围内，这段时间受孕机会可能较高；这不是个人概率或避孕依据。'; }
        else if (prediction) phase = '非预测经期';
        this.setData({ cells, phase, chance, selectedRecord: actual || null, predictionExpired: pastPrediction });
    },
    async detail() {
        const id=this.data.selectedRecord?.id; if(!id)return;
        try { const detail=await http.request(base+'/records/'+id); if(!this.disposed && this.data.selectedRecord?.id===id)this.setData({detail}); } catch(e){this.setData({error:e.message});}
    },
    month(e) { this.setData({ month: dates.shiftMonth(this.data.month, Number(e.currentTarget.dataset.step)) }); this.renderCalendar(); },
    chooseMonth(e) { this.setData({ month: e.detail.value.slice(0, 7) }); this.renderCalendar(); },
    day(e) {
        const value = e.currentTarget.dataset.date;
        if (!value || this.data.saving) return;
        this.setData({ selected: value, detail:null });
        if (this.data.editor) {
            if (value > dates.today()) return this.setData({ error: '实际经期不能选择未来日期' });
            if (!this.data.start || this.data.end) this.setData({ start: value, end: '', error: '' });
            else this.setData({ start: value < this.data.start ? value : this.data.start, end: value < this.data.start ? this.data.start : value, error: '' });
        }
        this.renderCalendar();
    },
    input(e) { this.setData({ ['form.' + e.currentTarget.dataset.field]: e.detail.value }); },
    visibility(e) { const i = Number(e.detail.value); this.setData({ visibilityIndex: i, 'form.visibility': ['none','dates','detail'][i] }); },
    reminder(e) { this.setData({ 'form.reminder': e.detail.value }); },
    edit(e) { const id = e.currentTarget.dataset.id || ''; wx.navigateTo({ url: '/pages/personal/couple/period/index?mode=editor' + (id ? '&id=' + encodeURIComponent(id) : '') }); },
    reset() { if (!this.data.saving) { this.setData({ start: '', end: '' }); this.renderCalendar(); } },
    back() { if (!this.data.saving) wx.navigateBack(); },
    async remove() {
        const row = this.data.selectedRecord;
        if (!row || this.data.saving || !session.can('couple:delete') || !await ui.confirm('删除这次经期记录？预测将按剩余记录重新计算。')) return;
        this.setData({ saving: true, error: '' });
        try { await http.request(base + '/records/' + row.id + '?revision=' + row.revision, { method: 'DELETE' }); await this.load(); }
        catch(e) { if (!this.disposed) this.setData({ error: e.message }); }
        finally { if (!this.disposed) this.setData({ saving: false }); }
    },
    async save() {
        if (this.data.saving || !this.initialized || !session.can('couple:' + (this.options.id ? 'update' : 'create'))) return;
        const { start, end } = this.data, cycle = Number(this.data.form.cycleLength);
        if (!start || !end) return this.setData({ error: '请在日历上依次选择开始与结束日期（同一天可点击两次）' });
        if (!Number.isInteger(cycle) || cycle < 15 || cycle > 60) return this.setData({ error: '通常周期请输入 15–60 天' });
        const data = Object.assign({}, this.data.form, { date: start, endDate: end, cycleLength: cycle, source: 'app', timeZone: deviceTimeZone(), visibility: 'detail' });
        const fingerprint = JSON.stringify(data);
        if (!this.pending || this.pending.fingerprint !== fingerprint) this.pending = { fingerprint, data: Object.assign({}, data, { clientRequestId: ui.uuid() }) };
        this.setData({ saving: true, error: '' });
        try {
            await http.request(base + '/records/period' + (this.options.id ? '/' + this.options.id : ''), { method: this.options.id ? 'PUT' : 'POST', data: this.pending.data });
            wx.showToast({ title: '已保存' }); wx.navigateBack();
        } catch (e) { if (!this.disposed) this.setData({ error: e.message }); }
        finally { if (!this.disposed) this.setData({ saving: false }); }
    }
});
