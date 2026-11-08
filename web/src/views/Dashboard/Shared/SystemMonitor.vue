<!-- 工作台服务器监控指标及刷新。 -->
<script setup lang="ts">
// 监控 API 所在主机 与组织业务统计独立加载
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { adminApi, type SystemSnapshot } from '@/api/Common/admin'
import { t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const snapshot = ref<SystemSnapshot | null>(null)
const loading = ref(false)
const error = ref('')
let disposed = false
let networkLoading = false
let networkTimer: ReturnType<typeof setTimeout> | undefined
const diskUsed = computed(() => {
  if (snapshot.value?.diskTotalBytes == null || snapshot.value.diskFreeBytes == null) return null
  const total = Number(snapshot.value.diskTotalBytes)
  return total > 0
    ? Math.max(0, Math.min(100, (1 - Number(snapshot.value.diskFreeBytes) / total) * 100))
    : null
})
const memoryUsed = computed(() => snapshot.value?.memoryTotalBytes != null && snapshot.value.memoryAvailableBytes != null
  ? Math.max(0, Number(snapshot.value.memoryTotalBytes) - Number(snapshot.value.memoryAvailableBytes)) : null)
const memoryPercent = computed(() => memoryUsed.value != null && Number(snapshot.value?.memoryTotalBytes) > 0
  ? Math.min(100, memoryUsed.value / Number(snapshot.value?.memoryTotalBytes) * 100) : 0)
const bandwidthPercent = computed(() => snapshot.value?.networkBitsPerSecond != null && Number(snapshot.value.networkCapacityBitsPerSecond) > 0
  ? Math.min(100, snapshot.value.networkBitsPerSecond / Number(snapshot.value.networkCapacityBitsPerSecond) * 100) : 0)
function mbps(value: string | number | null | undefined) {
  return value == null ? '—' : `${(Number(value) / 1000000).toFixed(2)} Mbps`
}
// 将运行指标容量转换为易读文本
function bytes(value: string | number | null | undefined) {
  if (value == null) return '—'
  const amount = Number(value)
  return amount >= 1073741824
    ? `${(amount / 1073741824).toFixed(0)} GiB`
    : `${(amount / 1048576).toFixed(0)} MiB`
}
function capacity(used: string | number | null | undefined, total: string | number | null | undefined) {
  if (used == null || total == null) return `${bytes(used)} / ${bytes(total)}`
  const unit = Number(total) >= 1073741824 ? 'GiB' : 'MiB'
  const divisor = unit === 'GiB' ? 1073741824 : 1048576
  return `${(Number(used) / divisor).toFixed(0)} / ${(Number(total) / divisor).toFixed(0)} ${unit}`
}
// 读取当前功能数据并更新加载状态
async function load() {
  if (loading.value) return
  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.system()
    if (!disposed) snapshot.value = result
  } catch (cause) {
    if (!disposed) {
      snapshot.value = null
      error.value = cause instanceof Error ? cause.message : t('监控读取失败')
    }
  } finally {
    if (!disposed) loading.value = false
  }
}
async function pollNetwork() {
  if (disposed || document.hidden || networkLoading) return
  networkLoading = true
  try {
    const result = await adminApi.systemNetwork()
    if (!disposed && snapshot.value) snapshot.value = { ...snapshot.value, ...result }
  } catch {
    if (!disposed && snapshot.value) snapshot.value = { ...snapshot.value, networkBitsPerSecond: null }
  } finally {
    networkLoading = false
    if (!disposed && !document.hidden) networkTimer = setTimeout(pollNetwork, 5000)
  }
}
function onVisibilityChange() {
  if (networkTimer) clearTimeout(networkTimer)
  if (!document.hidden) void pollNetwork()
}
onMounted(() => {
  void load()
  networkTimer = setTimeout(pollNetwork, 1000)
  document.addEventListener('visibilitychange', onVisibilityChange)
})
defineExpose({ refresh: load })
onBeforeUnmount(() => {
  disposed = true
  if (networkTimer) clearTimeout(networkTimer)
  document.removeEventListener('visibilitychange', onVisibilityChange)
})
</script>
<template>
  <section class="system-monitor content-card" :aria-label="t('服务器监控')">
    <div class="chart-heading">
      <strong>{{ t('服务器监控') }}</strong>
      <RefreshButton class="action-refresh"
        :loading="loading"
        :aria-label="t('刷新监控')"
        :title="t('刷新监控')"
        @click="load"
         />
    </div>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="system-monitor-grid" :aria-busy="loading">
      <div class="monitor-item">
        <span><AppIcon name="settings" :size="17" />{{ t('CPU 使用率') }}</span>
        <strong>{{
          snapshot?.cpuPercent == null ? '—' : `${snapshot.cpuPercent.toFixed(0)}% / ${snapshot.processorCount ?? "—"} ${t("核")}`
        }}</strong>
        <div class="monitor-meter"><i :style="{ width: `${snapshot?.cpuPercent || 0}%` }" /></div>
        <small>{{ t('主机全部 CPU') }} · {{ t('可用逻辑处理器') }} {{ snapshot?.processorCount ?? '—' }}</small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="disk" :size="17" />{{ t('磁盘') }}</span>
        <strong>{{ capacity(snapshot?.diskTotalBytes != null && snapshot.diskFreeBytes != null ? Math.max(0, Number(snapshot.diskTotalBytes) - Number(snapshot.diskFreeBytes)) : null, snapshot?.diskTotalBytes) }}</strong>
        <div class="monitor-meter" :class="{ warning: diskUsed != null && diskUsed >= 90 }">
          <i :style="{ width: `${diskUsed || 0}%` }" />
        </div>
        <small
          >{{ t('服务所在磁盘') }} {{ snapshot?.diskName }} · {{ t('总容量') }}
          {{ bytes(snapshot?.diskTotalBytes) }}</small
        >
      </div>
      <div class="monitor-item">
        <span><AppIcon name="activity" :size="17" />{{ t('带宽') }}</span>
        <strong>{{ mbps(snapshot?.networkBitsPerSecond) }} / {{ mbps(snapshot?.networkCapacityBitsPerSecond) }}</strong>
        <div class="monitor-meter"><i :style="{ width: `${bandwidthPercent}%` }" /></div>
        <small>{{ t('网卡收发总速率 / 购买带宽（含内网流量）') }}</small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="logs" :size="17" />{{ t('内存') }}</span>
        <strong>{{ capacity(memoryUsed, snapshot?.memoryTotalBytes) }}</strong>
        <div class="monitor-meter"><i :style="{ width: `${memoryPercent}%` }" /></div>
        <small>{{ t('已使用 / 总容量') }}</small>
      </div>

      <div class="monitor-item">
        <span><AppIcon name="logs" :size="17" />{{ t('服务进程') }}</span>
        <strong>{{ bytes(snapshot?.processMemoryBytes) }}</strong>
        <small>{{ t('进程内存') }}</small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="logs" :size="17" />{{ t('托管堆内存') }}</span>
        <strong>{{ bytes(snapshot?.managedHeapBytes) }}</strong>
        <small>{{ t('托管对象占用，不主动触发回收') }}</small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="activity" :size="17" />{{ t('进程线程') }}</span>
        <strong>{{ snapshot?.processThreadCount ?? '—' }}</strong>
        <small>{{ t('其中线程池当前线程数') }}：{{ snapshot?.threadPoolThreadCount ?? '—' }}<template v-if="snapshot?.threadPoolMaxThreads != null"> · {{ t('线程池最大线程数') }}：{{ snapshot.threadPoolMaxThreads }}</template></small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="activity" :size="17" />{{ t('线程池排队') }}</span>
        <strong>{{ snapshot?.pendingWorkItems ?? '—' }}</strong>
        <small>{{ t('等待线程池执行的工作项') }}</small>
      </div>
    </div>

  </section>
