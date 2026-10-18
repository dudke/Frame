<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { init, use, type ECharts } from 'echarts/core'
import { BarChart, LineChart } from 'echarts/charts'
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { request } from '@/api/client'
import { selectedOrganizationIds, organizationOptions } from '@/api/management-context'
import { language, t } from '@/i18n'
use([BarChart, LineChart, GridComponent, TooltipComponent, LegendComponent, CanvasRenderer])
interface Day { date:string; count:number }
interface Alert { id:string; path:string; httpMethod:string; exceptionType:string; summary:string; traceId:string; createdAt:string; acknowledgedAt:string|null }
interface Route { path:string; count:number; averageMilliseconds:number; maxMilliseconds:number|string }
interface Snapshot { threshold:number;days:number;sampledAt:string;errors:null|{today:number;pending:number;canAcknowledge:boolean;trend:Day[];recent:Alert[]};slow:null|{today:number;total:number;rate:number;trend:Day[];routes:Route[]} }
const entries=ref<{id:string;name:string;data:Snapshot}[]>([]),loading=ref(false),error=ref('')
const trendElement=ref<HTMLDivElement>(),rankElement=ref<HTMLDivElement>()
let trendChart:ECharts|undefined,rankChart:ECharts|undefined,observer:ResizeObserver|undefined,timer:ReturnType<typeof setInterval>|undefined,abort:AbortController|undefined,disposed=false
const summary=computed(()=>entries.value.reduce((sum,x)=>({errors:sum.errors+(x.data.errors?.today||0),pending:sum.pending+(x.data.errors?.pending||0),slow:sum.slow+(x.data.slow?.today||0),total:sum.total+(x.data.slow?.total||0)}),{errors:0,pending:0,slow:0,total:0}))
const allowed=computed(()=>entries.value.some(x=>x.data.errors || x.data.slow))
const recent=computed(()=>entries.value.flatMap(x=>(x.data.errors?.recent||[]).map(row=>({...row,organizationId:x.id,organizationName:x.name,canAcknowledge:!!x.data.errors?.canAcknowledge}))).sort((a,b)=>b.createdAt.localeCompare(a.createdAt)).slice(0,10))
const routes=computed(()=>entries.value.flatMap(x=>(x.data.slow?.routes||[]).map(row=>({...row,organizationName:x.name}))).sort((a,b)=>b.count-a.count).slice(0,10))
const days=computed(()=>entries.value[0]?.data.days||7)
const threshold=computed(()=>entries.value[0]?.data.threshold||1000)
/**
 * 分组织读取授权日志统计 不合并或暴露无权读取的日志
 * @returns 读取完成任务
 */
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
/**
 * 绘制异常与慢接口趋势及调用次数排行
 * @returns 无返回值
 */
function draw(){
  if(disposed || !allowed.value)return
  const dates=[...new Set(entries.value.flatMap(x=>[...(x.data.errors?.trend||[]),...(x.data.slow?.trend||[])].map(x=>x.date)))].sort()
  const values=(kind:'errors'|'slow')=>dates.map(date=>entries.value.reduce((sum,x)=>sum+(x.data[kind]?.trend.find(x=>x.date===date)?.count||0),0))
  if(trendElement.value){trendChart||=init(trendElement.value);trendChart.setOption({color:['#e45665','#eaa044'],tooltip:{trigger:'axis',renderMode:'richText'},legend:{bottom:0},grid:{left:45,right:20,top:20,bottom:55},xAxis:{type:'category',data:dates.map(x=>x.slice(5))},yAxis:{type:'value',minInterval:1},series:[{name:t('异常告警'),type:'line',smooth:true,areaStyle:{opacity:.1},data:values('errors')},{name:t('慢接口'),type:'bar',barMaxWidth:22,itemStyle:{borderRadius:[4,4,0,0]},data:values('slow')}]},true)}
  if(rankElement.value){rankChart||=init(rankElement.value);const rows=routes.value.slice(0,6).reverse();rankChart.setOption({color:['#6387ed'],tooltip:{trigger:'axis',renderMode:'richText'},grid:{left:160,right:35,top:20,bottom:35},xAxis:{type:'value',minInterval:1},yAxis:{type:'category',data:rows.map(x=>(entries.value.length>1?x.organizationName+' · ':'')+x.path),axisLabel:{width:145,overflow:'truncate'}},series:[{name:t('慢调用次数'),type:'bar',barMaxWidth:20,label:{show:true,position:'right'},itemStyle:{borderRadius:[0,5,5,0]},data:rows.map(x=>x.count)}]},true)}
}
/**
 * 确认选定组织的异常 并刷新剩余告警
 * @param row 异常记录
 * @returns 确认完成任务
 */
