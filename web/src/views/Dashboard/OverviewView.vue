<!-- 工作台统计、趋势及服务器监控页面。 -->
<script setup lang="ts">
import { language, t } from '@/i18n'

// 图表按需加载 ECharts 模块，展示当前组织的接口访问和登录统计。
import { onMounted, onBeforeUnmount, ref, nextTick, watch } from 'vue'
import { use } from 'echarts/core'
import { init, type ECharts } from 'echarts/core'
import { BarChart, LineChart } from 'echarts/charts'
import { GridComponent, TooltipComponent, LegendComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import { adminApi, type DashboardData } from '@/api/admin'
import { useAuthStore } from '@/stores/auth'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import SystemMonitor from '@/components/Dashboard/SystemMonitor.vue'
import InfrastructureOverview from '@/components/Dashboard/InfrastructureOverview.vue'
import { appearance } from '@/stores/appearance'
const infrastructure = ref<InstanceType<typeof InfrastructureOverview>>()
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
async function load() {
  void infrastructure.value?.refresh()
  if (loading.value) return
  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.dashboard()
    if (disposed) return
    data.value = result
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
    error.value = cause instanceof Error ? cause.message : t('统计读取失败')
  } finally {
    loading.value = false
  }
}
watch(language, () => {
  if (chart) chart.setOption({ series: [{ name: t('接口访问') }, { name: t('失败请求') }] })
  if (loginChart)
    loginChart.setOption({ series: [{ name: t('登录成功') }, { name: t('登录失败') }] })
})
onMounted(load)
onBeforeUnmount(() => {
  disposed = true
  observer?.disconnect()
  chart?.dispose()
  loginChart?.dispose()
})
</script>
<template>
  <section class="overview-dashboard" v-loading="loading">
    <div class="dashboard-welcome">
      <div>
        <h2>{{ t('你好，') }}{{ t(auth.profile?.user.displayName) }}</h2>
        <p v-if="appearance.welcomeMessage">{{ appearance.welcomeMessage }}</p>
      </div>
      <el-button type="info" @click="load"
        ><AppIcon name="refresh" :size="16" />{{ t('刷新统计') }}</el-button
      >
    </div>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="dashboard-summary">
    <section class="summary-card content-card">
      <div class="chart-heading"><strong>{{ t('所选组织运行概况') }}</strong></div>
    <div class="summary-metrics">
      <div
        v-for="item in [
          {
            label: t('近 {0} 天接口访问', [auth.settings?.dashboardDays]),
            value: data?.requests,
            icon: 'logs',
          },
          { label: t('用户'), value: data?.users, icon: 'users' },
          { label: t('角色'), value: data?.roles, icon: 'roles' },
          { label: t('组织'), value: data?.organizations, icon: 'organizations' },
        ]"
        :key="item.label"
        class="summary-metric"
      >
        <div class="summary-icon"><AppIcon :name="item.icon" :size="18" /></div>
        <div>
          <span>{{ t(item.label) }}</span
          ><strong>{{ t(item.value == null ? '—' : Number(item.value).toLocaleString()) }}</strong>
        </div>
      </div>
    </div>
    </section>
    <SystemMonitor />
    </div>
    <InfrastructureOverview ref="infrastructure" />
    <div class="dashboard-charts">
      <div class="content-card dashboard-chart">
        <div class="chart-heading">
          <strong>{{ t('接口访问趋势') }}</strong
          ><span>{{ t('按 UTC 日期统计已识别组织的接口请求') }}</span>
        </div>
        <div ref="chartElement" class="chart-canvas" />
      </div>
      <div class="content-card dashboard-chart">
        <div class="chart-heading">
          <strong>{{ t('登录趋势') }}</strong>
          <span>{{ t('按 UTC 日期统计当前组织的成功与失败登录') }}</span>
        </div>
        <div ref="loginChartElement" class="chart-canvas" />
      </div>
    </div>
  </section>
</template>

<style scoped>
.dashboard-summary { display: grid; grid-template-columns: minmax(260px, .8fr) minmax(0, 1.6fr); gap: 16px; margin-bottom: 16px; align-items: stretch; }
.summary-card { padding: 16px 18px; min-width: 0; }
.summary-metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px 20px; margin-top: 18px; }
.summary-metric { display: flex; align-items: center; gap: 10px; min-width: 0; }
.summary-icon { color: #637de3; display: grid; place-items: center; width: 32px; height: 32px; flex-shrink: 0; border-left: 3px solid #a5b6f5; }
.summary-metric span { display: block; color: #7c8a9c; font-size: 12px; overflow-wrap: anywhere; }
.summary-metric strong { display: block; font-size: 24px; line-height: 1.3; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
@media (max-width: 1100px) { .dashboard-summary { grid-template-columns: 1fr; } }
@media (max-width: 480px) { .summary-metrics { gap: 14px 10px; } }
</style>
