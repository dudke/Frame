<!-- 页面路由 /
后端目录 api/Domains/Dashboard
数据表 sys_notification log_request_daily auth_presence_connection
实体 UserNotification RequestDaily PresenceConnection
-->
<!-- 工作台统计、趋势及服务器监控页面。 -->
<script setup lang="ts">
import { language, t } from '@/i18n'

// 图表按需加载 ECharts 模块 展示当前组织的接口访问和登录统计
import { computed, onMounted, onBeforeUnmount, ref, nextTick, watch } from 'vue'
import { use } from 'echarts/core'
import { init, type ECharts } from 'echarts/core'
import { BarChart, LineChart } from 'echarts/charts'
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { adminApi, type DashboardData } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import SystemMonitor from '@/views/Dashboard/Shared/SystemMonitor.vue'
import InfrastructureOverview from '@/views/Dashboard/Shared/InfrastructureOverview.vue'
import AlertMonitor from '@/views/Dashboard/Shared/AlertMonitor.vue'
import RecentMenus from '@/views/Dashboard/Shared/RecentMenus.vue'
import PresenceOverview from '@/views/Dashboard/Shared/PresenceOverview.vue'
import TodoOverview from './Shared/TodoOverview.vue'
import VisibleSection from './Shared/VisibleSection.vue'
import { appearance } from '@/stores/appearance'
const todos = ref<InstanceType<typeof TodoOverview>>()
const recentMenus = ref<InstanceType<typeof RecentMenus>>()
const presence = ref<InstanceType<typeof PresenceOverview>>()
const sampledAt = ref('')
let refreshVersion = 0
const infrastructure = ref<InstanceType<typeof InfrastructureOverview>>()
const alerts = ref<InstanceType<typeof AlertMonitor>>()
const system = ref<InstanceType<typeof SystemMonitor>>()
use([BarChart, LineChart, GridComponent, TooltipComponent, LegendComponent, CanvasRenderer])
const auth = useAuthStore()
const data = ref<DashboardData | null>(null),
  error = ref(''),
  loading = ref(false)
const chartElement = ref<HTMLDivElement>()
const loginChartElement = ref<HTMLDivElement>()
let chart: ECharts | undefined,
  loginChart: ECharts | undefined,
  observer: ResizeObserver | undefined,
  disposed = false
