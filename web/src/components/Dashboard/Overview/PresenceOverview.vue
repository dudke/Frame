<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { init, use, type ECharts } from 'echarts/core'
import { LineChart } from 'echarts/charts'
import { GridComponent, TooltipComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { request } from '@/api/common/client'
import { organizationOptions, selectedOrganizationIds } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'
import { language, t } from '@/i18n'
import { formatOnlineDuration } from '@/components/common/format/online-duration'

use([LineChart, GridComponent, TooltipComponent, CanvasRenderer])
interface Point { at: string; count: number | null; userIds: string[] }
interface Snapshot { sampledAt: string; count: number; sessions: number; trend: Point[]; userIds: string[]; longestOnlineSeconds: number|string }
const auth = useAuthStore()
const entries = ref<{ organization: string; data: Snapshot }[]>([])
const error = ref(''), loading = ref(false), table = ref(false), sampledAt = ref('')
const chartElement = ref<HTMLDivElement>()
let chart: ECharts | undefined, observer: ResizeObserver | undefined, timer: ReturnType<typeof setInterval> | undefined
let abort: AbortController | undefined, disposed = false, version = 0
const onlineCount = computed(() => new Set(entries.value.flatMap(entry=>entry.data.userIds)).size)
const trend = computed(() => {
  const buckets = new Map<number, { at: string; users: Set<string>; observed: boolean; sources: Set<number> }>()
  for (const [source, entry] of entries.value.entries()) for (const point of entry.data.trend) {
    const key = Math.floor(new Date(point.at).getTime() / 3600000)
    const row = buckets.get(key) || { at: point.at, users: new Set<string>(), observed: true, sources: new Set<number>() }
    row.sources.add(source)
    row.observed &&= point.count !== null
    for (const id of point.userIds) row.users.add(id)
    buckets.set(key, row)
  }
  return [...buckets.entries()].sort((a, b) => a[0] - b[0]).map(([, row]) => ({ at: row.at, count: row.observed && row.sources.size === entries.value.length ? row.users.size : null }))
})
const peak = computed(() => Math.max(onlineCount.value, ...trend.value.map(point => point.count || 0)))
const sessions = computed(() => entries.value.reduce((sum, entry) => sum + entry.data.sessions, 0))
const longestOnline = computed(() => Math.max(0, ...entries.value.map(entry => Number(entry.data.longestOnlineSeconds))))
const live = computed(() => !!sampledAt.value && !error.value)
// 按当前语言格式化时间
function time(value: string | null) { return value ? new Date(value).toLocaleTimeString(language.value, { hour12: false }) : '—' }

// 读取每个已授权组织并按账号去重 旧请求不能覆盖新组织范围
async function refresh() {
  const currentVersion = ++version
  abort?.abort()
  const controller = new AbortController()
  abort = controller
  loading.value = true
  try {
    const ids = selectedOrganizationIds.value.length ? [...selectedOrganizationIds.value] : [auth.profile?.organizationId].filter((id): id is string => !!id)
    if (!ids.length) { entries.value = []; sampledAt.value = ''; return }
    const results = await Promise.all(ids.map(async id => ({
      organization: organizationOptions.value.find(row => row.id === id)?.name || id,
      data: await request<Snapshot>('/dashboard/presence', { headers: { 'X-Organization-Id': id }, signal: controller.signal }),
    })))
    if (disposed || currentVersion !== version) return
    entries.value = results
    sampledAt.value = results[0]?.data.sampledAt || ''
    error.value = ''
    await nextTick()
    draw()
  } catch (cause) {
    if (disposed || currentVersion !== version || controller.signal.aborted) return
    error.value = cause instanceof Error ? cause.message : t('在线状态读取失败')
  } finally { if (currentVersion === version) loading.value = false }
}
// 根据当前数据更新图表
function draw() {
  if (!chartElement.value || disposed) return
  chart ||= init(chartElement.value)
  chart.setOption({
    color: ['#17a88c'],
    tooltip: { trigger: 'axis', renderMode: 'richText', valueFormatter: (value: unknown) => value == null ? t('尚无采样') : String(value) },
    grid: { left: 38, right: 18, top: 24, bottom: 30 },
    xAxis: { type: 'category', boundaryGap: false, data: trend.value.map(point => new Date(point.at).toLocaleTimeString(language.value,{hour:'2-digit',minute:'2-digit',hour12:false})), axisTick: { show: false }, axisLine: { show: false }, axisLabel: { color: '#8795a7', fontSize: 11, hideOverlap: true } },
    yAxis: { type: 'value', min: 0, minInterval: 1, axisLabel: { color: '#8795a7' }, splitLine: { lineStyle: { color: 'rgba(130,148,170,.14)', type: 'dashed' } } },
    series: [{ name: t('当前在线人数'), type: 'line', step: 'end', showSymbol: false, connectNulls: false, lineStyle: { width: 2.5 }, areaStyle: { color: 'rgba(23,168,140,.12)' }, data: trend.value.map(point => point.count) }],
  }, true)
}
watch([language, table], async () => { await nextTick(); draw(); chart?.resize() })
onMounted(() => {
  void refresh()
  observer = new ResizeObserver(() => chart?.resize())
  if (chartElement.value) observer.observe(chartElement.value)
  timer = setInterval(() => { if (!document.hidden && !loading.value) void refresh() }, 5000)
})
onBeforeUnmount(() => { disposed = true; version++; abort?.abort(); clearInterval(timer); observer?.disconnect(); chart?.dispose() })
defineExpose({ refresh })
</script>

<template>
  <section class="presence-panel">
    <div class="presence-overview">
      <div class="presence-eyebrow"><span class="live-dot" :class="{ paused: !live }" />{{ t(live ? '实时在线' : '等待连接数据') }}</div>
      <div class="presence-count">{{ sampledAt ? onlineCount : '—' }}<span>{{ t('人') }}</span></div>
      <h3>{{ t('当前在线人数') }}</h3>
      <p>{{ t('按账号去重，多标签页不重复计数') }}</p>
      <div class="presence-stats">
        <div><strong>{{ sampledAt ? peak : '—' }}</strong><span>{{ t('近24小时采样峰值') }}</span></div>
        <div><strong>{{ sampledAt ? sessions : '—' }}</strong><span>{{ t('在线会话') }}</span></div>
        <div><strong class="duration-value">{{ sampledAt ? formatOnlineDuration(longestOnline) : '—' }}</strong><span>{{ t('最长连续在线') }}</span></div>
      </div>
      <router-link v-if="auth.can('login-logs:read')" to="/logs/login-logs">{{ t('查看上线记录') }} →</router-link>
    </div>
    <div class="presence-chart-panel">
      <header>
        <div><h3>{{ t('在线人数实时趋势') }}</h3><p>{{ t('最近24小时 · 每小时采样') }}</p></div>
        <div class="presence-actions"><el-button size="small" text @click="table = !table">{{ t(table ? '查看趋势图' : '查看趋势表') }}</el-button><el-button class="action-refresh" size="small" text :loading="loading" @click="refresh">{{ t('刷新') }}</el-button></div>
      </header>
      <el-alert v-if="error" :title="error" type="warning" :closable="false" show-icon />
      <div v-show="!table" ref="chartElement" class="presence-canvas" role="img" :aria-label="t('在线人数实时趋势')" />
      <el-table v-if="table" :data="[...trend].reverse()" border height="230" style="width:100%">
        <el-table-column :label="t('采样时间')" align="center"><template #default="{ row }">{{ time(row.at) }}</template></el-table-column>
        <el-table-column :label="t('在线人数')" align="center"><template #default="{ row }">{{ row.count ?? t('尚无采样') }}</template></el-table-column>
      </el-table>
      <footer><span>{{ t('最近更新') }} {{ time(sampledAt) }}</span><span>{{ t('断线有重连宽限，未采样区间留空') }}</span></footer>
    </div>

  </section>
</template>

<style scoped>
.presence-panel{box-shadow:0 8px 30px #23395808}
.presence-panel .presence-overview{position:relative;background:radial-gradient(ellipse at 0 100%,#6b82ef10,transparent 70%),linear-gradient(135deg,color-mix(in srgb,#17a88c 10%,var(--el-bg-color)),var(--el-bg-color))}
.presence-panel .presence-count{font-size:56px;font-weight:650;color:#159d88;letter-spacing:-2px;margin-top:18px}
.presence-panel .presence-eyebrow{color:#159d88;font-weight:600;letter-spacing:.5px}
.presence-panel .live-dot{box-shadow:0 0 0 4px #40a88618}
.presence-panel .live-dot.paused{box-shadow:none}
.presence-panel .presence-stats{padding-top:18px;margin-top:18px}
.presence-panel .presence-stats strong{color:var(--el-text-color-primary)}
.presence-panel .presence-chart-panel{background:radial-gradient(ellipse at 100% 0,#17a88c05,transparent 60%),var(--el-bg-color)}

.presence-panel{display:grid;grid-template-columns:minmax(290px,.85fr) minmax(0,1.55fr);border:1px solid var(--el-border-color-lighter);border-radius:18px;background:var(--el-bg-color);overflow:hidden;margin-bottom:20px}
.presence-overview{padding:20px 22px;border-right:1px solid var(--el-border-color-lighter)}.presence-eyebrow{display:flex;align-items:center;gap:8px;color:var(--el-text-color-secondary);font-size:12px}.live-dot{width:7px;height:7px;border-radius:50%;background:#40a886}.live-dot.paused{background:#9aa6b5}.presence-count{font-size:42px;line-height:1.15;font-weight:600;font-variant-numeric:tabular-nums;margin:15px 0 5px;color:var(--el-text-color-primary)}.presence-count>span{font-size:13px;margin-left:10px;color:var(--el-text-color-secondary);font-weight:400}
 h3{margin:0;font-size:14px}.presence-overview>p{font-size:11px;color:var(--el-text-color-secondary);line-height:1.7;margin:7px 0 16px}.presence-stats{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;border-top:1px solid var(--el-border-color-lighter);padding-top:15px}.presence-stats strong{display:block;font-size:20px;line-height:1.7;font-weight:600;font-variant-numeric:tabular-nums}.presence-stats .duration-value{font-size:15px;line-height:34px;white-space:nowrap}.presence-stats span{font-size:10px;color:var(--el-text-color-secondary)}.presence-overview>a{display:inline-block;color:var(--el-color-primary);text-decoration:none;font-size:11px;margin-top:16px}
.presence-chart-panel{padding:20px 22px 14px;min-width:0}.presence-chart-panel header{display:flex;justify-content:space-between;gap:12px;align-items:center}.presence-chart-panel header p{font-size:11px;color:var(--el-text-color-secondary);margin:6px 0 0}.presence-actions{display:flex;flex-shrink:0}.presence-canvas{height:215px;width:100%}.presence-chart-panel footer{display:flex;justify-content:space-between;gap:10px;flex-wrap:wrap;color:var(--el-text-color-secondary);font-size:10px}

@media(max-width:850px){.presence-panel{grid-template-columns:1fr}.presence-overview{border-right:0;border-bottom:1px solid var(--el-border-color-lighter);padding:18px}.presence-stats{max-width:410px}.presence-chart-panel{padding:18px 16px}.presence-chart-panel header{flex-wrap:wrap}}
</style>
