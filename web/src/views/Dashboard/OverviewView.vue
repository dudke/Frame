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
import AppIcon from '@/components/AppIcon.vue'
import SystemMonitor from '@/components/SystemMonitor.vue'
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
        <p>{{ t('当前登录组织运行概况') }}</p>
      </div>
      <el-button type="info" @click="load"
        ><AppIcon name="refresh" :size="16" />{{ t('刷新统计') }}</el-button
      >
    </div>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="metric-grid">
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
        class="metric-card content-card"
      >
        <div class="metric-icon"><AppIcon :name="item.icon" :size="24" /></div>
        <div>
          <span>{{ t(item.label) }}</span
          ><strong>{{ t(item.value == null ? '—' : Number(item.value).toLocaleString()) }}</strong>
        </div>
      </div>
    </div>
    <SystemMonitor />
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
