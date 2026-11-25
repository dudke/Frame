<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoTask } from '@/api/Personal/Todos/Shared/types'
import { language, t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const auth = useAuthStore(),
  router = useRouter(),
  rows = ref<TodoTask[]>([]),
  total = ref(0),
  loading = ref(false),
  error = ref('')
const now = ref(Date.now())
let deadlineTimer: ReturnType<typeof setInterval> | undefined
function overdue(row: TodoTask) {
  return row.status === 'open' && !row.archived && !!row.dueAt && new Date(row.dueAt).getTime() < now.value
}
let version = 0,
  disposed = false
async function refresh() {
  if (!auth.can('todos-tasks:read')) return
  const current = ++version
  loading.value = true
  error.value = ''
  try {
    const data = await tasksApi.list(
      new URLSearchParams({
        page: '1',
        pageSize: '6',
        status: 'open',
        archived: 'false',
        timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone || 'Asia/Shanghai',
      }),
    )
    if (disposed || version !== current) return
    rows.value = data.items
    total.value = data.total
  } catch (e) {
    if (!disposed && version === current) error.value = e instanceof Error ? e.message : String(e)
  } finally {
    if (version === current) loading.value = false
  }
}
function due(value: string | null) {
  return value
    ? new Date(value).toLocaleString(language.value, {
        year: 'numeric',
        month: '2-digit',
        day: '2-digit',
        hour: '2-digit',
        minute: '2-digit',
        hour12: false,
      })
    : '—'
}
onMounted(() => {
  void refresh()
  deadlineTimer = setInterval(() => { now.value = Date.now() }, 1000)
})
watch(() => auth.profile?.user.id, refresh)
onBeforeUnmount(() => {
  clearInterval(deadlineTimer)
  disposed = true
  version++
})
defineExpose({ refresh })
</script>
<template>
  <section
    v-if="auth.can('todos-tasks:read')"
    class="content-card todo-overview"
    v-loading="loading"
  >
    <header>
      <div>
        <span class="todo-symbol"><AppIcon name="multiple" :size="19" /></span>
        <h3>{{ t('我的待办') }}</h3>
        <el-tag size="small" type="info">{{ total }}</el-tag>
      </div>
      <div>
        <el-button class="action-view" link type="primary" @click="router.push('/personal/todos/tasks')"><AppIcon name="search" :size="16" />{{
          t('查看全部')
        }}</el-button
        ><RefreshButton :loading="loading" @click="refresh" />
      </div>
    </header>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div v-else-if="rows.length" class="todo-grid">
      <button
        v-for="row in rows"
        :key="row.id"
        type="button"
        :class="{ 'todo-overdue': overdue(row) }"
        @click="router.push('/personal/todos/tasks')"
      >
        <span class="todo-marker" :class="{ urgent: row.priority === 3 }" /><strong>{{
          row.title
        }}</strong
        ><time :class="{ overdue: overdue(row) }"
          ><span>{{ t(overdue(row) ? '已逾期' : '截止时间') }}</span
          >{{ due(row.dueAt) }}</time
        ><AppIcon name="arrow" :size="14" />
      </button>
    </div>
    <el-empty v-else :description="t('暂无待办')" :image-size="45" />
  </section>
</template>
<style scoped>
.todo-overview {
  padding: 18px 20px;
  margin-bottom: 16px;
}
.todo-overview header,
.todo-overview header > div {
  display: flex;
  align-items: center;
  gap: 10px;
}
.todo-overview header {
  justify-content: space-between;
  margin-bottom: 14px;
}
.todo-overview h3 {
  font-size: 15px;
  margin: 0;
}
.todo-symbol {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 10px;
  background: var(--el-color-primary-light-9);
  color: var(--el-color-primary);
}
.todo-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 10px 16px;
}
.todo-grid button {
  display: flex;
  align-items: center;
  gap: 12px;
  text-align: left;
  padding: 14px;
  border: 1px solid var(--el-border-color-lighter);
  background: var(--el-bg-color);
  border-radius: 10px;
  color: var(--el-text-color-primary);
  cursor: pointer;
}
.todo-grid button:hover {
  border-color: var(--el-color-primary-light-5);
  background: var(--el-color-primary-light-9);
}
.todo-grid strong {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 13px;
  font-weight: 500;
}
.todo-marker {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: var(--el-color-primary);
}
.todo-marker.urgent {
  background: var(--el-color-danger);
}
time {
  font-size: 12px;
  white-space: nowrap;
  color: var(--el-text-color-secondary);
}
time span {
  margin-right: 8px;
}
.overdue {
  color: var(--el-color-danger);
}
.todo-grid button.todo-overdue, .todo-grid button.todo-overdue:hover {
  background: var(--el-color-danger-light-9);
  border-color: var(--el-color-danger-light-5);
}
@media (max-width: 850px) {
  .todo-grid {
    grid-template-columns: 1fr;
  }
}
</style>
