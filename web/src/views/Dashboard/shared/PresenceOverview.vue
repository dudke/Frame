<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import ClientActivity from '@/views/dashboard/shared/ClientActivity.vue'
import type { DashboardClient } from '@/api/common/admin'
import { request } from '@/api/common/client'
import { organizationOptions, selectedOrganizationIds } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'
import { language, t } from '@/i18n'
import { formatOnlineDuration } from '@/components/common/format/online-duration'

defineProps<{ clients: DashboardClient[] }>()
interface Point { at: string; count: number | null; sessionIds: string[] }
interface Snapshot { sampledAt: string; count: number; sessions: number; trend: Point[]; sessionIds: string[]; longestOnlineSeconds: number|string; clients: (Snapshot & { clientType: string })[] }
const auth = useAuthStore()
const entries = ref<{ organization: string; data: Snapshot }[]>([])
const error = ref(''), loading = ref(false), sampledAt = ref('')
let timer: ReturnType<typeof setInterval> | undefined
let abort: AbortController | undefined, disposed = false, version = 0
const onlineCount = computed(() => new Set(entries.value.flatMap(entry=>entry.data.sessionIds)).size)
const clientCounts = computed(() => ['web', 'mini-program'].map(clientType => ({
  clientType,
  count: entries.value.length && entries.value.every(entry => Array.isArray(entry.data.clients)) ? new Set(entries.value.flatMap(entry => entry.data.clients.find(client => client.clientType === clientType)?.sessionIds || [])).size : null,
})))
const unclassified = computed(() => {
  const known = new Set(entries.value.flatMap(entry => (entry.data.clients || []).flatMap(client => client.sessionIds)))
  return new Set(entries.value.flatMap(entry => entry.data.sessionIds).filter(id => !known.has(id))).size
})
const onlineClients = computed(() => ['web', 'mini-program'].map(clientType => ({
  clientType,
  trend: aggregateTrend(entries.value.map(entry => ({ data: { trend: entry.data.clients?.find(client => client.clientType === clientType)?.trend || [] } }))),
})))
// 各组织按相同小时合并登录会话 未收到全部采样时保留空值
function aggregateTrend(sources: { data: { trend: Point[] } }[]) {

  const buckets = new Map<number, { at: string; users: Set<string>; observed: boolean; sources: Set<number> }>()
  for (const [source, entry] of sources.entries()) for (const point of entry.data.trend) {
    const key = Math.floor(new Date(point.at).getTime() / 3600000)
    const row = buckets.get(key) || { at: point.at, users: new Set<string>(), observed: true, sources: new Set<number>() }
    row.sources.add(source)
    row.observed &&= point.count !== null
    for (const id of point.sessionIds) row.users.add(id)
    buckets.set(key, row)
  }
  return [...buckets.entries()].sort((a, b) => a[0] - b[0]).map(([, row]) => ({ at: row.at, count: row.observed && row.sources.size === sources.length ? row.users.size : null }))
}
const trend = computed(() => aggregateTrend(entries.value))
const peak = computed(() => Math.max(onlineCount.value, ...trend.value.map(point => point.count || 0)))
const sessions = computed(() => onlineCount.value)
const longestOnline = computed(() => Math.max(0, ...entries.value.map(entry => Number(entry.data.longestOnlineSeconds))))
const live = computed(() => !!sampledAt.value && !error.value)
// 按当前语言格式化时间
function time(value: string | null) { return value ? new Date(value).toLocaleTimeString(language.value, { hour12: false }) : '—' }

// 读取每个已授权组织并按登录会话去重 旧请求不能覆盖新组织范围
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
  } catch (cause) {
    if (disposed || currentVersion !== version || controller.signal.aborted) return
    error.value = cause instanceof Error ? cause.message : t('在线状态读取失败')
  } finally { if (currentVersion === version) loading.value = false }
}
onMounted(() => {
  void refresh()
  timer = setInterval(() => { if (!document.hidden && !loading.value) void refresh() }, 5000)
})
onBeforeUnmount(() => { disposed = true; version++; abort?.abort(); clearInterval(timer) })
defineExpose({ refresh })
</script>

