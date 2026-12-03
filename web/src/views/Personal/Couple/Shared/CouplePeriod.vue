<script setup lang="ts">
import {computed,ref,onMounted,onBeforeUnmount,watch} from 'vue'
import {ElMessageBox} from 'element-plus'
import {coupleApi,newCoupleContent,type PeriodEntry,type CoupleRecord} from '@/api/Personal/Couple/couple'
import {useAccountWork} from '@/views/Personal/Shared/useAccountWork'
import {createUuid} from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import SpaceMonth from './SpaceMonth.vue'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
import * as dates from './dates'
import {t} from '@/i18n'
const {auth,busy,error,run}=useAccountWork()
const records=ref<PeriodEntry[]>([]),month=ref(dates.today().slice(0,7)),selected=ref(dates.today()),editor=ref(false),editing=ref(''),form=ref(newCoupleContent('period')),detail=ref<CoupleRecord>()
const prediction=computed(()=>dates.forecast(records.value))
const actual=computed(()=>records.value.find(r=>selected.value>=r.date&&selected.value<=(r.endDate||dates.today())))
const expired=computed(()=>!!prediction.value&&dates.day(dates.today())>prediction.value.end)
const phase=computed(()=>actual.value?'已记录经期':prediction.value&&dates.day(selected.value)>=prediction.value.start&&dates.day(selected.value)<=prediction.value.end?expired.value?'原预计经期 · 尚未确认':'预计经期':prediction.value&&!prediction.value.irregular&&!expired.value&&dates.day(selected.value)>=prediction.value.fertileFrom&&dates.day(selected.value)<=prediction.value.fertileUntil?'可能易孕时段':prediction.value?'非预测经期':'暂无足够记录')
const marks=computed(()=>Object.fromEntries(dates.month(month.value).filter(c=>c.date).map(c=>{
 const n=dates.day(c.date),record=records.value.some(r=>c.date>=r.date&&c.date<=(r.endDate||dates.today()))
 const chosen=editor.value&&form.value.date&&c.date>=form.value.date&&c.date<=(form.value.endDate||form.value.date)
 return [c.date,chosen||!editor.value&&record?'actual':!editor.value&&prediction.value&&n>=prediction.value.start&&n<=prediction.value.end?'predicted':'']
})))
async function load(){await run(()=>coupleApi.periodHistory(),value=>{records.value=value;detail.value=undefined})}
function resetDates(){form.value.date='';form.value.endDate=''}
function choose(value:string){if(busy.value)return;selected.value=value;detail.value=undefined;if(!editor.value)return;if(!form.value.date||form.value.endDate){form.value.date=value;form.value.endDate=''}else{form.value.endDate=value<form.value.date?form.value.date:value;form.value.date=value<form.value.date?value:form.value.date}}
async function edit(row?:PeriodEntry){if(!auth.can('couple:'+(row?'update':'create')))return;await run(async()=>row?coupleApi.detail(row.id):null,value=>{
 if(value?.readOnly)return
 editing.value=row?.id||'';form.value={...newCoupleContent('period'),title:'经期记录',cycleLength:records.value[0]?.cycleLength||28,reminder:true,aheadDays:[2,0],...(value?{...value.content,revision:value.revision}:{}),clientRequestId:createUuid()};editor.value=true
 if(form.value.date){month.value=form.value.date.slice(0,7);selected.value=form.value.date}
})}
async function save(){if(!form.value.date||!form.value.endDate){error.value=t('请依次选择开始与结束日期，同一天可点击两次');return}if(!Number.isFinite(dates.day(form.value.date))||!Number.isFinite(dates.day(form.value.endDate))||form.value.date>form.value.endDate||form.value.endDate>dates.today()){error.value=t('请选择有效日期，结束日期不能早于开始日期或晚于今天');return}if(!Number.isInteger(form.value.cycleLength)||Number(form.value.cycleLength)<15||Number(form.value.cycleLength)>60){error.value=t('通常周期请输入 15–60 天');return}
 if(!auth.can('couple:'+(editing.value?'update':'create')))return
 const value=await run(()=>coupleApi.save('period',form.value,editing.value||undefined),()=>{editor.value=false});if(value)await load()
}
async function remove(){const row=actual.value;if(!row||!auth.can('couple:delete'))return;try{await ElMessageBox.confirm(t('删除这次经期记录？预测将按剩余记录重新计算。'),t('删除确认'))}catch{return}const done=await run(async()=>{await coupleApi.remove({id:row.id,revision:row.revision} as CoupleRecord);return true});if(done)await load()}
let detailVersion=0
async function view(){const id=actual.value?.id;if(!id)return;const version=++detailVersion;await run(()=>coupleApi.detail(id),value=>{if(version===detailVersion&&actual.value?.id===id)detail.value=value})}
onBeforeUnmount(()=>detailVersion++)
watch(()=>auth.profile?.user.id,()=>{detailVersion++;records.value=[];detail.value=undefined;editor.value=false;form.value=newCoupleContent('period');void load()})
onMounted(load)
</script>
<template><section class="space-health"><header class="health-header"><div><h1>{{t('生理周期')}}</h1><p>{{t('记录每一次变化，照顾彼此的日常')}}</p></div><RefreshButton :loading="busy" @click="load"/></header><el-alert v-if="error" :title="error" type="error" :closable="false"/>
<div class="health-grid"><div><SpaceMonth v-model:month="month" :selected="selected" :marks="marks" :future-disabled="editor" @select="choose"/><p class="health-muted">● {{t('已记录经期')}}　◌ {{t('预计经期')}}</p><p class="health-muted">{{t('按共享空间最近十二次记录计算。预测受周期变化影响，不能判断排卵、怀孕或作为避孕方法。')}}</p></div><div>
<el-dialog v-model="editor" :title="t(editing?'编辑记录':'新增记录')" width="min(850px,94vw)" :close-on-click-modal="!busy" :show-close="!busy" :close-on-press-escape="!busy"><el-alert v-if="error" :title="error" type="error" :closable="false"/><div class="health-grid"><SpaceMonth v-model:month="month" :selected="selected" :marks="marks" future-disabled @select="choose"/><div><div class="health-note">{{form.date||t('开始日期')}} — {{form.endDate||t('结束日期')}}<el-button text :disabled="busy" @click="resetDates"><AppIcon name="reset" :size="16"/>{{t('重选')}}</el-button></div><el-form label-width="100px" class="health-form" :disabled="busy"><el-form-item :label="t('通常周期')"><el-input-number v-model="form.cycleLength" :min="15" :max="60"/> {{t('天')}}</el-form-item><el-form-item :label="t('经量')"><DictionarySelect v-model="form.flow" type="couple_flow"/></el-form-item><el-form-item :label="t('疼痛程度')"><el-input-number v-model="form.pain" :min="0" :max="10"/></el-form-item><el-form-item :label="t('心情')"><DictionarySelect v-model="form.mood" type="couple_mood"/></el-form-item><el-form-item :label="t('提醒')"><el-switch v-model="form.reminder"/></el-form-item><el-form-item :label="t('备注')"><el-input v-model="form.notes" type="textarea" :rows="3" maxlength="4000"/></el-form-item></el-form><div class="health-actions"><el-button :disabled="busy" @click="editor=false"><AppIcon name="close" :size="16"/>{{t('取消')}}</el-button><el-button type="success" :loading="busy" @click="save"><AppIcon name="check" :size="16"/>{{t('保存')}}</el-button></div></div></div></el-dialog>
<section class="health-card"><h2>{{selected}} · {{t(phase)}}</h2><p v-if="prediction">{{t('预计下一次')}} {{prediction.startDate}} — {{prediction.endDate}}</p><p v-if="phase==='可能易孕时段'" class="health-muted">{{t('若排卵发生在预测范围内，这段时间受孕机会可能较高；这不是个人概率或避孕依据。')}}</p><p v-if="prediction?.irregular" class="health-muted">{{t('周期有变化，预测仅供记录参考')}}</p><div v-if="actual"><p>{{actual.date}} — {{actual.endDate||t('尚未结束')}}</p><el-button type="primary" plain :disabled="busy" @click="view"><AppIcon name="search" :size="16"/>{{t('查看详情')}}</el-button><CoupleEntryDetail v-if="detail" :record="detail" readonly/><div class="health-actions"><el-button v-if="auth.can('couple:update')" type="warning" plain :disabled="busy" @click="edit(actual)"><AppIcon name="edit" :size="16"/>{{t('编辑')}}</el-button><el-button v-if="auth.can('couple:delete')" type="danger" plain :disabled="busy" @click="remove"><AppIcon name="delete" :size="16"/>{{t('删除')}}</el-button></div></div><el-button v-if="auth.can('couple:create')" type="success" :disabled="busy" @click="edit()"><AppIcon name="plus" :size="16"/>{{t('记录经期')}}</el-button></section>
</div></div></section></template>
<style src="./health.css"/>