async function acknowledge(row:typeof recent.value[number]){try{await request('/dashboard/alerts/'+row.id+'/acknowledge',{method:'POST',headers:{'X-Organization-Id':row.organizationId}});await refresh()}catch(cause){error.value=cause instanceof Error?cause.message:t('操作失败')}}
watch(language,()=>draw())
onMounted(()=>{void refresh();observer=new ResizeObserver(()=>{trendChart?.resize();rankChart?.resize()});if(trendElement.value)observer.observe(trendElement.value);if(rankElement.value)observer.observe(rankElement.value);timer=setInterval(()=>{if(!document.hidden && !loading.value)void refresh()},30000)})
watch(allowed,async value=>{if(!value){observer?.disconnect();trendChart?.dispose();rankChart?.dispose();trendChart=undefined;rankChart=undefined}else{await nextTick();if(trendElement.value)observer?.observe(trendElement.value);if(rankElement.value)observer?.observe(rankElement.value)}})
onBeforeUnmount(()=>{disposed=true;abort?.abort();clearInterval(timer);observer?.disconnect();trendChart?.dispose();rankChart?.dispose()})
defineExpose({refresh})
</script>
<template>
  <section class="alert-monitor" v-loading="loading">
    <div class="monitor-heading"><div><h3>{{t('异常告警与慢接口监控')}}</h3><p>{{t('复用日志，按权限展示；每30秒刷新，时间按UTC统计')}}</p></div><el-button type="info" @click="refresh">{{t('刷新监控')}}</el-button></div>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <template v-if="allowed">
      <el-alert v-if="summary.pending" :title="t('有 {0} 条异常待确认',[summary.pending])" type="error" show-icon :closable="false" />
      <div class="monitor-metrics">
        <div class="monitor-metric danger"><span>{{t('今日异常')}}</span><strong>{{summary.errors}}</strong><small>{{t('待确认')}} {{summary.pending}}</small></div>
        <div class="monitor-metric amber"><span>{{t('今日慢接口')}}</span><strong>{{summary.slow}}</strong><small>{{t('耗时阈值')}} ≥ {{threshold}} ms</small></div>
        <div class="monitor-metric blue"><span>{{t('慢接口占比')}}</span><strong>{{summary.total?(100*summary.slow/summary.total).toFixed(2):'0.00'}}<em>%</em></strong><small>{{t('今日日志请求')}} {{summary.total}}</small></div>
        <div class="monitor-metric"><span>{{t('监控范围')}}</span><strong>{{entries.length}}<em>{{t('组织')}}</em></strong><small>{{t('近 {0} 天趋势',[days])}}</small></div>
      </div>
      <div class="monitor-charts">
        <div class="content-card"><div class="chart-heading"><strong>{{t('异常与慢接口趋势')}}</strong><span>{{t('近 {0} 天',[days])}}</span></div><div ref="trendElement" class="monitor-canvas" /><details class="monitor-disclosure"><summary>{{t('慢接口明细')}} · {{routes.length}}</summary><router-link to="/system/operation-logs">{{t('查看完整日志')}}</router-link>
        <el-table :data="routes" border max-height="320" style="width:100%"><el-table-column v-if="entries.length>1" prop="organizationName" :label="t('所属组织')" min-width="130" align="center"/><el-table-column prop="path" :label="t('接口路径')" min-width="220"/><el-table-column prop="count" :label="t('慢调用次数')" width="130" align="center"/><el-table-column :label="t('平均耗时')" width="150" align="center"><template #default="{row}">{{Number(row.averageMilliseconds).toFixed(1)}} ms</template></el-table-column><el-table-column :label="t('最大耗时')" width="150" align="center"><template #default="{row}">{{row.maxMilliseconds}} ms</template></el-table-column></el-table>
