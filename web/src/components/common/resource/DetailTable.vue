<!-- 主子表明细查询、分页及列交互。 -->
<script setup lang="ts">
// 主表详情中的子表列表 复用字段查询并由后端固定主表范围
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { language, t } from '@/i18n'
import { adminApi, type FieldDefinition, type FieldFilter, type Row } from '@/api/common/admin'
import type { Column, Module } from '@/components/common/resource/resource'
import { useAuthStore } from '@/stores/auth'
import {
  configureQueryFields,
  selectQueryFields,
  selectableQueryFields,
} from '@/components/common/resource/resource'
import FieldQuery from '@/components/common/resource/FieldQuery.vue'
import DorpSelect from '@/components/common/resource/DorpSelect.vue'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import { ElTable, ElTableColumn } from 'element-plus'
import { readWidths, saveWidths } from '@/components/common/table'

const props = defineProps<{
  resource: string
  masterId: string
  config: NonNullable<Module['detail']>
}>()
const auth = useAuthStore()
const widthKey = computed(() => `frame.columns:${auth.profile?.user.id}:${props.resource}:details`)
const columnWidths = ref(readWidths(widthKey.value))
// 调整当前表格列宽并保存偏好
function resizeColumn(
  newWidth: number,
  _oldWidth: number,
  column: { property?: string; type?: string },
) {
  const key = column.property || column.type
  if (!key) return
  columnWidths.value[key] = newWidth
  saveWidths(widthKey.value, columnWidths.value)
}
const rows = ref<Row[]>([])
const fields = ref<FieldDefinition[]>([])
const filters = ref<FieldFilter[]>([])
const columnFilters = ref<Record<string, FieldFilter[]>>({})
const openedColumnFilters = ref<Record<string, boolean>>({})
const page = ref(1)
const pageSize = ref(Math.min(20, auth.settings?.maxPageSize || 20))
const total = ref(0)
const loading = ref(false)
const error = ref('')
const selected = ref<Row[]>([])
let abort: AbortController | null = null
let version = 0
const availableFields = computed(() =>
  selectableQueryFields(
    configureQueryFields(fields.value, props.config.queryFields, props.config.fields).map(
      (field) =>
        field.dorp &&
        !field.dorp.startsWith('enum-') &&
        !auth.can(`${field.dorp}:read`) &&
        !auth.can(`${field.dorp}:dorp`)
          ? { ...field, dorp: undefined }
          : field,
    ),
  ),
)
const queryFields = computed(() =>
  selectQueryFields(availableFields.value, props.config.queryFields),
)
const effectiveFilters = computed(() => [
  ...filters.value.filter((filter) => !columnFilters.value[filter.field]?.length),
  ...Object.values(columnFilters.value).flat(),
])
const pageSizes = computed(() =>
  [...new Set([20, 50, 100, 200, pageSize.value])]
    .filter((size) => size <= (auth.settings?.maxPageSize || 20))
    .sort((a, b) => a - b),
)
// 读取字段对应的引用配置
function reference(key: string) {
  return availableFields.value.find((field) => field.key === key)?.dorp
}
// 按列定义格式化展示值
function format(row: Row, column: Column) {
  const value = row[column.key]
  if (value === null || value === undefined || value === '') return '—'
  if (column.format === 'date') {
    const date = new Date(String(value))
    return Number.isNaN(date.getTime())
      ? String(value)
      : date.toLocaleString(language.value, { hour12: false })
  }
  if (typeof value === 'boolean') return t(value ? '是' : '否')
  return String(value)
}
// 读取当前功能数据并更新加载状态
async function load() {
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.detailPage(
      props.resource,
      props.masterId,
      {
        page: page.value,
        pageSize: pageSize.value,
        filters: effectiveFilters.value,
      },
      current.signal,
    )
    if (current.signal.aborted || abort !== current) return
    rows.value = result.items
    total.value = result.total
    selected.value = []
    if (!rows.value.length && total.value > 0 && page.value > 1) {
      page.value = Math.ceil(total.value / pageSize.value)
      await load()
    }
  } catch (cause) {
    if (current.signal.aborted || abort !== current) return
    rows.value = []
    total.value = 0
    error.value = cause instanceof Error ? cause.message : t('数据读取失败')
  } finally {
    if (abort === current) loading.value = false
  }
}
// 应用查询条件并加载匹配数据
function search(value?: FieldFilter[]) {
  if (value) {
    filters.value = value
    columnFilters.value = {}
  }
  page.value = 1
  void load()
}
// 合并表头查询条件并刷新数据
function filterColumn(key: string, value: FieldFilter[]) {
  columnFilters.value = { ...columnFilters.value, [key]: value }
  search()
}
watch(
  () => [props.resource, props.masterId],
  async () => {
    const current = ++version
    abort?.abort()
    fields.value = []
    rows.value = []
    total.value = 0
    page.value = 1
    filters.value = []
    columnFilters.value = {}
    try {
      const result = await adminApi.detailFields(props.resource)
      if (current !== version) return
      fields.value = result
      await load()
    } catch (cause) {
      if (current === version)
        error.value = cause instanceof Error ? cause.message : t('数据读取失败')
    }
  },
  { immediate: true },
)
onBeforeUnmount(() => {
  version++
  abort?.abort()
})
</script>