const metrics = computed(() => [
  { label: t('接口请求'), value: data.value ? Number(data.value.requests).toLocaleString() : '—', detail: t('近 {0} 天', [auth.settings?.dashboardDays || 7]), icon: 'logs' },
  { label: t('用户'), value: data.value ? Number(data.value.users).toLocaleString() : '—', detail: t('组织用户'), icon: 'users' },
  { label: t('角色'), value: data.value ? Number(data.value.roles).toLocaleString() : '—', detail: t('权限配置'), icon: 'roles' },
  { label: t('组织'), value: data.value ? Number(data.value.organizations).toLocaleString() : '—', detail: t('所选组织'), icon: 'organizations' },
])
// 读取当前功能数据并更新加载状态
async function load() {
  if (loading.value) return
  const version = ++refreshVersion

  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.dashboard()
    if (disposed || version !== refreshVersion) return
    data.value = result
    sampledAt.value = new Date().toLocaleTimeString(language.value, { hour12: false })
    await nextTick()
    if (!chartElement.value || !loginChartElement.value || disposed) return
    chart ||= init(chartElement.value)
    chart.setOption({
      color: ['#3978ef', '#f39c70'],
      tooltip: { trigger: 'axis' },
      legend: { bottom: 0 },
      grid: { left: 50, right: 24, top: 28, bottom: 55 },
      xAxis: {
        type: 'category',
        data: result.trend.map((day) => day.date),
        axisTick: { show: false },
        axisLine: { lineStyle: { color: '#dbe3ed' } },
        axisLabel: { color: '#7c8a9c' },
      },
      yAxis: { type: 'value', minInterval: 1, splitLine: { lineStyle: { color: '#edf1f7' } } },
      series: [
        {
          name: t('接口访问'),
          type: 'bar',
          barMaxWidth: 34,
          itemStyle: { borderRadius: [5, 5, 0, 0] },
          data: result.trend.map((day) => Number(day.requests)),
        },
        {
          name: t('失败请求'),
          type: 'line',
          smooth: true,
          data: result.trend.map((day) => Number(day.failures)),
        },
      ],
    })
    loginChart ||= init(loginChartElement.value)
    loginChart.setOption({
      color: ['#40a886', '#e87b72'],
      tooltip: { trigger: 'axis' },
      legend: { bottom: 0 },
      grid: { left: 50, right: 24, top: 28, bottom: 55 },
      xAxis: {
        type: 'category',
        data: result.loginTrend.map((day) => day.date),
        axisTick: { show: false },
        axisLine: { lineStyle: { color: '#dbe3ed' } },
        axisLabel: { color: '#7c8a9c' },
      },
      yAxis: { type: 'value', minInterval: 1, splitLine: { lineStyle: { color: '#edf1f7' } } },
      series: [
        {
          name: t('登录成功'),
          type: 'bar',
          stack: 'login',
          barMaxWidth: 34,
          data: result.loginTrend.map((day) => day.successes),
        },
        {
          name: t('登录失败'),
          type: 'bar',
          stack: 'login',
          barMaxWidth: 34,
          data: result.loginTrend.map((day) => day.failures),
        },
      ],
    })
    observer ||= new ResizeObserver(() => {
      chart?.resize()
      loginChart?.resize()
    })
    observer.observe(chartElement.value)
    observer.observe(loginChartElement.value)
  } catch (cause) {
    if (version === refreshVersion) error.value = cause instanceof Error ? cause.message : t('统计读取失败')
  } finally {
    if (version === refreshVersion) loading.value = false
  }
}
// 刷新工作台各区域的统计数据
function refreshAll() { void todos.value?.refresh(); void recentMenus.value?.refresh(); void presence.value?.refresh(); void infrastructure.value?.refresh(); void alerts.value?.refresh(); void system.value?.refresh(); void load() }
watch(language, () => {
  if (chart) chart.setOption({ series: [{ name: t('接口访问') }, { name: t('失败请求') }] })
  if (loginChart)
    loginChart.setOption({ series: [{ name: t('登录成功') }, { name: t('登录失败') }] })
})
onMounted(load)
onBeforeUnmount(() => {
  disposed = true
  refreshVersion++
  observer?.disconnect()
  chart?.dispose()
  loginChart?.dispose()
})
</script>
<template>
  <section class="overview-dashboard workbench">
    <header class="dashboard-welcome">
      <div><h2>{{ t('你好，') }}{{ auth.profile?.user.displayName }}</h2><p>{{ appearance.welcomeMessage || t('查看系统运行、实时在线与接口访问情况') }}</p></div>
      <div class="workbench-tools"><span v-if="sampledAt">{{ t('统计更新') }} {{ sampledAt }}</span><RefreshButton class="action-refresh" :loading="loading" @click="refreshAll" label="刷新统计" /></div>
    </header>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="dashboard-summary">
      <section class="content-card summary-card"><div class="chart-heading"><strong>{{ t('所选组织运行概况') }}</strong><AppIcon name="activity" :size="18" /></div><div class="summary-metrics">
        <div v-for="item in metrics" :key="item.label" class="summary-metric"><div class="summary-icon"><AppIcon :name="item.icon" :size="19" /></div><div><span>{{ item.label }}</span><strong>{{ item.value }}</strong><small>{{ item.detail }}</small></div></div>
      </div></section>
      <SystemMonitor ref="system" />
    </div>
    <RecentMenus ref="recentMenus" />
    <VisibleSection><TodoOverview ref="todos" /></VisibleSection>
    <VisibleSection><PresenceOverview ref="presence" :clients="data?.clients || []" /></VisibleSection>
    <div class="dashboard-charts">
      <article class="content-card dashboard-chart"><div class="chart-heading"><strong>{{ t('接口访问趋势') }}</strong><span>{{ t('按 UTC 日期统计已识别组织的接口请求') }}</span></div><div ref="chartElement" class="chart-canvas" /></article>
      <article class="content-card dashboard-chart"><div class="chart-heading"><strong>{{ t('登录趋势') }}</strong><span>{{ t('按 UTC 日期统计当前组织的成功与失败登录') }}</span></div><div ref="loginChartElement" class="chart-canvas" /></article>
    </div>
    <VisibleSection><InfrastructureOverview ref="infrastructure" /></VisibleSection>
    <VisibleSection><AlertMonitor ref="alerts" /></VisibleSection>
  </section>
</template>

