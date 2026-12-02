<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { h, ref, watch } from 'vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

import { listsApi } from '@/api/Personal/Todos/Lists'
import type { TodoList } from '@/api/Personal/Todos/Shared/types'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
import { defaultTodoList, setDefaultTodoList } from '../Shared/preference'
const { auth, busy, error, run } = useAccountWork(),
  rows = ref<TodoList[]>([]),
  visible = ref(false),
  deleting = ref<TodoList>(),
  form = ref({ id: '', name: '', sort: 0, version: 0 }),
  requestId = ref('')
const defaultId = ref(defaultTodoList(auth.profile?.user.id))
watch(() => auth.profile?.user.id, id => { defaultId.value = defaultTodoList(id) })
function setDefault(id: string) {
  const user = auth.profile?.user.id
  if (!user || !auth.can('todos-tasks:read')) return
  setDefaultTodoList(user, id)
  defaultId.value = id
}
function edit(row?: TodoList) {
  form.value = row ? { ...row } : { id: '', name: '', sort: 0, version: 0 }
  requestId.value = createUuid()
  visible.value = true
}
async function save() {
  await run(async () => {
    await listsApi.save(form.value.id, { ...form.value, clientRequestId: requestId.value })
    rows.value = await listsApi.list()
    await state.load()
    visible.value = false
  })
}
async function remove() {
  const row = deleting.value
  if (!row) return
  await run(async () => {
    await listsApi.remove(row.id, {
      version: row.version,
      clientRequestId: requestId.value,
      moveToUnlisted: true,
      targetListId: null,
    })
    if (row.id === defaultId.value && auth.profile?.user.id) {
      setDefaultTodoList(auth.profile.user.id, '')
      defaultId.value = ''
    }
    rows.value = await listsApi.list()
    deleting.value = undefined
    await state.load()
  })
}
function renewRequest() {
  requestId.value = createUuid()
}
const requests = accountRequests('/personal/todos/lists', '/personal/todos/lists/page')
const module: Module = {
  resource: 'todos-lists',
  title: '待办清单',
  description: '',
  group: '个人空间',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'name' }, { key: 'createdAt' }],
  columns: [
    { key: 'name', label: '名称' },
    { key: 'isShared', label: '清单类型', width: 150 },
    { key: 'sort', label: '排序', width: 120 },
    { key: 'createdAt', label: '创建时间', format: 'date', width: 190 },
  ],
}
const state = useResourceList(module, {
  organizationScope: false,
  maxPageSize: 100,
  requests: { ...requests, get: async (id) => ({ ...rows.value.find((x) => x.id === id) }) as Row },
  initialize: async () => {
    rows.value = await listsApi.list()
  },
  cell: (row, col) => col.key === 'name' && row.id === defaultId.value ? h('strong', String(row.name) + ' · ' + t('默认清单')) : undefined,
  format: (value, col) => col.key === 'isShared' ? t(value ? '共享清单' : '个人清单') : undefined,
  actionWidth: 220,
  actions: (row) => [
    ...(auth.can('todos-tasks:read') && defaultId.value !== row.id ? [h(ElButton, { link: true, type: 'primary', onClick: () => setDefault(row.id) }, () => [h(AppIcon, { name:'flag', size:15 }), t('设为默认')])] : []),
    ...(row.isOwner && auth.can('todos-lists:update')
      ? [
          h(
            ElButton,
            { link: true, type: 'primary', onClick: () => edit(row as unknown as TodoList) },
            () => [h(AppIcon,{name:'edit',size:15}),t('编辑')],
          ),
        ]
      : []),
    ...(row.isOwner && !row.isShared && auth.can('todos-lists:delete')
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'danger',
              onClick: () => {
                deleting.value = row as unknown as TodoList
                renewRequest()
              },
            },
            () => [h(AppIcon,{name:'delete',size:15}),t('删除')],
          ),
        ]
      : []),
  ],
})
</script>
<template>
  <ResourceList :state="state"
    ><template #after-query
      ><el-button class="action-create" v-if="auth.can('todos-lists:create')" type="success" @click="edit()"><AppIcon name="plus" :size="16" />{{
        t('新增清单')
      }}</el-button></template
    ><template #context
      ><el-alert v-if="error" :title="error" type="error" :closable="false" /></template
  ></ResourceList>
  <el-dialog
    v-model="visible"
    :title="t('待办清单')"
    width="min(520px,95vw)"
    align-center
    append-to-body
    :close-on-click-modal="false"
    ><el-form label-position="top" @change="renewRequest()"
      ><el-form-item :label="t('名称')"
        ><el-input v-model="form.name" maxlength="100" /></el-form-item
      ><el-form-item :label="t('排序')"
        ><el-input-number v-model="form.sort" /></el-form-item></el-form
    ><template #footer
      ><el-button class="action-save" :loading="busy" :disabled="!form.name.trim()" @click="save"><AppIcon name="check" :size="16" />{{
        t('保存')
      }}</el-button></template
    ></el-dialog
  >
  <el-dialog
    :model-value="!!deleting"
    @close="deleting = undefined"
    :title="t('删除清单')"
    width="440px"
    ><p>{{ t('删除清单？任务将移到未分类。') }}</p>
    <template #footer
      ><el-button class="action-delete" type="danger" :loading="busy" @click="remove"><AppIcon name="delete" :size="16" />{{
        t('确认删除')
      }}</el-button></template
    ></el-dialog
  >
</template>
