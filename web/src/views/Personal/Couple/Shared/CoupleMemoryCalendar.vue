<script setup lang="ts">
import {computed,ref,watch,onBeforeUnmount} from 'vue'
import {coupleApi,type MemoryDay,type CoupleRecord} from '@/api/Personal/Couple/couple'
import {useAuthStore} from '@/stores/auth'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import SpaceMonth from './SpaceMonth.vue'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
import * as dates from './dates'
import {t} from '@/i18n'
const auth=useAuthStore(),month=ref(dates.today().slice(0,7)),selected=ref(dates.today()),items=ref<MemoryDay[]>([]),detail=ref<CoupleRecord>(),loading=ref(false),error=ref('')
let generation=0,detailGeneration=0
const selectedItems=computed(()=>items.value.filter(row=>row.date<=selected.value&&row.endDate>=selected.value))
const marks=computed(()=>Object.fromEntries(dates.month(month.value).filter(c=>c.date).map(c=>{const rows=items.value.filter(row=>row.date<=c.date&&row.endDate>=c.date),mine=rows.some(row=>row.mine),partner=rows.some(row=>!row.mine);return[c.date,mine&&partner?'both':mine?'mine':partner?'partner':'']})))
async function load(){const version=++generation;detailGeneration++;detail.value=undefined;items.value=[];loading.value=true;error.value='';const days=dates.month(month.value).filter(c=>c.date);try{let cursor='';const seen=new Set<string>(),all:MemoryDay[]=[];do{const result=await coupleApi.memoryCalendar(days[0]!.date,days[days.length-1]!.date,cursor);if(version!==generation)return;all.push(...result.items);cursor=result.nextCursor||'';if(cursor&&seen.has(cursor))throw new Error('日历分页异常，请重新加载');seen.add(cursor)}while(cursor);items.value=all}catch(e){if(version===generation)error.value=String(e)}finally{if(version===generation)loading.value=false}}
function choose(value:string){selected.value=value;detailGeneration++;detail.value=undefined}
async function view(row:MemoryDay){const version=++detailGeneration;try{const value=await coupleApi.detail(row.id);if(version===detailGeneration)detail.value=value}catch(e){if(version===detailGeneration)error.value=String(e)}}
watch(month,value=>{choose(value===dates.today().slice(0,7)?dates.today():value+'-01');void load()})
watch(()=>auth.profile?.user.id,()=>{generation++;detailGeneration++;items.value=[];detail.value=undefined;void load()})
onBeforeUnmount(()=>{generation++;detailGeneration++})
void load()
</script>
<template><section class="space-health"><header class="health-header"><div><h1>{{t('回忆册')}}</h1><p>{{t('把一起经历的日子，留在日历里')}}</p></div><RefreshButton :loading="loading" @click="load"/></header><el-alert v-if="error" :title="error" type="error" :closable="false"/><div class="health-grid"><div><SpaceMonth v-model:month="month" :selected="selected" :marks="marks" @select="choose"/><p class="health-muted">● {{t('绿色：我的记录')}}　● {{t('粉色：对象记录')}}</p></div><section class="health-card"><h2>{{selected}}</h2><el-empty v-if="!selectedItems.length" :description="t(loading?'正在加载…':'这一天还没有记录')"/><button v-for="(row,index) in selectedItems" :key="row.id+row.occasion+index" class="memory-row" @click="view(row)"><AppIcon :name="'couple-'+row.kind" :size="24"/><span><strong>{{row.title}}</strong><small>{{row.occasion}} · {{t(row.mine?'我':'对象')}}</small></span><AppIcon name="chevron" :size="16"/></button><CoupleEntryDetail v-if="detail" :key="detail.id" :record="detail" readonly/></section></div></section></template>
<style src="./health.css"/>
<style scoped>.memory-row{display:flex;align-items:center;gap:14px;padding:16px 0;width:100%;border:0;border-bottom:1px solid #edf1ee;background:none;text-align:left;cursor:pointer;color:var(--el-text-color-primary)}.memory-row span{display:grid;gap:7px;flex:1}.memory-row small{color:#8c9990}.memory-row strong{overflow-wrap:anywhere}</style>
