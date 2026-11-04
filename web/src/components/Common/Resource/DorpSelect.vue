<!-- 按编码绑定的远程下拉及名称回显。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
// 统一远程下拉 名称展示 编码绑定 分页搜索并精确回显已选值
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { optionsApi } from '@/api/Common/options'
import { t } from '@/i18n'
import { runtimeSettings } from '@/stores/appearance'
interface Option {
  id: string
  code: string
  name: string
  disabled?: boolean
}
const props = defineProps<{ resource: string; placeholder?: string; clearable?: boolean; showCode?: boolean; organizationId?: string; disabled?: boolean; loginOrganization?: boolean; refreshKey?: number; consumer?: string; action?: 'create' | 'update' | 'read' | 'move'; valueMode?: 'id' | 'code' }>()
const model = defineModel<string | null>({ default: null })
const rows = ref<Option[]>([])
const chosen = ref<Option | null>(null)
const echoLoading = ref(false)
const loading = ref(false)
const error = ref('')
const more = ref(false), page = ref(1), keyword = ref('')
let abort: AbortController | null = null
let echoAbort: AbortController | null = null
let pendingKeyword: string | null = null
const valueOf = (row: Option) => props.valueMode === 'id' ? row.id : row.code
// 选中标签直接根据当前数据计算 避免组件缓存临时加载文案
const selectedName = computed(() => {
  const known = rows.value.find(row => valueOf(row) === model.value)
    || (chosen.value && valueOf(chosen.value) === model.value ? chosen.value : null)
  if (known) return props.resource.startsWith('enum-') ? t(known.name) : known.name
  return t(echoLoading.value || loading.value ? '加载中' : '关联数据不可用')
})
const options = computed<Option[]>(() => {
  const values = [...rows.value]
  if (model.value && !values.some(row => valueOf(row) === model.value)) {
    if (chosen.value && valueOf(chosen.value) === model.value) values.unshift(chosen.value)
    else if (!echoLoading.value && !loading.value)
      values.unshift({ id: props.valueMode === 'id' ? model.value : '', code: model.value, name: t('关联数据不可用'), disabled: true })
  }
  return values
})
// 应用查询条件并加载匹配数据
async function search(value = '', append = false) {
  if (loading.value && (append || pendingKeyword === value)) return
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  pendingKeyword = value
  error.value = ''
  try {
    const nextPage = append ? page.value + 1 : 1
    const pageSize = Math.min(50, runtimeSettings.value?.maxPageSize || 50)
    const result = await optionsApi.get(props.resource, { keyword: value, page: nextPage, pageSize, consumer: props.consumer, action: props.action }, props.loginOrganization, props.organizationId)
    if (current.signal.aborted || current !== abort) return
    rows.value = append ? [...rows.value, ...result] : result
    page.value = nextPage; keyword.value = value; more.value = result.length === pageSize
    const selected = rows.value.find((row) => valueOf(row) === model.value)
    if (selected) chosen.value = selected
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
  () => [props.resource, props.organizationId, props.refreshKey, props.loginOrganization, props.consumer, props.action, props.valueMode],
  () => {
    abort?.abort()
    loading.value = false
    pendingKeyword = null
    rows.value = []
    chosen.value = null
    keyword.value = ''
    page.value = 1
    more.value = false
    error.value = ''
  },
  { immediate: true },
)
watch(
  () => [props.resource, props.organizationId, props.refreshKey, props.loginOrganization, props.consumer, props.action, props.valueMode, model.value],
  async () => {
    echoAbort?.abort()
    const current = new AbortController()
    echoAbort = current
    echoLoading.value = false
    chosen.value = null
    if (!model.value) {
      chosen.value = null
      return
    }
    const known = rows.value.find((row) => valueOf(row) === model.value)
    if (known) {
      chosen.value = known
      return
    }
    echoLoading.value = true
    try {
      const result = await optionsApi.get(props.resource, { ...(props.valueMode === 'id' ? { ids: [model.value] } : { code: model.value }), pageSize: 1, consumer: props.consumer, action: props.action }, props.loginOrganization, props.organizationId)
      if (!current.signal.aborted && echoAbort === current) chosen.value = result[0] || null
    } catch (cause) {
      if (!current.signal.aborted)
        error.value = cause instanceof Error ? cause.message : t('选项读取失败')
    } finally {
      if (echoAbort === current) echoLoading.value = false
    }
  },
  { immediate: true },
)
onBeforeUnmount(() => {
  abort?.abort()
  echoAbort?.abort()
})
</script>
<template>
  <div class="dorp-select">
    <el-select
      v-model="model"
      :disabled="disabled"
      filterable
      remote
      :clearable="clearable !== false"
      :remote-method="(value: string) => search(value)"
      @visible-change="(visible: boolean) => { if (visible && !loading) void search(keyword) }"
      :loading="loading || echoLoading"
      :placeholder="t(placeholder || '搜索名称或编码')"
    >
      <template #label>{{ selectedName }}</template>
      <el-option
        v-for="row in options"
        :key="row.code"
        :value="valueOf(row)"
        :disabled="row.disabled"
        :label="resource.startsWith('enum-') ? t(row.name) : row.name"
        ><span>{{ row.name }}</span
        ><span v-if="showCode !== false && row.id && !(resource === 'note-notebooks' && row.code === '0')" class="option-code">{{ row.code }}</span></el-option
      >
      <template #footer v-if="more"><el-button class="action-reset" text :loading="loading" @click="search(keyword, true)"><AppIcon name="refresh" :size="16" />{{ t('加载更多') }}</el-button></template>
    </el-select>
    <p v-if="error" class="field-error">{{ t(error) }}</p>
  </div>
</template>
