<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, h, onMounted, onBeforeUnmount, ref } from 'vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

import { ElMessageBox } from 'element-plus'
import TodoEditor from '../Shared/TodoEditor.vue'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoTask, TodoList, TodoChild, TodoReminder } from '@/api/Personal/Todos/Shared/types'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
const { auth, busy, error, run } = useAccountWork()
const now = ref(Date.now())
let deadlineTimer: ReturnType<typeof setInterval> | undefined
onMounted(() => { deadlineTimer = setInterval(() => { now.value = Date.now() }, 1000) })
onBeforeUnmount(() => { clearInterval(deadlineTimer) })
function overdue(row: Row) {
  return row.status === 'open' && !row.archived && !!row.dueAt && new Date(String(row.dueAt)).getTime() < now.value
}
function todoRowClass({ rowData }: { rowData: Row }) { return overdue(rowData) ? 'todo-overdue' : '' }
const lists = ref<TodoList[]>([]),
  editor = ref(false),
  selected = ref<TodoTask>(),
  children = ref<TodoChild[]>([]),
  quickTitle = ref(''),
  quickRequest = ref(createUuid())
const reminderOpen = ref(false),
  reminders = ref<TodoReminder[]>([]),
  reminderPage = ref(1),
  reminderTotal = ref(0),
  unread = ref(0)
