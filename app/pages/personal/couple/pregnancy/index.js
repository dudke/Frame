const http = require('../../../../services/request');
const config = require('../../../../config');
const session = require('../../../../services/session');
const ui = require('../../../../services/ui');
const dates = require('../../../../services/couple-dates');
const guide = require('../../../../services/pregnancy-guide');
const {selectTips} = require('../../../../services/pregnancy-tips');
const deviceTimeZone = require('../../../../services/couple-timezone');
const base = '/personal/couple';
Page({
    data: { error: '', loading: false, saving: false, profile: null, weeks: [], week: 1, guide: guide.guide(1), editor: false, setup: false, form: {}, detail: null, today: dates.today(), canCreate: false, canUpdate: false, canDelete: false, pickerWeeks: Array.from({length:42}, (_,i) => '孕 ' + (i+1) + ' 周') },
    onLoad(o) {
        this.options = o;
        if (!session.guard('couple:read')) return;
        const editor = o.mode === 'editor';
        this.preferenceKey = 'frame.couple.pregnancy.' + getApp().globalData.profile.user.id;
        const preference = editor ? {} : wx.getStorageSync(this.preferenceKey) || {};
        const week = Number(editor ? o.week : preference.week);
        this.selectedWeek = Number.isInteger(week) && week >= 1 && week <= 42;
        const tips = editor ? [] : selectTips(this.selectedWeek ? week : 1, preference.tipIds || []);
        if (!editor) wx.setStorageSync(this.preferenceKey, { ...preference, tipIds: tips.map(item=>item.id) });
        this.setData({ editor, setup: o.setup === 'yes', week: this.selectedWeek ? week : 1, tips, canCreate: session.can('couple:create'), canUpdate: session.can('couple:update'), canDelete: session.can('couple:delete') });
        this.updateWeek();
    },
    onShow() { if(session.guard('couple:read')) this.load(); },
    onUnload() { this.disposed=true; },
    async load() {
        if(this.data.loading) return;
        this.setData({loading:true,error:''});
        try {
            const result=await http.request(base+'/pregnancy-overview');
            if(this.disposed) return;
            this.setData({profile:result.profile,weeks:result.weeks});
            if(this.data.editor && !this.initialized) {
                const profile=result.profile, start=profile?.content.date || dates.today();
                let form={title:this.data.setup?'我们的孕期':'孕 '+this.data.week+' 周记录',date:start,endDate:profile?.content.endDate || dates.date(dates.day(start)+280),pregnancyWeek:this.data.setup?0:this.data.week,pregnancyId:this.data.setup?'':profile?.id || '',notes:'',visibility:'shared',source:'app',revision:0,reminder:false,remindBoth:false};
                if(this.options.id) {
                    const detail=await http.request(base+'/records/'+encodeURIComponent(this.options.id));
                    if(detail.kind!=='pregnancy' || detail.readOnly) throw new Error('无法编辑这条孕期记录');
                    form=Object.assign(form,detail.content,{revision:detail.revision});
                }
                if(!this.data.setup && !profile) throw new Error('请先建立孕期档案');
                if(this.disposed) return;
                this.setData({form}); this.initialized=true;
            }
            if(!this.data.editor && result.profile) {
                const days=dates.day(dates.today())-(dates.day(result.profile.content.endDate)-280);
                this.setData({gestation:Math.floor(days/7)+' 周 + '+((days%7+7)%7)+' 天', remaining:dates.day(result.profile.content.endDate)-dates.day(dates.today()),week:this.selectedWeek ? this.data.week : Math.max(1,Math.min(42,Math.floor(days/7))),outsideRange:days<0 || days>=301});
            }
            this.updateWeek();
            this.rememberWeek();
            if (this.options.id && !this.data.editor && !this.openedNotice) {
                const detail = await http.request(base + '/records/' + encodeURIComponent(this.options.id));
                if (detail.kind !== 'pregnancy') throw new Error('记录类型不匹配');
                if (this.disposed) return;
                if (detail.content.pregnancyWeek) this.selectWeek(detail.content.pregnancyWeek);
                this.setData({ detail }); this.openedNotice = true;
            }
        } catch(e) { if(!this.disposed) this.setData({error:e.message || '读取失败'}); }
        finally { if(!this.disposed) this.setData({loading:false}); }
    },
    updateWeek() {
        const assetBaseUrl = (config.assetBaseUrl || http.apiBaseUrl().replace(/\/api$/, '')).replace(/\/+$/, '');
        const nextGuide = guide.guide(this.data.week, assetBaseUrl);
        this.setData({tips:selectTips(this.data.week,(this.data.tips || []).map(item=>item.id)),guide:nextGuide,selectedEntry:this.data.weeks.find(x=>x.pregnancyWeek===this.data.week)||null,detail:null});
    },
    imageError(e) {
        const url = e.currentTarget.dataset.url;
        if (url === this.data.guide.image) this.setData({ failedImage: url });
    },
    rememberWeek() {
        if (!this.data.editor && this.preferenceKey) wx.setStorageSync(this.preferenceKey, { week: this.data.week, tipIds: (this.data.tips || []).map(item=>item.id) });
    },
    selectWeek(week) {
        this.selectedWeek = true;
        this.setData({ week });
        this.updateWeek();
        this.rememberWeek();
    },
    step(e) { this.selectWeek(Math.max(1, Math.min(42, this.data.week + Number(e.currentTarget.dataset.step)))); },
    pickWeek(e) { this.selectWeek(Number(e.detail.value) + 1); },
    input(e) {
        const field=e.currentTarget.dataset.field,value=e.detail.value;
        this.setData({['form.'+field]:value});
        if(field==='date' && !this.options.id) this.setData({'form.endDate':dates.date(dates.day(value)+280)});
    },
    edit(e) {
        if(this.data.profile?.readOnly) return;
        const setup=e.currentTarget.dataset.setup==='yes', entry=setup?this.data.profile:this.data.selectedEntry;
        if(!session.can('couple:'+(entry?'update':'create'))) return;
        wx.navigateTo({url:'/pages/personal/couple/pregnancy/index?mode=editor&setup='+(setup?'yes':'no')+'&week='+this.data.week+(entry?'&id='+encodeURIComponent(entry.id):'')});
    },
    async detail() {
        if(!this.data.selectedEntry) return;
        const id=this.data.selectedEntry.id;
        try { const result=await http.request(base+'/records/'+id);if(!this.disposed && this.data.selectedEntry?.id===id)this.setData({detail:result}); }
        catch(e){if(!this.disposed)this.setData({error:e.message});}
    },
    back() { if(!this.data.saving)wx.navigateBack(); },
    async save() {
        if(this.data.saving || !this.initialized || !session.can('couple:'+(this.options.id?'update':'create')))return;
        if(!this.data.form.title.trim())return this.setData({error:'请填写标题'});
        const data=Object.assign({},this.data.form,{source:'app',timeZone:deviceTimeZone(),visibility:'shared'}),fingerprint=JSON.stringify(data);
        if(!this.pending || this.pending.fingerprint!==fingerprint)this.pending={fingerprint,data:Object.assign({},data,{clientRequestId:ui.uuid()})};
        this.setData({saving:true,error:''});
        try {await http.request(base+'/records/pregnancy'+(this.options.id?'/'+this.options.id:''),{method:this.options.id?'PUT':'POST',data:this.pending.data});wx.showToast({title:'已保存'});wx.navigateBack();}
        catch(e){if(!this.disposed)this.setData({error:e.message});}finally{if(!this.disposed)this.setData({saving:false});}
    },
    async remove() {
        const row=this.data.selectedEntry;
        if(!row || this.data.saving || !session.can('couple:delete') || !await ui.confirm('删除这周的记录？'))return;
        this.setData({saving:true,error:''});
        try {await http.request(base+'/records/'+row.id+'?revision='+row.revision,{method:'DELETE'});await this.load();}
        catch(e){if(!this.disposed)this.setData({error:e.message});}finally{if(!this.disposed)this.setData({saving:false});}
    }
});