</template>

<style scoped>
.system-monitor { padding: 16px 18px; margin-bottom: 0; min-width: 0; background: linear-gradient(120deg, #f3faf9, #fff 65%); border-top: 3px solid #6ab6a3; }
.chart-heading { flex-wrap: wrap; gap: 6px 10px; }
.chart-heading { justify-content: space-between; }
.system-monitor-grid { grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 14px; margin-top: 14px; }
.monitor-item { gap: 6px; }
.monitor-item + .monitor-item { border-left: 1px solid #e2ece9; padding-left: 14px; }
.monitor-item > span { font-size: 12px; }
.monitor-item > strong { font-size: 20px; font-variant-numeric: tabular-nums; overflow-wrap: anywhere; }
.monitor-item > .monitor-status { font-size: 14px; line-height: 26px; }
.monitor-item > small { font-size: 11px; line-height: 1.5; overflow-wrap: anywhere; }
.monitor-meter > i { background: #4aab91; }
.monitor-meter.warning > i { background: #d56b44; }
.field-hint { margin: 12px 0 0; padding-top: 9px; border-top: 1px dashed #dce9e5; font-size: 11px; line-height: 1.5; }
@media (max-width: 640px) { .system-monitor-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } .monitor-item:nth-child(3) { border-left: 0; padding-left: 0; } }
@media (max-width: 360px) { .system-monitor-grid { grid-template-columns: 1fr; } .monitor-item + .monitor-item { border-left: 0; padding-left: 0; } }
</style>
