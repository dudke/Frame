<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, watch, computed } from 'vue'
import { t } from '@/i18n'
import { tasksApi } from '@/api/Personal/Todos/Tasks'
import type { TodoTask, TodoList, TodoChild } from '@/api/Personal/Todos/Shared/types'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
const props = defineProps<{ task?: TodoTask; children: TodoChild[]; lists: TodoList[] }>()
const emit = defineEmits<{ saved: [] }>()
const { auth, busy, error, run } = useAccountWork()
const writable = computed(() => auth.can(props.task ? 'todos-tasks:update' : 'todos-tasks:create'))
const dueAt = ref<Date | null>(props.task?.dueAt ? new Date(props.task.dueAt) : null),
  remindAt = ref<Date | null>(props.task?.remindAt ? new Date(props.task.remindAt) : null)
const form = ref({
  title: props.task?.title || '',
  notes: props.task?.notes || '',
  listId: props.task?.listId || null,
  priority: props.task?.priority || 0,
  children: props.children.map((x) => ({ ...x })),
})
const requestId = ref(createUuid())
function changed() {
  requestId.value = createUuid()
}
watch([form, dueAt, remindAt], changed, { deep: true })
async function save() {
  await run(
    () =>
      tasksApi.save(props.task?.id || '', {
        ...form.value,
        dueAt: dueAt.value?.toISOString() || null,
        remindAt: remindAt.value?.toISOString() || null,
        version: props.task?.version || 0,
        clientRequestId: requestId.value,
      }),
    () => emit('saved'),
  )
}
</script>
<template>
  <el-form class="todo-editor" label-position="top" :disabled="!writable || busy">
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-form-item class="wide" :label="t('标题')"
      ><el-input v-model="form.title" maxlength="200"
    /></el-form-item>
    <el-form-item class="wide" :label="t('备注')"
      ><el-input v-model="form.notes" type="textarea" maxlength="10000" :rows="4"
    /></el-form-item>
    <el-form-item :label="t('所属清单')"
      ><el-select v-model="form.listId" clearable @clear="form.listId = null"
        ><el-option
          v-for="list in lists"
          :key="list.id"
          :label="list.name"
          :value="list.id" /></el-select
    ></el-form-item>
    <el-form-item :label="t('优先级')"
      ><el-select v-model="form.priority"
        ><el-option
          v-for="(label, index) in ['普通', '低', '中', '高']"
          :key="index"
          :label="t(label)"
          :value="index" /></el-select
    ></el-form-item>
    <el-form-item :label="t('截止时间')"
      ><el-date-picker v-model="dueAt" type="datetime"
    /></el-form-item>
    <el-form-item :label="t('提醒时间')"
      ><el-date-picker v-model="remindAt" type="datetime"
    /></el-form-item>
    <el-form-item class="wide" :label="t('子任务')"
      ><div v-for="(child, index) in form.children" :key="index" class="child">
        <el-checkbox v-model="child.completed" /><el-input
          v-model="child.title"
          maxlength="200"
        /><el-button class="action-delete"
          @click="($event: unknown) => {
form.children.splice(index, 1)
            changed()
}"
          ><AppIcon name="delete" :size="16" />{{ t('移除') }}</el-button
        >
      </div>
      <el-button class="action-create"
        :disabled="form.children.length >= 50"
        @click="($event: unknown) => {
form.children.push({ id: '0', title: '', completed: false })
          changed()
}"
        ><AppIcon name="plus" :size="16" />{{ t('添加子任务') }}</el-button
      ></el-form-item
    >
    <el-button
      class="editor-save action-save" v-if="writable"
      type="primary"
      :loading="busy"
      :disabled="!form.title.trim()"
      @click="save"
      ><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button
    >
  </el-form>
</template>
<style scoped>
.todo-editor{display:grid;grid-template-columns:1fr 1fr;gap:0 20px}.wide,.editor-save,.todo-editor>.el-alert{grid-column:1/-1}.editor-save{justify-self:end;min-width:90px}.todo-editor :deep(.el-select),.todo-editor :deep(.el-date-editor){width:100%}@media(max-width:600px){.todo-editor{grid-template-columns:1fr}}

.child {
  display: flex;
  gap: 8px;
  width: 100%;
  margin-bottom: 8px;
}
</style>
