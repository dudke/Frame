<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { request } from '@/api/client'
import { selectedOrganizationIds } from '@/api/management-context'
import { useAuthStore } from '@/stores/auth'
import { refreshAppearance } from '@/stores/appearance'
import { useIntegrationPage } from '@/components/common/resource/useIntegrationPage'
import { t } from '@/i18n'
interface Setting { code: string; name: string; value: string; defaultValue: string; minimum: number; maximum: number; unit: string; description: string; scope: string; usingDefaults: boolean }
const auth = useAuthStore(), { busy, error, run, confirm } = useIntegrationPage()
const rows = ref<Setting[]>([]), values = reactive<Record<string, number>>({})
const canUpdate = computed(() => selectedOrganizationIds.value.length === 1 && auth.can('system-config:update'))
async function load() {
  if (selectedOrganizationIds.value.length !== 1) return
  rows.value = await request<Setting[]>('/system/runtime-settings')
  for (const row of rows.value) values[row.code] = Number(row.value)
}
async function save() {
  if (!canUpdate.value) return
  await confirm('保存后对当前组织的新请求立即生效，是否继续？')
  await request('/system/runtime-settings', { method: 'PUT', body: Object.fromEntries(rows.value.map(row => [row.code, String(values[row.code])])) })
  await refreshAppearance(); await load()
}
async function reset() {
  if (!canUpdate.value) return
  await confirm('恢复默认值会删除当前组织的参数覆盖，改用配置文件默认值，是否继续？')
  await request('/system/runtime-settings/overrides', {method:'DELETE'})
  await refreshAppearance(); await load()
}
onMounted(() => run(load))
</script>
<template>
  <div class="runtime-parameters">
    <el-alert :title="t('组织范围：保存后新请求立即生效；服务上传硬上限仍由配置文件控制。')" type="info" :closable="false" />
    <el-alert :title="t('配置文件默认值始终保留；数据库仅保存组织覆盖，恢复默认值只删除覆盖。')" type="info" :closable="false" />
    <el-alert v-if="rows.some(row => row.usingDefaults)" :title="t('已保存参数与服务默认值不兼容，当前使用服务默认值，请修正后保存或恢复默认值。')" type="warning" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-form label-width="180px" :disabled="busy || !canUpdate" class="runtime-grid">
      <el-form-item v-for="row in rows" :key="row.code" :label="t(row.name)" required>
        <div class="setting-input"><el-input-number v-model="values[row.code]" :min="row.minimum" :max="row.maximum" :precision="0" /><span>{{ t(row.unit) }}</span>
          <small>{{ t(row.description) }} · {{ t('默认值') }} {{ row.defaultValue }}</small></div>
      </el-form-item>
    </el-form>
    <div class="actions"><el-button :disabled="busy || !canUpdate" @click="run(reset, '保存成功')">{{ t('恢复默认值') }}</el-button><el-button type="primary" :disabled="!canUpdate" :loading="busy" @click="run(save, '保存成功')">{{ t('保存') }}</el-button><el-button :disabled="busy" @click="run(load)">{{ t('刷新') }}</el-button></div>
  </div>
</template>
<style scoped>
.runtime-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px 28px;margin-top:24px}.setting-input{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.setting-input small{width:100%;color:var(--el-text-color-secondary);line-height:1.7}.actions{display:flex;gap:10px;margin:20px 0}@media(max-width:1000px){.runtime-grid{grid-template-columns:1fr}}
</style>
