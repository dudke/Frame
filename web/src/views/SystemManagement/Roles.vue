<!-- 角色及菜单按钮授权页面 -->
<script setup lang="ts">
import { request } from '@/api/client'
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import AppIcon from '@/components/common/ui/AppIcon.vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'roles',
  title: '角色维护',
  description: '维护角色及菜单按钮授权',
  queryFields: [
    { key: 'name' },
    { key: 'code' },
    { key: 'enabled' },
    { key: 'dataScope', dorp: 'enum-data-scope' },
  ],
  group: '系统管理',
  fields: [
    ...identity('角色'),
    {
      key: 'dataScope',
      label: '数据范围',
      type: 'dorp',
      dorp: 'enum-data-scope',
      numeric: true,
      required: true,
      default: 3,
    },
    enabled,
  ],
  columns: [
    { key: 'name', label: '角色名称' },
    { key: 'code', label: '角色编码' },
    { key: 'dataScope', label: '数据范围', format: 'dataScope' },
    ...commonColumns,
  ],
  assignments: [
    { kind: 'menus', label: '分配菜单', resource: 'menus', permission: 'roles:assign-menus' },
  ],
} satisfies Module

import { h, ref } from 'vue'
import { ElButton } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import type { Row } from '@/api/admin'
import AssignmentDialog from '@/components/common/authorization/AssignmentDialog.vue'
const auth = useAuthStore()
const assignmentVisible = ref(false)
const record = ref<Row | null>(null)
const assignment = module.assignments![0]!

const scope = useManagementScope(module.resource, false, async () => {
  assignmentVisible.value = false
  await state.reset()
})

const requests = {
  page: (query: Parameters<typeof adminApi.page>[1], signal?: AbortSignal) =>
    adminApi.page(module.resource, query, signal),
  fields: () => adminApi.fields(module.resource),
  get: (id: string) => adminApi.get(module.resource, id),
  remove: (id: string) => adminApi.remove(module.resource, id),
  save: (record: import('@/api/admin').Row | null, body: Record<string, unknown>) =>
    record
      ? adminApi.update(module.resource, record.id, body)
      : adminApi.create(module.resource, body),
  export: (filters: import('@/api/admin').FieldFilter[]) =>
    adminApi.export(module.resource, module.title, filters),
}

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  referenceNames: async () => {
    try {
      const options = await request<{ code: string; name: string }[]>('/dorp/enum-data-scope')
      return Object.fromEntries(options.map((row) => ['scope:' + row.code, row.name]))
    } catch {
      return {}
    }
  },
  format: (value, column, names) =>
    column.format === 'dataScope' ? t(names['scope:' + String(value)] || String(value)) : undefined,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
  actionWidth: 190,
  actions: (row) => [
    ...(scope.canPermission(assignment.permission)
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'primary',
              disabled: !!state.busy.value,
              onClick: () => {
                record.value = row
                assignmentVisible.value = true
              },
            },
            () => [h(AppIcon, { name: 'settings', size: 15 }), t(assignment.label)],
          ),
        ]
      : []),
  ],
})
</script>
<template>
  <ResourceList :scope="scope" :state="state"></ResourceList
  ><AssignmentDialog
    v-model="assignmentVisible"
    :module="module"
    :record="record"
    :assignment="assignment"
    :load-options="() => adminApi.options(module.resource, record!.id, assignment.kind)"
    :load-relations="() => adminApi.relations(module.resource, record!.id, assignment.kind)"
    :save-relations="(ids) => adminApi.assign(module.resource, record!.id, assignment.kind, ids)"
    @saved="state.saved"
    ><template #hint
      ><p class="field-hint">
        {{ t('目录、菜单、按钮分别授权；勾选目录不会自动授予全部按钮。') }}
      </p></template
    ></AssignmentDialog
  >
</template>