<style scoped>
.workbench {
  max-width: 1680px;
  margin: 0 auto;
  padding-bottom: 20px;
}
.dashboard-welcome {
  position: relative;
  isolation: isolate;
  overflow: hidden;
  padding: 18px 22px;
  margin: 0 0 16px;
  gap: 14px;
  border: 1px solid color-mix(in srgb, var(--el-color-primary) 16%, var(--el-border-color-lighter));
  border-radius: 16px;
  background: radial-gradient(ellipse at 90% 20%, #a78bfa24, transparent 48%), linear-gradient(110deg, var(--el-bg-color), color-mix(in srgb, var(--el-color-primary) 9%, var(--el-bg-color)));
  box-shadow: 0 8px 28px #35529407;
}
.dashboard-welcome::after {
  content: '';
  position: absolute;
  z-index: -1;
  right: 15%; top: -100px;
  width: 250px; height: 250px;
  border: 35px solid color-mix(in srgb, var(--el-color-primary) 5%, transparent);
  border-radius: 50%;
  pointer-events: none;
}
.dashboard-welcome h2 { font-size: 22px; letter-spacing: -.6px; font-weight: 650; margin: 0 0 5px; }
.dashboard-welcome p { font-size: 13px; line-height: 1.7; margin: 0; color: var(--el-text-color-secondary); }
.workbench-tools { display: flex; align-items: center; gap: 14px; }
.workbench-tools > span { font-size: 11px; color: var(--el-text-color-secondary); white-space: nowrap; }
.workbench-tools .el-button { gap: 7px; border-radius: 10px; }
.dashboard-summary { display: grid; grid-template-columns: minmax(300px,.85fr) minmax(0,1.55fr); gap: 14px; margin-bottom: 16px; align-items: stretch; }
.summary-card { padding: 16px; min-width: 0; }
.summary-card .chart-heading { justify-content: space-between; }
.summary-card .chart-heading > svg { color: var(--el-color-primary); }
.summary-metrics { display: grid; grid-template-columns: repeat(2,minmax(0,1fr)); gap: 10px; margin-top: 12px; }
.summary-metric { --metric-accent: #4c7cf0; display: flex; align-items: center; gap: 10px; min-width: 0; border-radius: 10px; padding: 10px; background: color-mix(in srgb,var(--metric-accent) 6%,var(--el-bg-color)); border: 1px solid color-mix(in srgb,var(--metric-accent) 9%,transparent); }
.summary-metric:nth-child(2) { --metric-accent: #10a58f; }
.summary-metric:nth-child(3) { --metric-accent: #9b70dc; }
.summary-metric:nth-child(4) { --metric-accent: #e89a38; }
.summary-icon { color: var(--metric-accent); background: color-mix(in srgb,var(--metric-accent) 12%,var(--el-bg-color)); display: grid; place-items: center; width: 32px; height: 34px; border-radius: 11px; flex-shrink: 0; }
.summary-metric span { display: block; color: var(--el-text-color-secondary); font-size: 11px; }
.summary-metric strong { display: block; font-size: 24px; line-height: 1.3; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; letter-spacing: -.7px; }
.summary-metric small { font-size: 10px; color: var(--el-text-color-secondary); }
.dashboard-charts { gap: 14px; margin: 16px 0; }
.dashboard-chart { padding: 16px; min-width: 0; border-top: 3px solid #648af0; }
.dashboard-chart:nth-child(2) { border-top-color: #43b39e; }
.chart-canvas { height: 230px; }
.chart-heading { gap: 8px; flex-wrap: wrap; }
.chart-heading strong { font-size: 14px; }
.workbench :deep(.content-card) { border-radius: 14px; box-shadow: 0 6px 24px #23395807; }
.workbench :deep(.system-monitor) { background: radial-gradient(ellipse at 95% 0, #45b4a20a, transparent 65%), var(--el-bg-color); border-top: 0; padding: 16px 18px; }
.workbench :deep(.system-monitor-grid) { grid-template-columns: repeat(4,minmax(0,1fr)); gap: 12px; margin-top: 12px; }
.workbench :deep(.monitor-item:nth-child(4n + 1)) { border-left: 0; padding-left: 0; }
.workbench :deep(.monitor-item > strong) { font-size: 22px; }
.workbench :deep(.monitor-item > .monitor-status) { font-size: 14px; }
.workbench :deep(.monitor-meter) { height: 5px; border-radius: 5px; overflow: hidden; }
.workbench :deep(.monitor-meter > i) { border-radius: 5px; background: linear-gradient(90deg,#3dbb9d,#6c8ae8); }
.workbench :deep(.service-card) { background: radial-gradient(ellipse at 100% 0,color-mix(in srgb,var(--accent) 7%,transparent),transparent 65%),var(--el-bg-color); border-radius: 16px; }
.workbench :deep(.monitor-metric) { border-radius: 12px; box-shadow: 0 5px 18px #23395805; }
@media (max-width: 1200px) { .dashboard-summary { grid-template-columns: 1fr; } .summary-metrics { grid-template-columns: repeat(4,minmax(0,1fr)); } .workbench-tools { flex-wrap: wrap; gap: 8px; } }
@media (max-width: 760px) { .dashboard-welcome { align-items: flex-start; padding: 16px 18px; flex-wrap: wrap; } .dashboard-welcome h2 { font-size: 22px; } .summary-metrics { grid-template-columns: repeat(2,minmax(0,1fr)); } .dashboard-chart { padding: 16px; } }
@media (max-width: 760px) { .workbench :deep(.system-monitor-grid) { grid-template-columns: repeat(2,minmax(0,1fr)); } .workbench :deep(.monitor-item:nth-child(odd)) { border-left: 0; padding-left: 0; } }
@media (max-width: 360px) { .workbench :deep(.system-monitor-grid) { grid-template-columns: 1fr; } .workbench :deep(.monitor-item) { border-left: 0; padding-left: 0; } }
@media (prefers-reduced-motion: no-preference) { .summary-metric { transition: transform .2s ease; } .summary-metric:hover { transform: translateY(-2px); } }
</style>
