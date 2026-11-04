<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { init, use, type ECharts } from 'echarts/core'
import { LineChart } from 'echarts/charts'
import { GridComponent, LegendComponent, TooltipComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { language, t } from '@/i18n'
import type { DashboardClient } from '@/api/Common/admin'
use([LineChart, GridComponent, LegendComponent, TooltipComponent, CanvasRenderer])
type OnlinePoint = { at: string; count: number | null }
const props = defineProps<{ clients: DashboardClient[]; onlineTrend: OnlinePoint[]; onlineClients: { clientType: string; trend: OnlinePoint[] }[] }>()
const trendElement = ref<HTMLDivElement>()
let chart: ECharts | undefined
let observer: ResizeObserver | undefined
let disposed = false
const kinds = ['web', 'mini-program'] as const
const color = (kind: string) => kind === 'web' ? '#5479e8' : '#24a18a'
const name = (kind: string) => t(kind === 'web' ? 'Web 网页' : '微信小程序')
const dates = computed(() => [...new Set(props.clients.flatMap(client => client.trend.map(day => day.date)))])
const number = (value: number) => value.toLocaleString(language.value, { maximumFractionDigits: 0 })
const traffic = (bytes: number | string) => Math.round(Number(bytes) / 1048576)
const summaries = computed(() => kinds.map(kind => {
  const client = props.clients.find(item => item.clientType === kind)
  return { kind, name: name(kind), failureRate: client && Number(client.requests) > 0 ? number(Number(client.failures) / Number(client.requests) * 100) + '%' : '—', requests: client ? number(Number(client.requests)) : '—', incoming: client ? number(traffic(client.receivedBytes)) : '—', outgoing: client ? number(traffic(client.sentBytes)) : '—' }
}))
async function render() {
  await nextTick()
  if (disposed || !trendElement.value) return
  chart ||= init(trendElement.value)
  // 三组独立坐标共用画布 小时在线与日累计不混用尺度 零值保留可见标记
  const grid = [0, 1, 2].map(index => ({ left: (index * 33.33 + 1) + '%', width: '30%', top: 24, bottom: 30, containLabel: true }))
  chart.setOption({
    animation: false,
    tooltip: { trigger: 'axis', renderMode: 'richText', valueFormatter: (value: unknown) => value == null ? t('尚无采样') : number(Number(value)) },
    legend: { show: false },
    grid,
    xAxis: [
      { type: 'category', gridIndex: 0, boundaryGap: false, data: props.onlineTrend.map(point => new Date(point.at).toLocaleTimeString(language.value, { hour: '2-digit', minute: '2-digit', hour12: false })), axisLabel: { hideOverlap: true, fontSize: 10 }, axisTick: { show: false } },
      ...[1, 2].map(gridIndex => ({ type: 'category', gridIndex, boundaryGap: false, data: dates.value, axisLabel: { hideOverlap: true, fontSize: 10, formatter: (value: string) => value.length === 10 ? value.slice(5) : value }, axisTick: { show: false } })),
    ],
    yAxis: [t('人'), t('次'), 'MB'].map((unit, index) => ({ type: 'value', gridIndex: index, name: unit, min: 0, minInterval: 1, splitLine: { lineStyle: { type: 'dashed', color: 'rgba(130,148,170,.16)' } }, axisLabel: { fontSize: 10 } })),
    series: [
      { name: t('当前在线人数'), type: 'line', xAxisIndex: 0, yAxisIndex: 0, step: 'end', showSymbol: false, connectNulls: false, itemStyle: { color: '#e6a23c' }, lineStyle: { width: 2 }, data: props.onlineTrend.map(point => point.count) },
      ...kinds.flatMap(kind => {
        const client = props.clients.find(item => item.clientType === kind)
        const online = new Map((props.onlineClients.find(item => item.clientType === kind)?.trend || []).map(point => [Math.floor(Date.parse(point.at) / 3600000), point.count]))
        const daily = new Map((client?.trend || []).map(day => [day.date, day]))
        return [
          { name: name(kind) + ' · ' + t('在线人数'), type: 'line', xAxisIndex: 0, yAxisIndex: 0, step: 'end', showSymbol: false, connectNulls: false, itemStyle: { color: color(kind) }, lineStyle: { width: 1.5, type: 'dashed' }, data: props.onlineTrend.map(point => online.get(Math.floor(Date.parse(point.at) / 3600000)) ?? null) },
          { name: name(kind) + ' · ' + t('请求次数'), type: 'line', xAxisIndex: 1, yAxisIndex: 1, showSymbol: true, symbol: kind === 'web' ? 'circle' : 'diamond', symbolSize: kind === 'web' ? 7 : 5, clip: false, itemStyle: { color: color(kind) }, lineStyle: { width: 2, type: kind === 'web' ? 'solid' : 'dashed' }, data: dates.value.map(date => {
            const day = daily.get(date)
            return day ? Number(day.requests) : null
          }) },
          ...(['receivedBytes', 'sentBytes'] as const).map(field => ({ name: name(kind) + ' · ' + t(field === 'receivedBytes' ? '入站流量' : '出站流量') + ' (MB)', type: 'line', xAxisIndex: 2, yAxisIndex: 2, showSymbol: true, symbol: field === 'receivedBytes' ? 'circle' : 'diamond', symbolSize: field === 'receivedBytes' ? 7 : 5, clip: false, itemStyle: { color: color(kind) }, lineStyle: { width: 2, type: field === 'receivedBytes' ? 'solid' : 'dashed' }, data: dates.value.map(date => {
            const day = daily.get(date)
            return day ? traffic(day[field]) : null
          }) })),
        ]
      }),
    ],
  }, { notMerge: true })
  if (!observer) { observer = new ResizeObserver(() => { chart?.resize(); void render() }); observer.observe(trendElement.value) }
}
watch([() => props.clients, () => props.onlineTrend, () => props.onlineClients, language], render, { deep: true })
onMounted(render)
onBeforeUnmount(() => { disposed = true; observer?.disconnect(); chart?.dispose() })
</script>
<template>
  <section class="client-activity">
    <div class="activity-head"><strong>{{ t('在线与客户端分析') }}</strong><div class="client-legend"><span v-for="kind in kinds" :key="kind"><i :style="{ background: color(kind) }" />{{ name(kind) }}</span><span><i class="total" />{{ t('总在线') }}</span></div></div>
    <div class="plots-scroll"><div class="plots-body"><div class="plot-headings">
      <div><h3>{{ t('在线人数') }}</h3><small>{{ t('最近24小时 · 每小时采样') }}</small><p v-if="!onlineTrend.some(point => point.count !== null)">{{ t('尚无采样') }}</p></div>
      <div><h3>{{ t('接口请求趋势') }}</h3><small>{{ t('当前组织 · 按 UTC 日期累计') }}</small><p><span v-for="item in summaries" :key="item.kind" :style="{ color: color(item.kind) }">{{ item.name }} {{ item.requests }} {{ t('次') }} · {{ t('请求失败率') }} {{ item.failureRate }}</span></p></div>
      <div><h3>{{ t('进出流量（MB）') }}</h3><small>{{ t('实线入站 · 虚线出站 · UTC 日累计') }}</small><p><span v-for="item in summaries" :key="item.kind" :style="{ color: color(item.kind) }">{{ item.name }} ↓ {{ item.incoming }} · ↑ {{ item.outgoing }}</span></p></div>
    </div>
    <div ref="trendElement" class="client-chart" /></div></div>
    <p class="client-note">{{ t('零值显示在基线，缺失采样留空；入站为服务器读取的请求正文，出站为服务器写出的响应正文') }}<span v-if="!clients.length"> · {{ t('客户端统计尚未返回') }}</span></p>
  </section>
</template>
<style scoped>
.client-activity { padding: 14px 16px 8px; min-width: 0; }
.activity-head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 8px; font-size: 14px; }
.client-legend { display: flex; flex-wrap: wrap; gap: 12px; font-size: 11px; color: var(--el-text-color-secondary); }
.client-legend span { display: inline-flex; align-items: center; gap: 5px; }
.client-legend i { width: 7px; height: 7px; border-radius: 50%; }
.client-legend i.total { background: #e6a23c; }
.plot-headings { display: grid; grid-template-columns: repeat(3,minmax(0,1fr)); gap: 14px; margin-top: 14px; }
h3 { font-size: 13px; margin: 0 0 3px; }
small,.client-note { color: var(--el-text-color-secondary); font-size: 10px; line-height: 1.6; }
.plot-headings p { display: flex; flex-wrap: wrap; gap: 3px 10px; font-size: 11px; margin: 5px 0 0; font-variant-numeric: tabular-nums; }
.client-chart { height: 170px; }
.client-note { margin: 4px 0 0; }
.plots-scroll { overflow-x: auto; }
.plots-body { min-width: 650px; }
</style>