<template>
  <section class="presence-panel content-card">
    <div class="presence-overview">
      <div class="presence-eyebrow"><span class="live-dot" :class="{ paused: !live }" />{{ t(live ? '实时在线' : '等待连接数据') }}</div>
      <div class="presence-count">{{ sampledAt ? onlineCount : '—' }}<span>{{ t('人') }}</span></div>
      <h3>{{ t('当前在线人数') }}</h3>
      <div class="client-counts"><div v-for="client in clientCounts" :key="client.clientType"><span>{{ t(client.clientType === 'web' ? 'Web 网页' : '微信小程序') }}</span><strong>{{ sampledAt && client.count !== null ? client.count : '—' }} <small>{{ t('人') }}</small></strong></div></div>
      <p>{{ t('按登录会话统计，同一账号多次登录分别计数') }}</p><p v-if="sampledAt && unclassified" class="unclassified">{{ t('未识别客户端') }} {{ unclassified }} {{ t('人') }}</p>
      <div class="presence-stats">
        <div><strong>{{ sampledAt ? peak : '—' }}</strong><span>{{ t('近24小时采样峰值') }}</span></div>
        <div><strong>{{ sampledAt ? sessions : '—' }}</strong><span>{{ t('在线会话') }}</span></div>
        <div><strong class="duration-value">{{ sampledAt ? formatOnlineDuration(longestOnline) : '—' }}</strong><span>{{ t('最长连续在线') }}</span></div>
      </div>
      <router-link v-if="auth.can('login-logs:read')" to="/logs/login-logs">{{ t('查看上线记录') }} →</router-link>
    </div>
    <div class="presence-chart-panel">
      <el-alert v-if="error" :title="error" type="warning" :closable="false" show-icon />
      <ClientActivity :clients="clients" :online-trend="trend" :online-clients="onlineClients" />
      <footer><span>{{ t('最近更新') }} {{ time(sampledAt) }}</span><span>{{ t('断线有重连宽限，未采样区间留空') }}</span><el-button size="small" text :loading="loading" @click="refresh">{{ t('刷新') }}</el-button></footer>
    </div>

  </section>
</template>

<style scoped>
.presence-panel { display: grid; grid-template-columns: 240px minmax(0,1fr); border: 1px solid var(--el-border-color-lighter); border-radius: 14px; overflow: hidden; margin-bottom: 16px; background: var(--el-bg-color); }
.presence-overview { padding: 14px 16px; border-right: 1px solid var(--el-border-color-lighter); background: linear-gradient(135deg,color-mix(in srgb,#17a88c 8%,var(--el-bg-color)),var(--el-bg-color)); }
.presence-eyebrow { display: flex; align-items: center; gap: 7px; font-size: 12px; font-weight: 600; color: #159d88; }
.live-dot { width: 7px; height: 7px; border-radius: 50%; background: #17a88c; }
.live-dot.paused { background: #9aa6b5; }
.presence-count { font-size: 30px; font-weight: 650; line-height: 1.2; color: #159d88; margin-top: 6px; font-variant-numeric: tabular-nums; }
.presence-count>span { font-size: 12px; margin-left: 6px; font-weight: 400; color: var(--el-text-color-secondary); }
h3 { font-size: 11px; margin: 2px 0 0; font-weight: 400; color: var(--el-text-color-secondary); }
.client-counts { display: flex; gap: 8px; margin: 10px 0 6px; }
.client-counts>div { flex: 1; padding: 6px 8px; border-radius: 8px; background: var(--el-bg-color); border: 1px solid var(--el-border-color-lighter); }
.client-counts span { display: block; font-size: 10px; color: var(--el-text-color-secondary); }
.client-counts strong { display: block; margin-top: 3px; font-size: 18px; font-variant-numeric: tabular-nums; }
.client-counts small { font-size: 10px; font-weight: 400; }
.presence-overview>p { margin: 5px 0; font-size: 10px; line-height: 1.5; color: var(--el-text-color-secondary); }
.presence-overview>.unclassified { color: var(--el-color-warning); }
.presence-stats { display: grid; grid-template-columns: repeat(2,minmax(0,1fr)); gap: 6px 10px; border-top: 1px solid var(--el-border-color-lighter); padding-top: 8px; margin-top: 8px; }
.presence-stats>div:last-child { grid-column: 1 / -1; display: flex; align-items: baseline; gap: 8px; }
.presence-stats strong { display: block; font-size: 16px; line-height: 1.4; font-weight: 600; font-variant-numeric: tabular-nums; }
.presence-stats .duration-value { font-size: 13px; }
.presence-stats span { font-size: 10px; color: var(--el-text-color-secondary); }
.presence-overview>a { display: inline-block; margin-top: 7px; font-size: 11px; text-decoration: none; color: var(--el-color-primary); }
.presence-chart-panel { min-width: 0; display: flex; flex-direction: column; }
.presence-chart-panel footer { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 6px; padding: 0 16px 8px; margin-top: auto; font-size: 10px; color: var(--el-text-color-secondary); }
@media(max-width:760px) { .presence-panel { grid-template-columns: 1fr; } .presence-overview { border-right: 0; border-bottom: 1px solid var(--el-border-color-lighter); } }
</style>
