<script setup lang="ts">
// 监控 API 所在主机 与组织业务统计独立加载
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { adminApi, type SystemSnapshot } from '@/api/admin'
import { language, t } from '@/i18n'
import AppIcon from './AppIcon.vue'
const snapshot = ref<SystemSnapshot | null>(null)
const loading = ref(false)
const error = ref('')
let disposed = false
const diskUsed = computed(() => {
  if (snapshot.value?.diskTotalBytes == null || snapshot.value.diskFreeBytes == null) return null
  const total = Number(snapshot.value.diskTotalBytes)
  return total > 0
    ? Math.max(0, Math.min(100, (1 - Number(snapshot.value.diskFreeBytes) / total) * 100))
    : null
})
function bytes(value: string | null | undefined) {
  if (value == null) return '—'
  const amount = Number(value)
  return amount >= 1073741824
    ? `${(amount / 1073741824).toFixed(1)} GiB`
    : `${(amount / 1048576).toFixed(1)} MiB`
}
const uptime = computed(() => {
  if (!snapshot.value) return '—'
  const seconds = Number(snapshot.value.uptimeSeconds)
  return t('{0}天 {1}小时 {2}分钟', [
    Math.floor(seconds / 86400),
    Math.floor((seconds % 86400) / 3600),
    Math.floor((seconds % 3600) / 60),
  ])
})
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
onMounted(load)
onBeforeUnmount(() => {
  disposed = true
})
</script>
<template>
  <section class="system-monitor content-card" :aria-label="t('服务器监控')">
    <div class="chart-heading">
      <strong>{{ t('服务器监控') }}</strong>
      <span>{{ t('API 所在主机的实时采样') }}</span>
      <el-button
        type="info"
        link
        :loading="loading"
        :aria-label="t('刷新监控')"
        :title="t('刷新监控')"
        @click="load"
        ><AppIcon name="refresh" :size="17"
      /></el-button>
    </div>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="system-monitor-grid" :aria-busy="loading">
      <div class="monitor-item">
        <span><AppIcon name="settings" :size="17" />{{ t('CPU 使用率') }}</span>
        <strong>{{
          snapshot?.cpuPercent == null ? '—' : `${snapshot.cpuPercent.toFixed(1)}%`
        }}</strong>
        <div class="monitor-meter"><i :style="{ width: `${snapshot?.cpuPercent || 0}%` }" /></div>
        <small>{{ t('主机全部 CPU') }}</small>
      </div>
      <div class="monitor-item">
        <span><AppIcon name="disk" :size="17" />{{ t('磁盘剩余') }}</span>
        <strong>{{ bytes(snapshot?.diskFreeBytes) }}</strong>
        <div class="monitor-meter" :class="{ warning: diskUsed != null && diskUsed >= 90 }">
          <i :style="{ width: `${diskUsed || 0}%` }" />
        </div>
        <small
          >{{ t('服务所在磁盘') }} {{ snapshot?.diskName }} · {{ t('总容量') }}
          {{ bytes(snapshot?.diskTotalBytes) }}</small
        >
      </div>
      <div class="monitor-item">
        <span><AppIcon name="activity" :size="17" />{{ t('运行状态') }}</span>
        <strong
          class="monitor-status"
          :class="{
            healthy: snapshot?.status === 'running',
            warning: snapshot?.status === 'degraded',
          }"
          >{{
            t(
              snapshot
                ? snapshot.status === 'running'
                  ? '运行正常'
                  : '数据库连接异常'
                : '暂不可用',
            )
          }}</strong
        >
        <small
          >{{ t('主库') }}：{{
            t(snapshot ? (snapshot.catalogAvailable ? '可用' : '不可用') : '暂不可用')
          }}</small
        >
        <small
          >{{ t('当前组织库') }}：{{
            t(snapshot ? (snapshot.tenantAvailable ? '可用' : '不可用') : '暂不可用')
          }}</small
        >
      </div>
      <div class="monitor-item">
        <span><AppIcon name="logs" :size="17" />{{ t('服务进程') }}</span>
        <strong>{{ bytes(snapshot?.processMemoryBytes) }}</strong>
        <small>{{ t('进程内存') }}</small>
        <small>{{ t('运行时长') }}：{{ uptime }}</small>
      </div>
    </div>
    <p class="field-hint">
      {{ t('采样时间') }}：{{
        snapshot ? new Date(snapshot.sampledAt).toLocaleString(language, { hour12: false }) : '—'
      }}
      · {{ t('点击刷新获取最新指标') }}
    </p>
  </section>
</template>
