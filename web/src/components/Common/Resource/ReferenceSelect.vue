<!-- 关联记录远程选择及回显。 -->
<script setup lang="ts">
import { t } from '@/i18n'

import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { adminApi, type Id, type Row } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import { managementPermission } from '@/api/Common/management-context'
import { organizationOptions } from '@/api/Common/management-context'
import { buildTree } from '@/components/Common/tree'

const props = defineProps<{
  labelKey?: string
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
let pendingKeyword: string | null = null
const canRead = computed(() =>
  managementPermission(`${props.resource}:read`, auth.can, !!auth.profile?.isAdministrator),
)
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
const menuTree = computed(() => buildTree(options.value))
// 应用查询条件并加载匹配数据
async function search(keyword = '') {
  if (!canRead.value) return
  if (loading.value && pendingKeyword === keyword) return
  if (props.resource === 'organizations' && organizationOptions.value.length) {
    rows.value = organizationOptions.value.filter(item=>item.name.includes(keyword)).map(item=>({id:item.id,name:item.name,enabled:true}))
    return
  }
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  pendingKeyword = keyword
  error.value = ''
  try {
    const response = await adminApi.page(
      props.resource,
      {
        page: 1,
        pageSize: Math.min(props.resource === 'menus' ? 1000 : 100, auth.settings?.maxPageSize || 100),
        filters: keyword
          ? [
              {
                field: props.labelKey || 'name',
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
      if (props.resource === 'menus') {
        const size = Math.min(1000, auth.settings?.maxPageSize || 100)
        for (let page = 2; rows.value.length < response.total; page++) {
          const next = await adminApi.page('menus', { page, pageSize: size }, current.signal)
          if (current.signal.aborted || abort !== current || !next.items.length) break
          rows.value.push(...next.items)
        }
      }
      const selected = rows.value.find((item) => item.id === model.value)
      if (selected) chosen.value = selected
    }
  } catch (cause) {
    if (!current.signal.aborted)
      error.value = cause instanceof Error ? cause.message : t('选项读取失败')
  } finally {
    if (abort === current) {
      loading.value = false
      pendingKeyword = null
    }
  }
}
watch(
  () => [props.resource, canRead.value],
  () => {
    abort?.abort()
    loading.value = false
    pendingKeyword = null
    rows.value = []
    error.value = ''
    // 已选名称独立回显，菜单树和候选记录在展开时读取。
    if (props.resource === 'organizations' && organizationOptions.value.length) void search()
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
  <el-cascader v-if="canRead && resource === 'menus'" v-model="model"
    :options="menuTree" :props="{ value: 'id', label: 'label', children: 'children', emitPath: false, checkStrictly: true }"
    :disabled="disabled" clearable filterable :show-all-levels="true"
    :placeholder="t(loading ? '加载中' : '上级菜单')"
    @visible-change="(visible: boolean) => { if (visible && !rows.length && !loading) void search() }"
    style="width:100%" />
  <el-select
    v-else-if="canRead"
    v-model="model"
    :disabled="disabled"
    clearable
    filterable
    remote
    :remote-method="search"
    @visible-change="(visible: boolean) => { if (visible && !loading) void search() }"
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
