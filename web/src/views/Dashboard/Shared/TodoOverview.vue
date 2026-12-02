<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoTask } from '@/api/Personal/Todos/Shared/types'
import { t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { defaultTodoList } from '@/views/Personal/Todos/Shared/preference'

const auth = useAuthStore(), router = useRouter()
const overdue = ref<TodoTask[]>([]), pinned = ref<TodoTask[]>([])
const overdueLoading = ref(false), pinnedLoading = ref(false)
const overdueError = ref(''), pinnedError = ref('')
let revision = 0, page = 0, total = Infinity
const size = 12
const failure = (error: unknown) => error instanceof Error ? error.message : String(error)
async function loadOverdue() {
  if (!auth.can('todos-tasks:read') || overdueLoading.value || page * size >= total) return
  const version = revision
  overdueLoading.value = true
  overdueError.value = ''
  try {
    const next = page + 1
    const result = await tasksApi.list(new URLSearchParams({ page: String(next), pageSize: String(size), quick: 'overdue' }))
    if (version !== revision) return
    const ids = new Set(overdue.value.map(row => row.id))
    overdue.value.push(...result.items.filter(row => !ids.has(row.id)))
    page = next
    total = result.items.length ? result.total : 0
  } catch (error) {
    if (version === revision) overdueError.value = failure(error)
  } finally {
    if (version === revision) overdueLoading.value = false
  }
}
async function loadPinned(version: number) {
  const preferred = defaultTodoList(auth.profile?.user.id)
  const query = (listId?: string) => tasksApi.list(new URLSearchParams({
    page: '1', pageSize: String(size), pinnedOnly: 'true', ...(listId ? { listId } : {}),
  }))
  try {
    let result = await query(preferred)
    if (version !== revision) return
    if (preferred && !result.items.length) result = await query()
    if (version === revision) pinned.value = result.items
  } catch (error) {
    if (version === revision) pinnedError.value = failure(error)
  } finally {
    if (version === revision) pinnedLoading.value = false
  }
}
async function refresh() {
  const version = ++revision
  page = 0
  total = Infinity
  overdue.value = []
  pinned.value = []
  overdueLoading.value = false
  pinnedLoading.value = false
  overdueError.value = ''
  pinnedError.value = ''
  if (!auth.can('todos-tasks:read')) return
  pinnedLoading.value = true
  await Promise.all([loadOverdue(), loadPinned(version)])
}
function onSlide(index: number) {
  if (!overdueError.value && index >= overdue.value.length - 2) void loadOverdue()
}
function open(row: TodoTask) {
  void router.push({ name: 'todos-detail', params: { id: row.id }, query: { from: 'dashboard' } })
}
watch(() => [auth.profile?.user.id, auth.can('todos-tasks:read')], refresh, { immediate: true })
onBeforeUnmount(() => { revision++ })
defineExpose({ refresh })
</script>

<template>
  <section v-if="auth.can('todos-tasks:read')" class="content-card todo-overview">
    <header>
      <div><AppIcon name="multiple" :size="19" /><h3>{{ t('我的待办') }}</h3></div>
      <div>
        <el-button v-if="auth.can('todos-tasks:create')" class="action-create" type="success" @click="router.push({ name:'todos-capture' })"><AppIcon name="plus" :size="16" />{{ t('新增待办') }}</el-button>
        <el-button link type="primary" @click="router.push('/personal/todos/tasks')"><AppIcon name="search" :size="16" />{{ t('查看全部') }}</el-button>
        <RefreshButton :loading="overdueLoading || pinnedLoading" @click="refresh" />
      </div>
    </header>
    <div class="todo-slots">
      <div class="todo-slot is-overdue">
        <el-carousel v-if="overdue.length" height="145px" :interval="4000" :autoplay="overdue.length > 1" :arrow="overdue.length > 1 ? 'hover' : 'never'" :indicator-position="overdue.length > 1 && overdue.length <= 12 ? undefined : 'none'" @change="onSlide">
          <el-carousel-item v-for="row in overdue" :key="row.id">
            <button class="todo-slide" type="button" @click="open(row)">
              <strong>{{ t('已逾期') }} · {{ row.title }}</strong>
              <small v-if="row.dueAt">{{ t('截止时间') }} {{ new Date(row.dueAt).toLocaleString() }}</small>
              <span>{{ row.notes }}</span>
            </button>
          </el-carousel-item>
        </el-carousel>
        <div v-else class="todo-slide"><strong>{{ t('逾期待办') }}</strong><span>{{ overdueLoading ? t('正在加载…') : overdueError || t('暂无逾期待办') }}</span></div>
        <el-button v-if="overdueError" class="retry" link type="danger" @click="loadOverdue"><AppIcon name="refresh" :size="15" />{{ t('重新加载') }}</el-button>
      </div>
      <div class="todo-slot is-pinned">
        <el-carousel v-if="pinned.length" height="145px" :interval="4000" :autoplay="pinned.length > 1" :arrow="pinned.length > 1 ? 'hover' : 'never'" :indicator-position="pinned.length > 1 ? undefined : 'none'">
          <el-carousel-item v-for="row in pinned" :key="row.id">
            <button class="todo-slide" type="button" @click="open(row)"><strong>▴ {{ row.title }}</strong><span>{{ row.notes || t('暂无备注') }}</span></button>
          </el-carousel-item>
        </el-carousel>
        <div v-else class="todo-slide"><strong>{{ t('置顶待办') }}</strong><span>{{ pinnedLoading ? t('正在加载…') : pinnedError || t('暂无置顶待办') }}</span></div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.todo-overview{padding:18px 20px;margin-bottom:16px}
header,header>div{display:flex;align-items:center;gap:10px;flex-wrap:wrap}
header{justify-content:space-between;margin-bottom:14px}h3{margin:0;font-size:16px}
.todo-slots{display:grid;gap:12px}.todo-slot{position:relative;height:145px;overflow:hidden;border:1px solid;border-radius:12px}
.is-overdue{background:var(--el-color-danger-light-9);border-color:var(--el-color-danger-light-5);color:var(--el-color-danger-dark-2)}
.is-pinned{background:var(--el-color-warning-light-9);border-color:var(--el-color-warning-light-5);color:var(--el-color-warning-dark-2)}
.todo-slide{width:100%;height:100%;box-sizing:border-box;display:flex;flex-direction:column;gap:5px;padding:14px 42px 28px;text-align:left;color:inherit;background:transparent;border:0}
button.todo-slide{cursor:pointer}.todo-slide strong{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.todo-slide span{display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3;overflow:hidden;overflow-wrap:anywhere}
.is-overdue .todo-slide span{-webkit-line-clamp:2}.retry{position:absolute;z-index:4;right:14px;bottom:8px}
</style>
