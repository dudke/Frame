<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { init, use, type ECharts } from 'echarts/core'
import { BarChart, LineChart } from 'echarts/charts'
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { ElLoading, ElMessage } from 'element-plus'
import { useRouter } from 'vue-router'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import { request } from '@/api/common/client'
import { selectedOrganizationIds, organizationOptions } from '@/api/common/management-context'
import { language, t } from '@/i18n'
use([BarChart, LineChart, GridComponent, TooltipComponent, LegendComponent, CanvasRenderer])
interface Day { date:string; count:number }
interface Route { path:string; count:number; averageMilliseconds:number; maxMilliseconds:number|string }
interface Snapshot { threshold:number;days:number;sampledAt:string;errors:null|{today:number;pending:number;canAcknowledge:boolean;trend:Day[]};slow:null|{today:number;total:number;rate:number;trend:Day[];routes:Route[]} }
const router=useRouter()
const navigating=ref(false)
// 展示跳转加载状态并防止重复进入日志页面
async function openLogs(path:string,pending=false){
  if(navigating.value)return
  navigating.value=true
  const overlay=ElLoading.service({lock:true,text:t('正在加载')})
  try{await nextTick();await new Promise<void>(resolve=>requestAnimationFrame(()=>resolve()));await router.push({path,query:pending?{status:'pending'}:{}})}
  catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('页面加载失败'))}
  finally{overlay.close();navigating.value=false}
}
const entries=ref<{id:string;name:string;data:Snapshot}[]>([]),loading=ref(false),error=ref('')
const trendElement=ref<HTMLDivElement>()
let trendChart:ECharts|undefined,observer:ResizeObserver|undefined,timer:ReturnType<typeof setInterval>|undefined,abort:AbortController|undefined,disposed=false
const summary=computed(()=>entries.value.reduce((sum,x)=>({errors:sum.errors+(x.data.errors?.today||0),pending:sum.pending+(x.data.errors?.pending||0),slow:sum.slow+(x.data.slow?.today||0),total:sum.total+(x.data.slow?.total||0)}),{errors:0,pending:0,slow:0,total:0}))
const allowed=computed(()=>entries.value.some(x=>x.data.errors || x.data.slow))
const routes=computed(()=>entries.value.flatMap(x=>(x.data.slow?.routes||[]).map(row=>({...row,organizationName:x.name}))).sort((a,b)=>b.count-a.count).slice(0,10))
const days=computed(()=>entries.value[0]?.data.days||7)
const threshold=computed(()=>entries.value[0]?.data.threshold||1000)
// 分组织读取授权日志统计 不合并或暴露无权读取的日志
async function refresh(){
  abort?.abort();const current=new AbortController();abort=current;loading.value=true
  try{
    const ids=[...selectedOrganizationIds.value]
    const results=await Promise.all(ids.map(async id=>({id,name:organizationOptions.value.find(x=>x.id===id)?.name||id,data:await request<Snapshot>('/dashboard/alerts',{headers:{'X-Organization-Id':id},signal:current.signal})})))
    if(disposed || current.signal.aborted)return
    entries.value=results;error.value='';await nextTick();draw()
  }catch(cause){if(!current.signal.aborted && !disposed)error.value=cause instanceof Error?cause.message:t('数据读取失败')}
  finally{if(abort===current)loading.value=false}
}
// 绘制异常与慢接口趋势及调用次数排行
function draw(){
  if(disposed || !allowed.value)return
  const dates=[...new Set(entries.value.flatMap(x=>[...(x.data.errors?.trend||[]),...(x.data.slow?.trend||[])].map(x=>x.date)))].sort()
  const values=(kind:'errors'|'slow')=>dates.map(date=>entries.value.reduce((sum,x)=>sum+(x.data[kind]?.trend.find(x=>x.date===date)?.count||0),0))
  if(trendElement.value){trendChart||=init(trendElement.value);trendChart.setOption({color:['#e45665','#eaa044'],tooltip:{trigger:'axis',renderMode:'richText'},legend:{bottom:0},grid:{left:45,right:20,top:20,bottom:55},xAxis:{type:'category',data:dates.map(x=>x.slice(5))},yAxis:{type:'value',minInterval:1},series:[{name:t('异常告警'),type:'line',smooth:true,areaStyle:{opacity:.1},data:values('errors')},{name:t('慢接口'),type:'bar',barMaxWidth:22,itemStyle:{borderRadius:[4,4,0,0]},data:values('slow')}]},true)}
}
watch(language,()=>draw())
onMounted(()=>{void refresh();observer=new ResizeObserver(()=>{trendChart?.resize()});if(trendElement.value)observer.observe(trendElement.value);timer=setInterval(()=>{if(!document.hidden && !loading.value)void refresh()},30000)})
watch(allowed,async value=>{if(!value){observer?.disconnect();trendChart?.dispose();trendChart=undefined;}else{await nextTick();if(trendElement.value)observer?.observe(trendElement.value);}})
onBeforeUnmount(()=>{disposed=true;abort?.abort();clearInterval(timer);observer?.disconnect();trendChart?.dispose()})
defineExpose({refresh})
</script>
<template>
  <section class="alert-monitor" v-loading="loading">
    <div class="monitor-heading"><div><h3>{{t('异常告警与慢接口监控')}}</h3><p>{{t('复用日志，按权限展示；每30秒刷新，时间按UTC统计')}}</p></div><el-button class="action-refresh" type="info" @click="refresh">{{t('刷新监控')}}</el-button></div>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <template v-if="allowed">
      <el-alert v-if="summary.pending" :title="t('有 {0} 条异常待确认',[summary.pending])" class="pending-alert" role="button" tabindex="0" @click="openLogs('/logs/exception-logs',true)" @keydown.enter="openLogs('/logs/exception-logs',true)" type="error" show-icon :closable="false" />
      <div class="monitor-metrics">
        <button type="button" class="monitor-metric danger" :disabled="!entries.some(entry=>entry.data.errors)||navigating" @click="openLogs('/logs/exception-logs')"><span>{{t('今日异常')}}</span><strong>{{summary.errors}}</strong><small>{{t('待确认')}} {{summary.pending}}</small></button>
        <button type="button" class="monitor-metric amber" :disabled="!entries.some(entry=>entry.data.slow)||navigating" @click="openLogs('/logs/operation-logs')"><span>{{t('今日慢接口')}}</span><strong>{{summary.slow}}</strong><small>{{t('耗时阈值')}} ≥ {{threshold}} ms</small></button>
        <button type="button" class="monitor-metric blue" :disabled="!entries.some(entry=>entry.data.slow)||navigating" @click="openLogs('/logs/operation-logs')"><span>{{t('慢接口占比')}}</span><strong>{{summary.total?(100*summary.slow/summary.total).toFixed(2):'0.00'}}<em>%</em></strong><small>{{t('今日日志请求')}} {{summary.total}}</small></button>
        <div class="monitor-metric"><span>{{t('监控范围')}}</span><strong>{{entries.length}}<em>{{t('组织')}}</em></strong><small>{{t('近 {0} 天趋势',[days])}}</small></div>
      </div>
      <div class="monitor-charts">
        <div class="content-card"><div class="chart-heading"><strong>{{t('异常与慢接口趋势')}}</strong><span>{{t('近 {0} 天',[days])}}</span></div><div ref="trendElement" class="monitor-canvas" /></div>
        <div class="content-card"><div class="chart-heading"><strong>{{t('慢接口排行')}}</strong><span>{{t('按慢调用次数排序')}}</span></div><div class="rank-rows"><button v-for="(row,index) in routes.slice(0,5)" :key="row.organizationName+row.path" type="button" :disabled="navigating" @click="openLogs('/logs/operation-logs')"><span class="rank-index">{{index+1}}</span><div class="rank-content"><span :title="row.path">{{entries.length>1?row.organizationName+' · ':''}}{{row.path}}</span><div class="rank-track"><i :style="{width:(100*row.count/Math.max(1,routes[0]?.count||1))+'%'}" /></div></div><strong>{{row.count}}</strong></button><el-empty v-if="!routes.length" :description="t('暂无数据')" :image-size="60" /></div></div>
      </div>
      

    </template>
    <el-empty v-else-if="!loading && !error" :description="t('当前账号没有日志监控权限')" />
  </section>
