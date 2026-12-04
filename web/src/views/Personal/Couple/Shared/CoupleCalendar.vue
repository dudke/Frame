<!-- 月历总览汇总已授权记录 点击日期在右侧查看当天事项 -->
<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { t } from '@/i18n'
import { coupleApi, type CalendarEvent, type CoupleRecord } from '@/api/Personal/Couple/couple'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import { matchesLocalFields, queryField } from '@/components/Common/Resource/resource'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
import { useCoupleDictionaries } from './dictionaries'
const month=ref(new Date()),selected=computed(()=>date(month.value)),events=ref<CalendarEvent[]>([]),error=ref(''),loading=ref(false)
const {label:dictionaryLabel,error:dictionaryError}=useCoupleDictionaries()
let generation=0,loadedMonth=''
// 日历按本地纯日期处理 不转换全天记录的日期
function date(value:Date){return`${value.getFullYear()}-${String(value.getMonth()+1).padStart(2,'0')}-${String(value.getDate()).padStart(2,'0')}`}
function onDay(day:string){return events.value.filter(item=>item.date<=day&&(item.endDate||item.date)>=day)}
const config:Module={resource:'couple-calendar',title:'当天事项',description:'',group:'个人空间',readonly:true,fields:[],columns:[{key:'title',label:'标题',width:200},{key:'kind',label:'类型',width:110},{key:'date',label:'开始日期',width:125},{key:'endDate',label:'结束日期',width:125},{key:'location',label:'地点',width:160}]}
const queryFields = [queryField('title', '标题'), queryField('location', '地点')]
const state=useResourceList(config,{detailFromServer:true,can:action=>action==='read', beforeReload:load,
  format:(value,column)=>column.key==='kind'?dictionaryLabel('kind',String(value)):undefined,
  requests:{fields: async () => queryFields, page: async (query) => {
    const rows = onDay(selected.value).map(item => ({ ...item.record, title: item.record.content.title, kind: item.record.kind, date: item.date, endDate: item.endDate, location: item.record.content.location }))
      .filter(row => matchesLocalFields(row, query.filters || [], queryFields))
    const start = (query.page - 1) * query.pageSize
    return { items: rows.slice(start, start + query.pageSize), total: rows.length, page: query.page, pageSize: query.pageSize }
  },get:async id=>await coupleApi.detail(id) as unknown as Row}})
// 只有切月才重新请求 选日复用当月授权数据 空月份也不重复加载
async function load(){
  const version=++generation
  const value=month.value
  const from=date(new Date(value.getFullYear(),value.getMonth(),1))
  const until=date(new Date(value.getFullYear(),value.getMonth()+1,0))
  loading.value=true
  error.value=''
  try {
    const result=await coupleApi.calendar(from,until)
    if(version!==generation)return
    events.value=result
    loadedMonth=from.slice(0,7)
    state.page.value=1
  } catch(e) {
    if(version===generation)error.value=String(e)
  } finally {
    if(version===generation)loading.value=false
  }
}
watch(selected, day=>{
  if(loadedMonth===day.slice(0,7))state.search()
  else void state.saved()
})
onBeforeUnmount(()=>{generation++})
</script>
<template>
  <ResourceList :state="state" class="couple-calendar-list">
    <template #aside>
      <section class="calendar-panel" v-loading="loading">
        <div class="calendar-intro"><div><strong>{{t('月历总览')}}</strong><p>{{t('汇总纪念日 生日和共同日程 点击日期查看当天事项')}}</p></div></div>
        <el-alert v-if="error||dictionaryError" :title="error||dictionaryError" type="error" :closable="false"/>
        <el-calendar v-model="month"><template #date-cell="{data}"><div class="calendar-cell" :class="{'has-events':onDay(data.day).length}"><span>{{data.day.slice(-2)}}</span><small v-for="item in onDay(data.day).slice(0,2)" :key="item.record.id">{{item.record.content.title}}</small><small v-if="onDay(data.day).length>2">+{{onDay(data.day).length-2}}</small></div></template></el-calendar>
        <div class="calendar-legend"><i/>{{t('日期下方显示当天事项 点击后在右侧查看详情')}}</div>
      </section>
    </template>
    <template #context><div class="day-heading"><div><span>{{t('当天事项')}}</span><strong>{{selected}}</strong></div><small>{{t('共 {0} 条',[state.total.value])}}</small></div></template>
    <template #detail-dialog><el-dialog v-model="state.detailVisible.value" :title="(state.detailRecord.value as unknown as CoupleRecord)?.content?.title" width="760px"><CoupleEntryDetail v-if="state.detailRecord.value" :record="state.detailRecord.value as unknown as CoupleRecord"/></el-dialog></template>
  </ResourceList>
</template>
<style scoped>
.couple-calendar-list{flex:1;display:flex;flex-direction:column;min-height:0;gap:18px}.calendar-intro{display:flex;align-items:center;justify-content:space-between;gap:20px;padding:0 2px}.calendar-intro strong{font-size:15px;font-weight:600}.calendar-intro p{font-size:12px;margin:7px 0 0;color:var(--el-text-color-secondary)}.couple-calendar-list :deep(.resource-body.with-tree){display:grid;grid-template-columns:minmax(480px,1.1fr) minmax(420px,1fr);gap:20px;flex:1;min-height:0}.calendar-panel{border:1px solid var(--el-border-color-light);border-radius:16px;padding:12px;background:var(--el-bg-color);overflow:auto;min-height:0}.calendar-panel :deep(.el-calendar__header){padding:12px 10px 20px}.calendar-panel :deep(.el-calendar__body){padding:8px}.calendar-panel :deep(.el-calendar-table .el-calendar-day){height:68px;padding:7px}.calendar-panel :deep(.el-calendar-table td){border-color:var(--el-border-color-lighter)}.calendar-cell{height:100%;overflow:hidden;border-radius:7px}.calendar-cell>span{font-size:12px}.calendar-cell small{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;color:var(--el-color-primary);font-size:10px;padding:2px 0}.calendar-legend{display:flex;align-items:center;gap:8px;color:var(--el-text-color-secondary);font-size:11px;padding:16px 10px}.calendar-legend i{width:6px;height:6px;border-radius:50%;background:var(--el-color-primary)}.day-heading{display:flex;align-items:center;justify-content:space-between;margin:2px 0 18px}.day-heading>div{display:grid;gap:8px}.day-heading span{font-size:12px;color:var(--el-text-color-secondary)}.day-heading strong{font-size:20px;font-weight:550}.day-heading small{color:var(--el-text-color-secondary);font-size:11px}.couple-calendar-list :deep(.resource-table-card){display:flex;flex-direction:column;overflow:hidden;min-height:0;border-radius:16px}.couple-calendar-list :deep(.virtual-table){flex:1;min-height:260px}.couple-calendar-list :deep(.table-footer){flex-shrink:0;margin-top:auto}
@media(max-width:1100px){.couple-calendar-list :deep(.resource-body.with-tree){grid-template-columns:minmax(0,1fr);overflow:auto}.calendar-panel{min-height:400px}.couple-calendar-list :deep(.resource-table-card){min-height:350px}}
@media(max-width:600px){.calendar-intro{align-items:flex-start;gap:10px}.calendar-panel{padding:6px}.calendar-panel :deep(.el-calendar__header){flex-wrap:wrap;gap:12px}.calendar-panel :deep(.el-calendar-table .el-calendar-day){padding:4px}}
</style>
