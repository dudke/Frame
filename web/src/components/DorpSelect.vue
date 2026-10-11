<script setup lang="ts">
import AppIcon from '@/components/AppIcon.vue'
// 统一远程下拉 名称展示 编码绑定 支持分页及已选值回显
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { request } from '@/api/client'
import type { Page } from '@/api/admin'
import { t } from '@/i18n'
interface Option {
  id: string
  code: string
  name: string
}
const props = defineProps<{ resource: string; disabled?: boolean }>()
const model = defineModel<string | null>({ default: null })
const rows = ref<Option[]>([])
const chosen = ref<Option | null>(null)
const echoLoading = ref(false)
const loading = ref(false)
const error = ref('')
const keyword = ref('')
const page = ref(1)
const total = ref(0)
const loaded = ref(0)
let abort: AbortController | null = null
let echoAbort: AbortController | null = null
const options = computed(() => {
  const values = [...rows.value]
  if (model.value && !values.some((row) => row.code === model.value))
    values.unshift(
      chosen.value?.code === model.value
        ? chosen.value
        : { id: '', code: model.value, name: t(echoLoading.value ? '加载中' : '关联数据不可用') },
    )
  return values
})
async function search(value = '', more = false) {
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  error.value = ''
  const nextPage = more ? page.value + 1 : 1
  keyword.value = value
  try {
    const params = new URLSearchParams({ keyword: value, page: String(nextPage) })
    const result = await request<Page<Option>>(
      '/dorp/' + encodeURIComponent(props.resource) + '?' + params,
      { signal: current.signal },
    )
    if (current.signal.aborted || current !== abort) return
    rows.value = more
      ? [...rows.value, ...result.items].filter(
          (row, index, all) => all.findIndex((item) => item.code === row.code) === index,
        )
      : result.items
    page.value = nextPage
    total.value = result.total
    loaded.value = more ? loaded.value + result.items.length : result.items.length
    const selected = rows.value.find((row) => row.code === model.value)
    if (selected) chosen.value = selected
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
    chosen.value = null
    total.value = 0
    loaded.value = 0
    void search()
  },
  { immediate: true },
)
watch(
  () => [props.resource, model.value],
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
    const known = rows.value.find((row) => row.code === model.value)
    if (known) {
      chosen.value = known
      return
    }
    echoLoading.value = true
    try {
      const params = new URLSearchParams({ code: model.value })
      const result = await request<Page<Option>>(
        '/dorp/' + encodeURIComponent(props.resource) + '?' + params,
        { signal: current.signal },
      )
      if (!current.signal.aborted && echoAbort === current) chosen.value = result.items[0] || null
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
      clearable
      :remote-method="search"
      :loading="loading"
      :placeholder="t('搜索名称或编码')"
    >
      <el-option v-for="row in options" :key="row.code" :value="row.code" :label="row.name"
        ><span>{{ row.name }}</span
        ><span v-if="row.id" class="option-code">{{ row.code }}</span></el-option
      >
      <template #footer
        ><el-button
          v-if="loaded < total"
          type="primary"
          link
          :loading="loading"
          @click.stop="search(keyword, true)"
          ><AppIcon name="plus" :size="16" />{{ t('加载更多') }}</el-button
        ></template
      >
    </el-select>
    <p v-if="error" class="field-error">{{ t(error) }}</p>
  </div>
</template>
