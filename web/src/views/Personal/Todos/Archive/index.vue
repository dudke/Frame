<script setup lang="ts">
import { h, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

const router = useRouter()
const keyword = ref('')
const status = ref('')
const shortcuts = [
  { key: 'open', label: '未完成', icon: 'todos-tasks' },
  { key: 'completed', label: '已完成', icon: 'check' },
]
let listNames = new Map<string, string>()
const module: Module = {
  resource: 'todos-tasks', title: '归档记录', description: '', group: '个人空间', readonly: true, fields: [],
  queryFields: [{ key: 'createdAt' }],
  columns: [
    { key: 'title', label: '标题', width: 240 },
    { key: 'status', label: '状态', width: 100 },
    { key: 'priority', label: '优先级', width: 95 },
    { key: 'listName', label: '所属清单', width: 145 },
    { key: 'createdAt', label: '创建时间', format: 'date', width: 175 },
    { key: 'completedAt', label: '完成时间', format: 'date', width: 175 },
    { key: 'notes', label: '备注', width: 220 },
  ],
}
const state = useResourceList(module, {
  organizationScope: false,
  initialize: async () => {
    listNames = new Map((await tasksApi.lists()).map(list => [list.id, list.name]))
  },
  requests: {
    ...accountRequests('/personal/todos/tasks'),
    page: async (query, signal) => {
      const params = new URLSearchParams({ page: String(query.page), pageSize: String(query.pageSize), archived: 'true' })
      if (keyword.value.trim()) params.set('keyword', keyword.value.trim())
      if (status.value) params.set('status', status.value)
      if (query.filters?.length) params.set('filters', JSON.stringify(query.filters))
      const result = await tasksApi.list(params, signal)
      return {
        ...result, page: query.page, pageSize: query.pageSize,
        items: result.items.map(row => ({ ...row, listName: listNames.get(row.listId || '') || t('未分类') })),
      }
    },
  },
  format: (value, column) => {
    if (column.key === 'status') return t(value === 'completed' ? '已完成' : '未完成')
    if (column.key === 'priority') return t(['未设置', '低优先级', '中优先级', '高优先级'][Number(value)] || '未设置')
  },
  cell: (row, column) => column.key === 'title' ? h(ElButton, {
    link: true, type: 'primary',
    onClick: () => router.push({ name: 'todos-detail', params: { id: row.id }, query: { from: 'archive' } }),
  }, () => String(row.title)) : undefined,
  canRow: action => action !== 'detail',
})
function selectStatus(value: string) {
  status.value = status.value === value ? '' : value
  state.search()
}
function reset() {
  keyword.value = ''
  status.value = ''
}
</script>

<template>
  <ResourceList :state="state" fixed-query-fields @reset="reset">
    <template #query-conditions>
      <el-input v-model="keyword" clearable :placeholder="t('搜索标题或备注')" :aria-label="t('搜索标题或备注')" @keyup.enter="state.search()" @clear="state.search()" />
    </template>
    <template #context>
      <div class="archive-filters">
        <el-button v-for="item in shortcuts" :key="item.key" size="small" :type="status === item.key ? 'primary' : 'default'" :aria-pressed="status === item.key" @click="selectStatus(item.key)">
          <AppIcon :name="item.icon" :size="15" />{{ t(item.label) }}
        </el-button>
      </div>
    </template>
  </ResourceList>
</template>

<style scoped>
.archive-filters{display:flex;gap:8px;padding:10px 0}
.archive-filters .el-button{margin:0}
</style>