</details></div>
        <div class="content-card"><div class="chart-heading"><strong>{{t('慢接口排行')}}</strong><span>{{t('按慢调用次数排序')}}</span></div><div ref="rankElement" class="monitor-canvas" /></div>
      </div>
      <details class="content-card monitor-details monitor-disclosure"><summary>{{t('最近异常')}} · {{recent.length}}</summary><router-link to="/system/exception-logs">{{t('查看完整日志')}}</router-link>
        <el-table :data="recent" border max-height="320" style="width:100%">
          <el-table-column v-if="entries.length>1" prop="organizationName" :label="t('所属组织')" min-width="130" align="center" />
          <el-table-column :label="t('时间')" width="175" align="center"><template #default="{row}">{{new Date(row.createdAt).toLocaleString(language,{hour12:false})}}</template></el-table-column>
          <el-table-column prop="path" :label="t('接口路径')" min-width="180" show-overflow-tooltip />
          <el-table-column prop="exceptionType" :label="t('异常类型')" min-width="170" show-overflow-tooltip />
          <el-table-column prop="traceId" :label="t('链路标识')" min-width="210" show-overflow-tooltip />
          <el-table-column :label="t('状态')" width="110" align="center"><template #default="{row}">{{t(row.acknowledgedAt?'已确认':'待确认')}}</template></el-table-column>
          <el-table-column :label="t('操作')" width="100" align="center"><template #default="{row}"><el-button v-if="row.canAcknowledge && !row.acknowledgedAt" link type="primary" :disabled="loading" @click="acknowledge(row)">{{t('确认告警')}}</el-button></template></el-table-column>
        </el-table>
      </details>

    </template>
    <el-empty v-else-if="!loading && !error" :description="t('当前账号没有日志监控权限')" />
  </section>
</template>
<style scoped>
.monitor-disclosure summary{cursor:pointer;padding:12px 0;font-weight:600;color:var(--el-text-color-primary)}.monitor-disclosure>a{display:inline-block;margin:0 0 12px;color:var(--el-color-primary);font-size:12px;text-decoration:none}.monitor-charts{align-items:start}.monitor-disclosure .el-table{margin-top:4px}
.alert-monitor{margin-top:20px}.monitor-heading{display:flex;justify-content:space-between;align-items:center;margin-bottom:14px;gap:16px}.monitor-heading h3{margin:0 0 6px}.monitor-heading p{margin:0;color:var(--text-muted);font-size:12px}.monitor-metrics{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:14px;margin:16px 0}.monitor-metric{border:1px solid var(--border-color,#e3e8ef);border-radius:12px;padding:18px 20px;background:var(--el-bg-color)}.monitor-metric.danger{background:linear-gradient(130deg,rgba(228,86,101,.09),transparent)}.monitor-metric.amber{background:linear-gradient(130deg,rgba(234,160,68,.1),transparent)}.monitor-metric.blue{background:linear-gradient(130deg,rgba(99,135,237,.1),transparent)}.monitor-metric span,.monitor-metric small{display:block;color:var(--text-muted);font-size:12px}.monitor-metric strong{display:block;font-size:30px;margin:9px 0;font-variant-numeric:tabular-nums}.monitor-metric em{font-size:13px;font-style:normal;margin-left:5px}.monitor-charts{display:grid;grid-template-columns:1.15fr 1fr;gap:16px}.monitor-charts>.content-card{padding:18px;min-width:0}.monitor-canvas{height:280px}.monitor-details{padding:18px;margin-top:16px;min-width:0}.monitor-details .chart-heading{margin-bottom:14px}.monitor-details a{color:var(--el-color-primary);font-size:12px;text-decoration:none}@media(max-width:1000px){.monitor-metrics{grid-template-columns:repeat(2,minmax(0,1fr))}.monitor-charts{grid-template-columns:1fr}}@media(max-width:560px){.monitor-heading{align-items:flex-start}.monitor-metrics{gap:9px}.monitor-metric{padding:14px}.monitor-metric strong{font-size:25px}}
</style>
