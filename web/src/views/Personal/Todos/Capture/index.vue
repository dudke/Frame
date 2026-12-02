<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { t } from '@/i18n'
import { createUuid } from '@/api/Common/uuid'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoChild, TodoList } from '@/api/Personal/Todos/Shared/types'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
import { defaultTodoList } from '../Shared/preference'

const router = useRouter()
const { auth, busy, error, run } = useAccountWork()
const lists = ref<TodoList[]>([])
const selectedFiles = ref<File[]>([])
const form = ref({ title: '', notes: '', listId: '', priority: 1, startAt: new Date() as Date | null,
  dueAt: null as Date | null, remindAt: null as Date | null, children: [] as TodoChild[] })
const shared = computed(() => lists.value.some(list => list.id === form.value.listId && list.isShared))
const ready = ref(false)
let saveId = createUuid()
async function load() {
  ready.value = false
  if (!auth.can('todos-tasks:create')) {
    error.value = t('没有该操作的权限')
    return
  }
  await run(tasksApi.lists, options => {
    lists.value = options
    const preferred = defaultTodoList(auth.profile?.user.id)
    const selected = options.find(list => list.id === preferred) || options.find(list => !list.isShared) || options[0]
    form.value.listId = selected?.id || ''
    ready.value = true
  })
}
onMounted(load)
watch([form, selectedFiles], () => { saveId = createUuid() }, { deep: true, flush: 'sync' })
function back() {
  void router.push('/dashboard')
}
function addFiles(event: Event) {
  const input = event.target as HTMLInputElement
  const files = [...Array.from(input.files || [])]
  input.value = ''
  if (files.length + selectedFiles.value.length > 9) {
    ElMessage.warning(t('最多可添加 9 个附件'))
    return
  }
  selectedFiles.value = [...selectedFiles.value, ...files]
}
async function save() {
  if (!ready.value || !form.value.title.trim() || !form.value.listId || !auth.can('todos-tasks:create')) return
  if (form.value.children.some(child => !child.title.trim())) {
    error.value = t('请填写子任务标题或移除空白子任务')
    return
  }
  const draft = form.value
  const payload = { ...draft, startAt: draft.startAt?.toISOString() || null, dueAt: draft.dueAt?.toISOString() || null,
    remindAt: draft.remindAt?.toISOString() || null, version: 0, clientRequestId: saveId }
  await run(async () => {
    if (!selectedFiles.value.length) return tasksApi.save('', payload)
    const body = new FormData()
    body.append('payload', JSON.stringify(payload))
    for (const file of selectedFiles.value) body.append('files', file)
    return tasksApi.saveWithFiles(body)
  }, back)
}
</script>

<template>
  <section class="todo-capture content-card" v-loading="busy">
    <header>
      <h1>{{ t('新增待办') }}</h1>
      <el-button @click="back"><AppIcon name="arrow" :size="16" />{{ t('返回') }}</el-button>
    </header>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-button v-if="error && !ready" link type="primary" @click="load"><AppIcon name="refresh" :size="16" />{{ t('重新加载') }}</el-button>
    <template v-if="ready">
      <div class="todo-toolbar">
        <el-select v-if="lists.length" v-model="form.listId" :aria-label="t('所属清单')" :disabled="busy">
          <el-option v-for="list in lists" :key="list.id" :label="list.name" :value="list.id" />
        </el-select>
        <el-button v-if="lists.length" class="action-save" type="primary" :disabled="busy || !form.title.trim()" @click="save"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button>
      </div>
      <el-empty v-if="!lists.length" :description="t('请先创建一个待办清单')">
        <el-button v-if="auth.can('todos-lists:read')" @click="router.push('/personal/todos/lists')"><AppIcon name="arrow" :size="16" />{{ t('待办清单') }}</el-button>
      </el-empty>
      <el-form v-else label-position="top" class="todo-fields">
        <p v-if="shared" class="wide">{{ t('此清单的成员可以查看这条待办') }}</p>
        <el-form-item class="wide" :label="t('标题')"><el-input v-model="form.title" maxlength="200" :disabled="busy" /></el-form-item>
        <el-form-item class="wide" :label="t('备注')"><el-input v-model="form.notes" type="textarea" maxlength="4000" :rows="6" :disabled="busy" /></el-form-item>
        <div class="wide todo-files">
            <el-button tag="label" :disabled="busy"><AppIcon name="upload" :size="16" />{{ t('插入图片') }}<input type="file" accept="image/*" multiple hidden :disabled="busy" @change="addFiles" /></el-button>
            <el-button tag="label" :disabled="busy"><AppIcon name="upload" :size="16" />{{ t('添加附件') }}<input type="file" multiple hidden :disabled="busy" @change="addFiles" /></el-button>
            <div v-for="(file, index) in selectedFiles" :key="index">{{ file.name }} <el-button link type="danger" :disabled="busy" @click="selectedFiles.splice(index, 1)"><AppIcon name="delete" :size="15" />{{ t('移除') }}</el-button></div>
        </div>
        <el-form-item :label="t('优先级')">
          <el-select v-model="form.priority" :disabled="busy"><el-option v-for="(label,index) in ['低优先级','中优先级','高优先级']" :key="label" :label="t(label)" :value="index + 1" /></el-select>
        </el-form-item>
        <el-form-item v-for="field in (['startAt','dueAt','remindAt'] as const)" :key="field" :label="t({startAt:'开始时间',dueAt:'截止时间',remindAt:'提醒时间'}[field])">
          <el-date-picker v-model="form[field]" type="datetime" :clearable="field !== 'startAt'" :disabled="busy" />
        </el-form-item>
        <el-form-item class="wide" :label="t('子任务')">
          <div v-for="(child,index) in form.children" :key="index" class="todo-child">
            <el-checkbox v-model="child.completed" :aria-label="t('完成')" /><el-input v-model="child.title" maxlength="200" /><el-button link type="danger" @click="form.children.splice(index,1)"><AppIcon name="delete" :size="16" />{{ t('移除') }}</el-button>
          </div>
          <el-button :disabled="busy || form.children.length >= 50" @click="form.children.push({id:'0',title:'',completed:false})"><AppIcon name="plus" :size="16" />{{ t('添加子任务') }}</el-button>
        </el-form-item>
      </el-form>
    </template>
  </section>
</template>

<style scoped>
.todo-capture{max-width:850px;margin:auto;padding:22px}
header,.todo-toolbar,.todo-child{display:flex;align-items:center;gap:12px}
header{justify-content:space-between;margin-bottom:16px}h1{margin:0}
.todo-toolbar{margin:12px 0}.todo-toolbar>.el-select{width:240px}.todo-toolbar>.el-button{margin-left:auto}
.todo-fields{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 18px}
.wide{grid-column:1/-1}
.todo-child{width:100%;margin-bottom:8px}.todo-files{margin-bottom:16px}
@media(max-width:600px){.todo-fields{grid-template-columns:1fr}}
</style>
