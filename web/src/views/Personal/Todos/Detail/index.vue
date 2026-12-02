<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { t } from '@/i18n'
import { createUuid } from '@/api/Common/uuid'
import { authenticatedBlob, download } from '@/api/Common/client'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoAttachment } from '@/api/Personal/Todos/Shared/types'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'

const route = useRoute(), router = useRouter()
const id = computed(() => String(route.params.id))
const { auth, busy, error, run } = useAccountWork(() => id.value)
const detail = ref<Awaited<ReturnType<typeof tasksApi.detail>>>()
const listName = ref('')
const imagePreview = ref('')
const priorityLabels = ['未设置', '低优先级', '中优先级', '高优先级']
const dates = [
  { key: 'startAt', label: '开始时间' },
  { key: 'dueAt', label: '截止时间' },
  { key: 'remindAt', label: '提醒时间' },
] as const
let archiveCommand: { key: string; requestId: string } | undefined

function closePreview() {
  if (imagePreview.value) URL.revokeObjectURL(imagePreview.value)
  imagePreview.value = ''
}
onBeforeUnmount(closePreview)
async function load() {
  const taskId = id.value
  closePreview()
  detail.value = undefined
  listName.value = ''
  await run(() => Promise.all([tasksApi.lists(), tasksApi.detail(taskId)]), ([lists, data]) => {
    listName.value = lists.find(list => list.id === data.task.listId)?.name || ''
    detail.value = data
  })
}
watch(id, load, { immediate: true })
function displayDate(value: string | null) {
  return value ? new Date(value).toLocaleString() : t('未设置')
}
function back() {
  const target = route.query.from === 'archive' ? '/personal/todos/archive'
    : route.query.from === 'dashboard' ? '/dashboard' : '/personal/todos/tasks'
  void router.push(target)
}
async function archive() {
  const data = detail.value
  if (!data || !auth.can('todos-tasks:archive')) return
  const row = data.task
  const command = row.archived ? 'unarchive' : 'archive'
  const key = row.id + ':' + row.version + ':' + command
  if (archiveCommand?.key !== key) archiveCommand = { key, requestId: createUuid() }
  const requestId = archiveCommand.requestId
  await run(() => tasksApi.action(row, command, requestId), () => {
    detail.value = { ...data, task: { ...row, archived: !row.archived, version: row.version + 1 } }
    archiveCommand = undefined
    ElMessage.success(t(row.archived ? '已取消归档' : '已归档'))
  })
}
function openAttachment(file: TodoAttachment) {
  const path = tasksApi.attachmentPath(id.value, file.id)
  if (/\.(png|jpe?g|gif|webp)$/i.test(file.fileName)) {
    void run(() => authenticatedBlob(path), blob => {
      closePreview()
      imagePreview.value = URL.createObjectURL(blob)
    })
  } else void run(() => download(path, file.fileName))
}
</script>

<template>
  <section class="todo-detail content-card" v-loading="busy">
    <header><h1>{{ t('待办详情') }}</h1><el-button @click="back"><AppIcon name="arrow" :size="16" />{{ t('返回') }}</el-button></header>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-button v-if="error && !detail" link type="primary" @click="load"><AppIcon name="refresh" :size="16" />{{ t('重新加载') }}</el-button>
    <template v-if="detail">
      <div class="todo-status">
        <el-tag>{{ listName || t('未分类') }}</el-tag>
        <el-tag :type="detail.task.status === 'completed' ? 'success' : 'info'">{{ t(detail.task.status === 'completed' ? '已完成' : '未完成') }}</el-tag>
        <el-tag v-if="detail.task.archived" type="info">{{ t('已归档') }}</el-tag>
      </div>
      <el-form label-position="top" class="todo-fields">
        <el-form-item class="wide" :label="t('标题')"><strong>{{ detail.task.title }}</strong></el-form-item>
        <el-form-item class="wide" :label="t('备注')"><div class="todo-notes">{{ detail.task.notes || t('暂无备注') }}</div></el-form-item>
        <div v-if="detail.attachments?.length" class="wide todo-files">
          <el-button v-for="file in detail.attachments" :key="file.id" link type="primary" :disabled="busy" @click="openAttachment(file)"><AppIcon name="download" :size="16" />{{ file.fileName }}</el-button>
        </div>
        <el-form-item :label="t('优先级')"><span>{{ t(priorityLabels[detail.task.priority] || '未设置') }}</span></el-form-item>
        <el-form-item v-for="field in dates" :key="field.key" :label="t(field.label)">
          <span>{{ displayDate(detail.task[field.key]) }}</span>
        </el-form-item>
        <el-form-item v-if="detail.children.length" class="wide" :label="t('子任务')">
          <div v-for="child in detail.children" :key="child.id" class="todo-child">{{ child.completed ? '✓' : '○' }} {{ child.title }}</div>
        </el-form-item>
      </el-form>
      <el-button v-if="auth.can('todos-tasks:archive')" type="warning" plain :disabled="busy" @click="archive"><AppIcon name="archive" :size="16" />{{ t(detail.task.archived ? '取消归档' : '归档') }}</el-button>
    </template>
    <el-dialog :model-value="!!imagePreview" :title="t('图片预览')" append-to-body @close="closePreview">
      <img v-if="imagePreview" :src="imagePreview" :alt="t('附件图片')" class="todo-preview" />
    </el-dialog>
  </section>
</template>

<style scoped>
.todo-detail{max-width:850px;margin:auto;padding:22px}
header,.todo-status{display:flex;align-items:center;gap:12px}
header{justify-content:space-between;margin-bottom:16px}h1{margin:0}.todo-status{margin:12px 0}
.todo-fields{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 18px}
.wide{grid-column:1/-1}.todo-notes{white-space:pre-wrap;overflow-wrap:anywhere}
.todo-preview{display:block;max-width:100%;max-height:70vh;margin:auto}
.todo-child{width:100%;margin-bottom:8px}.todo-files{margin-bottom:16px}
@media(max-width:600px){.todo-fields{grid-template-columns:1fr}}
</style>