</template>
<style scoped>
.monitor-charts{align-items:start}
.alert-monitor{margin-top:16px}.monitor-heading{display:flex;justify-content:space-between;align-items:center;margin-bottom:12px;gap:12px}.monitor-heading h3{margin:0 0 5px;font-size:15px}.monitor-heading p{margin:0;color:var(--text-muted);font-size:12px}.monitor-metrics{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:12px;margin:12px 0}.monitor-metric{border:1px solid var(--border-color,#e3e8ef);border-radius:12px;padding:12px 16px;background:var(--el-bg-color)}.monitor-metric.danger{background:linear-gradient(130deg,rgba(228,86,101,.09),transparent)}.monitor-metric.amber{background:linear-gradient(130deg,rgba(234,160,68,.1),transparent)}.monitor-metric.blue{background:linear-gradient(130deg,rgba(99,135,237,.1),transparent)}.monitor-metric span,.monitor-metric small{display:block;color:var(--text-muted);font-size:12px}.monitor-metric strong{display:block;font-size:24px;margin:5px 0;font-variant-numeric:tabular-nums}.monitor-metric em{font-size:13px;font-style:normal;margin-left:5px}.monitor-charts{display:grid;grid-template-columns:1.15fr 1fr;gap:14px}.monitor-charts>.content-card{padding:16px;min-width:0}.monitor-canvas{height:230px}@media(max-width:1000px){.monitor-metrics{grid-template-columns:repeat(2,minmax(0,1fr))}.monitor-charts{grid-template-columns:1fr}}@media(max-width:560px){.monitor-heading{align-items:flex-start}.monitor-metrics{gap:9px}.monitor-metric{padding:14px}.monitor-metric strong{font-size:24px}}
.pending-alert{cursor:pointer}.chart-heading>a{color:var(--el-color-primary);display:inline-flex;margin-left:auto}
button.monitor-metric{cursor:pointer;text-align:left;font-family:inherit;transition:border-color .2s,transform .2s}button.monitor-metric:hover{border-color:var(--el-color-primary);transform:translateY(-2px)}button.monitor-metric:disabled{cursor:default;transform:none}.rank-rows{min-height:230px;padding-top:6px}.rank-rows>button{display:flex;align-items:center;width:100%;gap:12px;padding:10px 4px;border:0;background:transparent;text-align:left;color:var(--el-text-color-primary);cursor:pointer;border-radius:7px}.rank-rows>button:hover{background:var(--el-fill-color-light)}.rank-index{color:var(--el-text-color-placeholder);width:16px;font-size:12px}.rank-content{min-width:0;flex:1}.rank-content>span{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:12px}.rank-track{height:5px;background:var(--el-fill-color-light);border-radius:4px;margin-top:6px}.rank-track i{height:100%;display:block;background:#6387ed;border-radius:4px}.rank-rows strong{font-size:13px;min-width:25px;text-align:right}
</style>