const module: Module = {
  resource: 'todos-tasks',
  title: '我的待办',
  description: '',
  group: '个人空间',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'title' }, { key: 'status' }, { key: 'dueAt' }],
  columns: [
    { key: 'title', label: '标题', width: 260 },
    { key: 'status', label: '状态', width: 100 },
    { key: 'priority', label: '优先级', width: 100 },
    { key: 'listName', label: '所属清单', width: 150 },
    { key: 'dueAt', label: '截止时间', format: 'date', width: 180 },
    { key: 'remindAt', label: '提醒时间', format: 'date', width: 180 },
    { key: 'archived', label: '已归档', width: 100 },
  ],
}
const requests = accountRequests('/personal/todos/tasks')
const state = useResourceList(module, {
  organizationScope: false,
  detailFromServer: true,
  maxPageSize: 100,
  initialize: async () => {
    lists.value = await tasksApi.lists()
  },
  requests: {
    ...requests,
    fields: async () =>
      (await requests.fields()).map((f) => ({
        ...f,
        choices:
          f.key === 'status'
            ? [
                { label: t('进行中'), value: 'open' },
                { label: t('已完成'), value: 'completed' },
              ]
            : f.key === 'priority'
              ? ['普通', '低', '中', '高'].map((label, value) => ({
                  label: t(label),
                  value: String(value),
                }))
              : f.choices,
      })),
    page: async (q, signal) => {
      const data = await requests.page(q, signal)
      return {
        ...data,
        items: data.items.map((r) => ({
          ...r,
          listName: lists.value.find((l) => l.id === r.listId)?.name || t('未分类'),
        })),
      }
    },
    get: async (id) => {
      const d = await tasksApi.detail(id)
      return {
        ...d.task,
        listName: lists.value.find((l) => l.id === d.task.listId)?.name || t('未分类'),
      } as unknown as Row
    },
  },
  format: (value, col) =>
    col.key === 'status'
      ? t(value === 'completed' ? '已完成' : '进行中')
      : col.key === 'priority'
        ? t(['普通', '低', '中', '高'][Number(value)] || '普通')
        : col.key === 'archived'
          ? t(value ? '是' : '否')
          : undefined,
  actionWidth: 245,
  cell: (row, column) => column.key === 'status' && overdue(row)
    ? h('span', { class: 'todo-overdue-label', role: 'status' }, t('已逾期'))
    : undefined,
  actions: (row) => [
    ...(auth.can('todos-tasks:update')
      ? [h(ElButton, { link: true, type: 'primary', onClick: () => detail(row) }, () => [h(AppIcon,{name:'edit',size:15}),t('编辑')])]
      : []),
    ...['complete', 'reopen', 'archive', 'unarchive', 'delete']
      .filter(
        (a) =>
          auth.can('todos-tasks:' + a) &&
          (a === 'complete'
            ? row.status !== 'completed'
            : a === 'reopen'
              ? row.status === 'completed'
              : a === 'archive'
                ? !row.archived
                : a === 'unarchive'
                  ? !!row.archived
                  : true),
      )
      .map((a) =>
        h(
          ElButton,
          {
            link: true,
            type: a === 'delete' ? 'danger' : 'primary',
            disabled: busy.value,
            onClick: () => action(row, a),
          },
          () =>
            [h(AppIcon,{name:'delete',size:15}),t(
              (
                {
                  complete: '完成',
                  reopen: '重新打开',
                  archive: '归档',
                  unarchive: '取消归档',
                  delete: '删除',
                } as Record<string, string>
              )[a]!,
            )],
        ),
      ),
  ],
})
const overdueCount = computed(() => state.rows.value.filter(overdue).length)
async function load() {
  await state.load()
}
function renewRequest() {
  quickRequest.value = createUuid()
}
async function detail(row: Row) {
  await run(
    () => tasksApi.detail(row.id),
    (data) => {
      selected.value = data.task
      children.value = data.children
      editor.value = true
    },
  )
}
function create() {
  selected.value = undefined
  children.value = []
  editor.value = true
}
async function saved() {
  editor.value = false
  await load()
}
async function quickAdd() {
  if (!quickTitle.value.trim() || busy.value) return
  await run(async () => {
    await tasksApi.save('', {
      clientRequestId: quickRequest.value,
      version: 0,
      title: quickTitle.value,
      notes: '',
      listId: null,
      priority: 0,
      dueAt: null,
      remindAt: null,
      children: [],
    })
    quickTitle.value = ''
    renewRequest()
    await load()
  })
}
async function action(row: Row, operation: string) {
  if (operation === 'delete') {
    try {
      await ElMessageBox.confirm(t('确认删除此待办？'), t('提示'))
    } catch {
      return
    }
  }
  await run(async () => {
    await tasksApi.action(row as unknown as TodoTask, operation, createUuid())
    await load()
  })
}
async function loadReminders() {
  await run(
    () => tasksApi.reminders(reminderPage.value),
    (data) => {
      reminders.value = data.items
      reminderTotal.value = data.total
      unread.value = data.unread
      reminderOpen.value = true
    },
  )
}
async function readReminder(id: string) {
  await run(async () => {
    await tasksApi.read(id)
    const d = await tasksApi.reminders(reminderPage.value)
    reminders.value = d.items
    unread.value = d.unread
  })
}
</script>
<template>
  <ResourceList :state="state" :row-class="todoRowClass">
    <template #after-query
      ><el-button class="action-create" v-if="auth.can('todos-tasks:create')" type="success" @click="create"><AppIcon name="plus" :size="16" />{{
        t('新增')
      }}</el-button
      ><el-button v-if="auth.can('todos-tasks:reminders')" @click="loadReminders"><AppIcon name="arrow" :size="16" />{{
        t('待办提醒')
      }}</el-button></template
    >
    <template #context
      ><el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-alert v-if="overdueCount" :title="t('当前页有 {0} 项待办超过截止时间，请及时处理', [overdueCount])" type="error" show-icon :closable="false" />
      <div v-if="auth.can('todos-tasks:create')" class="quick-add">
        <el-input
          v-model="quickTitle"
          :placeholder="t('添加一件待办事项')"
          maxlength="200"
          clearable
          @input="renewRequest"
          @keyup.enter="quickAdd"
        /><el-button class="action-create"
          type="primary"
          :loading="busy"
          :disabled="!quickTitle.trim()"
          @click="quickAdd"
          ><AppIcon name="plus" :size="16" />{{ t('快速新增') }}</el-button
        >
      </div></template
    >
  </ResourceList>
  <el-dialog
    align-center
    append-to-body
    :close-on-click-modal="false"
    v-model="editor"
    :title="t(selected ? '待办详情' : '新增待办')"
    width="min(640px, 95vw)"
    destroy-on-close
    ><TodoEditor v-if="editor" :task="selected" :children="children" :lists="lists" @saved="saved"
  /></el-dialog>
  <el-drawer v-model="reminderOpen" :title="t('个人提醒') + ' · ' + unread" size="440px"
    ><el-alert
      :title="t('设置待办的提醒时间后，到点会在这里显示站内提醒，可标记已读。')"
      type="info"
      :closable="false"
      style="margin-bottom: 16px" /><el-empty
      v-if="!reminders.length"
      :description="t('暂无提醒')" />
    <article v-for="row in reminders" :key="row.id" class="task">
      <div class="body">
        {{ row.title }}
        <p>{{ new Date(row.deliveredAt).toLocaleString() }}</p>
      </div>
      <el-button :disabled="!!row.readAt || busy" @click="readReminder(row.id)"><AppIcon name="arrow" :size="16" />{{
        t(row.readAt ? '已读' : '标记已读')
      }}</el-button>
    </article>
    <el-pagination
      v-model:current-page="reminderPage"
      :page-size="20"
      :total="reminderTotal"
      layout="prev,pager,next"
      @current-change="loadReminders"
  /></el-drawer>
</template>
<style scoped>
:deep(.todo-overdue), :deep(.todo-overdue .el-table-v2__row-cell) {
  background: var(--el-color-danger-light-9);
}
:deep(.todo-overdue-label) { color: var(--el-color-danger); font-weight: 600; }
.quick-add {
  padding: 18px 20px !important;
  margin: 0 0 8px;
  border-bottom: 1px solid var(--el-border-color-lighter);
  background: var(--el-fill-color-extra-light);
  border-radius: 12px 12px 0 0;
}
.quick-add :deep(.el-input__wrapper) {
  min-height: 40px;
  border-radius: 9px;
  background: var(--el-bg-color);
}
.quick-add > .el-button {
  min-height: 40px;
  border-radius: 9px;
}

.quick-add {
  display: flex;
  gap: 12px;
  padding: 16px 0;
}
.quick-add .el-input {
  max-width: 560px;
}
.task {
  display: flex;
  gap: 12px;
  padding: 14px 0;
  border-bottom: 1px solid var(--el-border-color-light);
}
.body {
  flex: 1;
}
.body p {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
</style>