<template>
  <div class="detail-editor">
    <strong>{{ t('明细') }}</strong>
    <FieldQuery
      v-if="fields.length"
      :fields="queryFields"
      :available-fields="availableFields"
      :preference-key="`frame.query.fields:${auth.profile?.user.id}:${auth.profile?.organizationId}:${resource}:details`"
      @search="search"
    >
      <template #actions>
        <el-button class="action-refresh" type="info" :loading="loading" :aria-label="t('刷新列表')" @click="load">
          <AppIcon name="refresh" :size="17" />
        </el-button>
      </template>
    </FieldQuery>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <el-table
      border
      v-loading="loading"
      :data="rows"
      row-key="id"
      max-height="440"
      @selection-change="selected = $event"
      @header-dragend="resizeColumn"
    >
      <el-table-column type="selection" width="46" />
      <el-table-column
        type="index"
        :label="t('序号')"
        width="80"
        :index="(index: number) => (page - 1) * pageSize + index + 1"
      />
      <el-table-column
        v-for="column in config.columns"
        :key="column.key"
        :prop="column.key"
        :label="t(column.label)"
        :min-width="column.width || 150"
        :width="columnWidths[column.key]"
      >
        <template #header>
          <div class="column-heading">
            <span>{{ t(column.label) }}</span>
            <el-popover
              v-if="availableFields.some((field) => field.key === column.key)"
              trigger="click"
              :width="430"
              @show="openedColumnFilters[column.key] = true"
              @hide="openedColumnFilters[column.key] = false"
            >
              <template #reference>
                <el-button
                  link
                  class="column-filter-trigger"
                  :type="columnFilters[column.key]?.length ? 'primary' : undefined"
                  :aria-label="`${t(column.label)} ${t('筛选')}`"
                  :title="t('筛选')"
                  ><AppIcon
                    name="filter"
                    :size="12"
                    :stroke-width="1.5"
                    :active="openedColumnFilters[column.key]"
                /></el-button>
              </template>
              <FieldQuery
                :initial-filters="columnFilters[column.key]"
                :fields="availableFields.filter((field) => field.key === column.key)"
                @search="filterColumn(column.key, $event)"
              />
            </el-popover>
          </div>
        </template>
        <template #default="{ row }">
          <DorpSelect
            v-if="reference(column.key)"
            :model-value="row[column.key]"
            :resource="reference(column.key)!"
            disabled
          />
          <span v-else>{{ format(row as Row, column) }}</span>
        </template>
      </el-table-column>
    </el-table>
    <div class="table-footer">
      <span>{{ t('共 {0} 条记录 · 已选 {1} 条', [total.toLocaleString(), selected.length]) }}</span>
      <el-pagination
        v-model:current-page="page"
        v-model:page-size="pageSize"
        :page-sizes="pageSizes"
        :total="total"
        layout="sizes, prev, pager, next, jumper"
        @size-change="search()"
        @current-change="load"
      />
    </div>
  </div>
</template>
