<script setup lang="ts">
import AppIcon from '@/components/AppIcon.vue'
// 历史保存在当前组织库 详情展示当时的源码而非当前文件
import { onMounted, ref } from 'vue'
import { language, t } from '@/i18n'
import { request } from '@/api/client'
import type { Page, FieldDefinition, FieldFilter } from '@/api/admin'
import { useAuthStore } from '@/stores/auth'
import CodePreview, { type GeneratedFile } from './CodePreview.vue'
import FieldQuery from './FieldQuery.vue'
const emit = defineEmits<{ add: [] }>()
interface HistoryRecord {
  id: string
  tableName: string
  description: string
  action: string
  status: string
  createMenu: boolean
  createdAt: string
  createdByUserId: string
  error: string
}
interface HistoryDetail {
  record: HistoryRecord
  input: Record<string, unknown>
  files: GeneratedFile[]
}
const auth = useAuthStore()
const records = ref<HistoryRecord[]>([])
const page = ref(1)
const total = ref(0)
const pageSize = Math.min(20, auth.settings?.maxPageSize || 20)
const loading = ref(false)
const filters = ref<FieldFilter[]>([])
const selected = ref<Set<string>>(new Set())
const queryFields: FieldDefinition[] = [
  { key: 'tableName', label: '表名称', type: 'text', searchable: true, importable: false },
  { key: 'description', label: '中文名称', type: 'text', searchable: true, importable: false },
  {
    key: 'status',
    label: '状态',
    type: 'text',
    searchable: true,
    importable: false,
    choices: [
      { label: '进行中', value: 'running' },
      { label: '成功', value: 'success' },
      { label: '失败', value: 'failed' },
    ],
  },
  {
    key: 'action',
    label: '操作类型',
    type: 'text',
    searchable: true,
    importable: false,
    choices: [
      { label: '预览', value: 'preview' },
      { label: '生成代码', value: 'generate' },
    ],
  },
  { key: 'createMenu', label: '生成菜单', type: 'boolean', searchable: true, importable: false },
  { key: 'createdAt', label: '操作时间', type: 'date', searchable: true, importable: false },
]
function search(value: FieldFilter[]) {
  filters.value = value
  page.value = 1
  void load()
}
function select(id: string, checked: boolean) {
  const next = new Set(selected.value)
  if (checked) next.add(id)
  else next.delete(id)
  selected.value = next
}
const error = ref('')
const visible = ref(false)
const detail = ref<HistoryDetail | null>(null)
const detailLoading = ref(false)
const detailError = ref('')
let loadVersion = 0
let detailVersion = 0
function label(value: string) {
  return t(
    (
      {
        preview: '预览',
        generate: '生成代码',
        running: '进行中',
        success: '成功',
        failed: '失败',
      } as Record<string, string>
    )[value] || value,
  )
}
async function load() {
  const version = ++loadVersion
  loading.value = true
  error.value = ''
  try {
    const params = new URLSearchParams({ page: String(page.value), pageSize: String(pageSize) })
    if (filters.value.length) params.set('filters', JSON.stringify(filters.value))
    const result = await request<Page<HistoryRecord>>('/code-generator/history?' + params)
    if (version !== loadVersion) return
    records.value = result.items
    selected.value = new Set()
    total.value = result.total
  } catch (cause) {
    if (version === loadVersion)
      error.value = cause instanceof Error ? cause.message : t('历史记录读取失败')
  } finally {
    if (version === loadVersion) loading.value = false
  }
}
async function reload() {
  page.value = 1
  await load()
}
async function open(record: HistoryRecord) {
  const version = ++detailVersion
  visible.value = true
  detail.value = null
  detailLoading.value = true
  detailError.value = ''
  try {
    const result = await request<HistoryDetail>('/code-generator/history/' + record.id)
    if (version === detailVersion) detail.value = result
  } catch (cause) {
    if (version === detailVersion)
      detailError.value = cause instanceof Error ? cause.message : t('历史记录读取失败')
  } finally {
    if (version === detailVersion) detailLoading.value = false
  }
}
onMounted(load)
defineExpose({ reload })
</script>
<template>
  <section>
    <FieldQuery
      :fields="queryFields.slice(0, 3)"
      :available-fields="queryFields"
      :preference-key="`frame.query.fields:${auth.profile?.user.id}:${auth.profile?.organizationId}:code-generator`"
      @search="search"
    >
      <template #after-query
        ><el-button type="primary" @click="emit('add')"
          ><AppIcon name="plus" :size="16" />{{ t('添加') }}</el-button
        ></template
      >
      <template #actions
        ><el-button type="info" :loading="loading" @click="load"
          ><AppIcon name="refresh" :size="16" />{{ t('刷新列表') }}</el-button
        ></template
      >
    </FieldQuery>
    <div class="content-card generator-history-list">
      <h3>{{ t('预览与生成历史') }}</h3>
      <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
      <div v-loading="loading" class="schema-scroll">
        <table v-resizable-columns="'generation-history'" class="schema-table history-table">
          <thead>
            <tr>
              <th>
                <el-checkbox
                  :model-value="!!records.length && selected.size === records.length"
                  :indeterminate="selected.size > 0 && selected.size < records.length"
                  :aria-label="t('全选当前页')"
                  @update:model-value="
                    selected = new Set($event ? records.map((record) => record.id) : [])
                  "
                />
              </th>
              <th>{{ t('序号') }}</th>
              <th>{{ t('操作时间') }}</th>
              <th>{{ t('表名称') }}</th>
              <th>{{ t('中文名称') }}</th>
              <th>{{ t('操作') }}</th>
              <th>{{ t('状态') }}</th>
              <th>{{ t('生成菜单') }}</th>
              <th>{{ t('操作') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(record, index) in records" :key="record.id">
              <td>
                <el-checkbox
                  :model-value="selected.has(record.id)"
                  :aria-label="t('选择记录')"
                  @update:model-value="select(record.id, Boolean($event))"
                />
              </td>
              <td>{{ (page - 1) * pageSize + index + 1 }}</td>
              <td>{{ new Date(record.createdAt).toLocaleString(language, { hour12: false }) }}</td>
              <td>{{ record.tableName || '—' }}</td>
              <td>{{ record.description || '—' }}</td>
              <td>{{ label(record.action) }}</td>
              <td>{{ label(record.status) }}</td>
              <td>{{ t(record.createMenu ? '是' : '否') }}</td>
              <td>
                <el-button link type="primary" @click="open(record)"
                  ><AppIcon name="search" :size="16" />{{ t('查看代码') }}</el-button
                >
              </td>
            </tr>
            <tr v-if="!records.length && !loading">
              <td colspan="9">{{ t('暂无历史记录') }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <el-pagination
        v-model:current-page="page"
        :page-size="pageSize"
        :total="total"
        layout="total, prev, pager, next"
        @current-change="load"
      />
    </div>
  </section>
  <el-dialog
    v-model="visible"
    :title="t('历史代码详情')"
    width="95%"
    top="4vh"
    @closed="detailVersion++"
  >
    <div v-loading="detailLoading">
      <el-alert v-if="detailError" :title="t(detailError)" type="error" :closable="false" />
      <template v-if="detail">
        <p>
          {{ detail.record.description }} · {{ detail.record.tableName }} ·
          {{ label(detail.record.action) }} · {{ label(detail.record.status) }}
        </p>
        <el-alert
          v-if="detail.record.error"
          :title="t(detail.record.error)"
          type="error"
          :closable="false"
        />
        <CodePreview :files="detail.files" />
        <details>
          <summary>{{ t('操作时的表结构') }}</summary>
          <pre class="code-preview">{{ JSON.stringify(detail.input, null, 2) }}</pre>
        </details>
      </template>
    </div>
  </el-dialog>
</template>
