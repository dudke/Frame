<script setup lang="ts">
import { ref, watch } from 'vue'
import { t } from '@/i18n'
import { coupleApi, type CalendarEvent, type CoupleRecord } from '@/api/Personal/couple'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import type { Module } from '@/components/common/resource/resource'
import type { Row } from '@/api/common/admin'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
const month=ref(new Date()),selected=ref(''),events=ref<CalendarEvent[]>([]),error=ref(''),loading=ref(false)
let generation=0
// 日历日期只按本地日历格式化 不把全天日期转成 UTC 时间戳
function date(value:Date){return`${value.getFullYear()}-${String(value.getMonth()+1).padStart(2,'0')}-${String(value.getDate()).padStart(2,'0')}`}
function onDay(day:string){return events.value.filter(item=>item.date<=day&&(item.endDate||item.date)>=day)}
const config:Module={resource:'couple',title:'共同日历',description:'',group:'个人空间',readonly:true,fields:[],columns:[{key:'title',label:'标题',width:230},{key:'kind',label:'类型',width:120},{key:'date',label:'开始日期',width:140},{key:'endDate',label:'结束日期',width:140},{key:'location',label:'地点',width:180}]}
// 日程列表与月视图读取同一批后端授权数据
const state=useResourceList(config,{detailFromServer:true,can:action=>action==='read',requests:{fields:async()=>[],page:async q=>{const rows=onDay(selected.value);return{items:rows.slice((q.page-1)*q.pageSize,q.page*q.pageSize).map(item=>({...item.record,title:item.record.content.title,kind:t(item.record.kind),date:item.date,endDate:item.endDate,location:item.record.content.location})) as unknown as Row[],total:rows.length,page:q.page,pageSize:q.pageSize}},get:async id=>await coupleApi.detail(id) as unknown as Row}})
// 切月时撤销旧结果 日期点击只更新当天列表
async function load(){const version=++generation;loading.value=true;error.value='';try{const value=month.value,from=date(new Date(value.getFullYear(),value.getMonth(),1)),until=date(new Date(value.getFullYear(),value.getMonth()+1,0));const result=await coupleApi.calendar(from,until);if(version!==generation)return;events.value=result;selected.value=date(value);await state.reset()}catch(e){if(version===generation)error.value=String(e)}finally{if(version===generation)loading.value=false}}
watch(()=>date(month.value),()=>{const key=date(month.value).slice(0,7);if(events.value.length&&selected.value.slice(0,7)===key){selected.value=date(month.value);void state.reset()}else void load()},{immediate:true})
</script>
<template><ResourceList :state="state"><template #context>
  <el-alert v-if="error" :title="error" type="error" :closable="false"/><el-calendar v-model="month" v-loading="loading"><template #date-cell="{data}"><div class="calendar-cell" @click="selected=data.day;state.reset()"><span>{{data.day.slice(-2)}}</span><small v-for="item in onDay(data.day).slice(0,2)" :key="item.record.id">{{item.record.content.title}}</small><small v-if="onDay(data.day).length>2">+{{onDay(data.day).length-2}}</small></div></template></el-calendar><p>{{t('当天日程')}} · {{selected}}</p>
</template><template #detail-dialog><el-dialog v-model="state.detailVisible.value" :title="(state.detailRecord.value as unknown as CoupleRecord)?.content?.title" width="min(760px,94vw)"><CoupleEntryDetail v-if="state.detailRecord.value" :record="state.detailRecord.value as unknown as CoupleRecord"/></el-dialog></template></ResourceList></template>
<style scoped>.calendar-cell{height:100%;overflow:hidden}.calendar-cell small{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;color:var(--el-color-primary)}:deep(.el-calendar-table .el-calendar-day){height:94px}@media(max-width:600px){:deep(.el-calendar-table .el-calendar-day){height:72px;padding:4px}.calendar-cell small{font-size:10px}}</style>
