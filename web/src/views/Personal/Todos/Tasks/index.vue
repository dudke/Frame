<script setup lang="ts">
import { h, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import { createUuid } from '@/api/Common/uuid'
import type { Row } from '@/api/Common/admin'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoList } from '@/api/Personal/Todos/Shared/types'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import { accountRequests } from '@/views/Personal/Shared/accountResource'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
import { defaultTodoList } from '../Shared/preference'

const router = useRouter()
const { auth, busy, error, run } = useAccountWork()
const lists = ref<TodoList[]>([])
const listId = ref('')
const keyword = ref('')
const quick = ref('')
const pinned = ref(false)
const quickOptions = [
      { key: 'due-soon', label: '快逾期', icon: 'calendar' },
      { key: 'overdue-week', label: '近七天逾期', icon: 'calendar' },
      { key: 'overdue', label: '已逾期', icon: 'warning' },
      { key: 'no-deadline', label: '未设截止', icon: 'calendar' },
      { key: 'high-priority', label: '高优先级', icon: 'flag' },
    ]
const module: Module = {
  resource: 'todos-tasks', title: '我的待办', description: '', group: '个人空间', readonly: true, fields: [],
  queryFields: [{ key: 'createdAt' }],
  columns: [
    { key: 'title', label: '标题', width: 240 },
    { key: 'status', label: '状态', width: 100 },
    { key: 'priority', label: '优先级', width: 95 },
    { key: 'listName', label: '所属清单', width: 145 },
    { key: 'createdAt', label: '创建时间', format: 'date', width: 175 },
    { key: 'dueAt', label: '截止时间', format: 'date', width: 175 },
    { key: 'notes', label: '备注', width: 220 },
  ],
}
function overdue(row: Row) {
  return row.status === 'open' && !row.archived && !!row.dueAt && Date.parse(String(row.dueAt)) < Date.now()
}
function open(id: string) {
  void router.push({ name: 'todos-detail', params: { id } })
}
async function action(row: Row, command: string) {
  await run(async () => {
    await tasksApi.action({ id: row.id, version: Number(row.version) }, command, createUuid())
    await state.load()
  })
}
const state = useResourceList(module, {
  organizationScope: false,
  initialize: async () => {
    lists.value = await tasksApi.lists()
    const preferred = defaultTodoList(auth.profile?.user.id)
    if (lists.value.some(list => list.id === preferred)) listId.value = preferred
  },
  requests: {
    ...accountRequests('/personal/todos/tasks'),
    page: async (query, signal) => {
      const filters = [...(query.filters || [])]
      if (quick.value === 'no-deadline') filters.push({ field: 'dueAt', operator: 'isNull', values: [] })
      const params = new URLSearchParams({
        page: String(query.page), pageSize: String(query.pageSize), archived: 'false',
      })
      if (keyword.value.trim()) params.set('keyword', keyword.value.trim())
      if (filters.length) params.set('filters', JSON.stringify(filters))
      if (listId.value) params.set('listId', listId.value)
      if (pinned.value) params.set('pinnedOnly', 'true')
      if (quick.value === 'no-deadline') params.set('status', 'open')
      else if (quick.value === 'high-priority') params.set('priority', '3')
      else if (quick.value) params.set('quick', quick.value)
      const result = await tasksApi.list(params, signal)
      const names = new Map(lists.value.map(list => [list.id, list.name]))
      return { ...result, page: query.page, pageSize: query.pageSize,
        items: result.items.map(row => ({ ...row, listName: names.get(row.listId || '') || t('未分类') })),
      }
    },
  },
  format: (value, col) => col.key === 'status'
    ? t(value === 'completed' ? '已完成' : '未完成')
    : col.key === 'priority' ? t(['未设置', '低优先级', '中优先级', '高优先级'][Number(value)] || '未设置') : undefined,
  cell: (row, column) => {
    if (column.key === 'title') return h(ElButton, { link: true, type: 'primary', onClick: () => open(row.id) },
      () => [row.isPinned ? h(AppIcon, { name: 'flag', size: 14 }) : null, String(row.title)])
    if (column.key === 'status' && overdue(row)) return h('strong', { class: 'todo-late' }, t('已逾期'))
  },
  canRow: action => action !== 'detail',
  actionWidth: 130,
  actions: row => {
    const done = row.status === 'completed'
    const command = done ? 'reopen' : 'complete'
    const buttons = []
    if (auth.can('todos-tasks:update')) buttons.push(h(ElButton, {
      link: true, type: 'warning', disabled: busy.value, onClick: () => action(row, row.isPinned ? 'unpin' : 'pin'),
    }, () => [h(AppIcon, { name: 'flag', size: 15 }), t(row.isPinned ? '取消置顶' : '置顶')]))
    if (auth.can('todos-tasks:' + command)) buttons.push(h(ElButton, {
      link: true, type: done ? 'primary' : 'success', disabled: busy.value, onClick: () => action(row, command),
    }, () => [h(AppIcon, { name: done ? 'refresh' : 'check', size: 15 }), t(done ? '重开' : '完成')]))
    return buttons
  },
})
function selectQuick(key: string) {
  quick.value = quick.value === key ? '' : key
  state.search()
}
function reset() {
  keyword.value = ''
  quick.value = ''
  pinned.value = false
  const preferred = defaultTodoList(auth.profile?.user.id)
  listId.value = lists.value.some(list => list.id === preferred) ? preferred : ''
}
</script>

<template>
  <ResourceList :state="state" fixed-query-fields @reset="reset">
    <template #query-conditions>
      <el-input v-model="keyword" clearable :placeholder="t('搜索标题或备注')" :aria-label="t('搜索标题或备注')" @keyup.enter="state.search()" @clear="state.search()" />
      <el-select v-model="listId" :aria-label="t('所属清单')" @change="state.search()">
        <el-option :label="t('全部清单')" value="" />
        <el-option v-for="list in lists" :key="list.id" :label="list.name" :value="list.id" />
      </el-select>
    </template>
    <template #context>
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <div class="todo-quick">
        <el-button size="small" :type="pinned ? 'primary' : 'default'" :aria-pressed="pinned" @click="pinned = !pinned; state.search()">
          <AppIcon name="flag" :size="15" />{{ t('只看置顶') }}
        </el-button>
        <el-button v-for="option in quickOptions" :key="option.key" size="small" :type="quick === option.key ? 'primary' : 'default'" :aria-pressed="quick === option.key" @click="selectQuick(option.key)">
          <AppIcon :name="option.icon" :size="15" />{{ t(option.label) }}
        </el-button>
      </div>
    </template>
  </ResourceList>
</template>

<style scoped>
.todo-quick{display:flex;gap:8px;overflow-x:auto;padding:10px 0}
.todo-quick .el-button{margin:0}
:deep(.todo-late){color:var(--el-color-danger)}
</style>
