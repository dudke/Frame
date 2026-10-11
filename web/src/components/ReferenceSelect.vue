<script setup lang="ts">
import { t } from '@/i18n'

import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { adminApi, type Id, type Row } from '@/api/admin'
import { useAuthStore } from '@/stores/auth'

const props = defineProps<{
  resource: string
  excludeId?: Id
  disabled?: boolean
  directoriesOnly?: boolean
}>()
const model = defineModel<Id | null>({ default: null })
const auth = useAuthStore()
const rows = ref<Row[]>([])
const chosen = ref<Row | null>(null)
const echoLoading = ref(false)
let echoVersion = 0
const loading = ref(false)
const error = ref('')
let abort: AbortController | null = null
const canRead = computed(() => auth.can(`${props.resource}:read`))
const options = computed(() => {
  const values = rows.value.filter(
    (item) =>
      item.id !== props.excludeId &&
      (!props.directoriesOnly || (item.kind !== 'button' && item.enabled !== false)),
  )
  if (model.value && !values.some((item) => item.id === model.value))
    values.unshift(
      chosen.value?.id === model.value
        ? chosen.value
        : { id: model.value, name: t(echoLoading.value ? '加载中' : '关联数据不可用') },
    )
  return values
})
async function search(keyword = '') {
  if (!canRead.value) return
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  error.value = ''
  try {
    const response = await adminApi.page(
      props.resource,
      {
        page: 1,
        pageSize: Math.min(100, auth.settings?.maxPageSize || 100),
        filters: keyword
          ? [
              {
                field: props.resource === 'users' ? 'displayName' : 'name',
                operator: 'contains',
                values: [keyword],
              },
            ]
          : [],
      },
      current.signal,
    )
    if (!current.signal.aborted && abort === current) {
      rows.value = response.items
      const selected = rows.value.find((item) => item.id === model.value)
      if (selected) chosen.value = selected
    }
  } catch (cause) {
    if (!current.signal.aborted)
      error.value = cause instanceof Error ? cause.message : t('选项读取失败')
  } finally {
    if (abort === current) loading.value = false
  }
}
watch(
  () => props.resource,
  () => {
    rows.value = []
    void search()
  },
  { immediate: true },
)
// 已选值独立读取 不依赖首批搜索结果 禁止先显示内部标识
watch(
  () => [props.resource, model.value, canRead.value],
  async () => {
    const version = ++echoVersion
    echoLoading.value = false
    chosen.value = null
    const id = model.value
    if (!id || !canRead.value) return
    const known = rows.value.find((item) => item.id === id)
    if (known) {
      chosen.value = known
      return
    }
    echoLoading.value = true
    try {
      const row = await adminApi.get(props.resource, id)
      if (version === echoVersion) chosen.value = row
    } catch (cause) {
      if (version === echoVersion)
        error.value = cause instanceof Error ? cause.message : t('选项读取失败')
    } finally {
      if (version === echoVersion) echoLoading.value = false
    }
  },
  { immediate: true },
)
onBeforeUnmount(() => {
  abort?.abort()
  echoVersion++
})
</script>
<template>
  <el-select
    v-if="canRead"
    v-model="model"
    :disabled="disabled"
    clearable
    filterable
    remote
    :remote-method="search"
    :loading="loading"
    :placeholder="t('搜索名称')"
    style="width: 100%"
  >
    <el-option
      v-for="item in options"
      :key="item.id"
      :value="item.id"
      :label="String(item.name || item.displayName || item.userName || t('关联数据不可用'))"
      :disabled="item.enabled === false && item.id !== model"
    />
  </el-select>
  <el-input
    v-else
    :model-value="model ? t('暂无查询权限') : ''"
    disabled
    :placeholder="t('暂无查询权限')"
  />
  <p v-if="error" class="field-error">{{ t(error) }}</p>
</template>
