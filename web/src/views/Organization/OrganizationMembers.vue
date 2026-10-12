<!-- 组织成员 部门岗位归属及角色授权页面 -->
<script setup lang="ts">
import { referenceNames as resolveReferenceNames } from '@/components/common/resource/reference-names'
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import AppIcon from '@/components/common/ui/AppIcon.vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'organization-members',
  title: '组织成员维护',
  group: '组织管理',
  description: '共享账号加入组织，部门、岗位和角色按组织独立管理',
  importable: false,
  queryFields: [{ key: 'userName' }, { key: 'enabled' }, { key: 'isOrganizationAdministrator' }],
  fields: [
    {
      key: 'userName',
      label: '登录账号',
      required: true,
      immutable: true,
      maxLength: 100,
      hint: '填写已存在的共享账号',
    },
    {
      key: 'departmentId',
      label: '所属部门',
      type: 'reference',
      reference: 'departments',
      default: null,
    },
    {
      key: 'positionId',
      label: '所属岗位',
      type: 'reference',
      reference: 'positions',
      default: null,
    },
    {
      key: 'isOrganizationAdministrator',
      activeText: '是',
      inactiveText: '否',
      label: '组织管理员',
      type: 'switch',
      default: false,
    },
    enabled,
  ],
  columns: [
    { key: 'userName', label: '登录账号' },
    { key: 'departmentId', label: '部门', format: 'department' },
    { key: 'positionId', label: '岗位', format: 'position' },
    {
      key: 'isOrganizationAdministrator',
      activeText: '是',
      inactiveText: '否',
      label: '组织管理员',
      format: 'status',
    },
    ...commonColumns,
  ],
  assignments: [
    {
      kind: 'roles',
      label: '分配角色',
      resource: 'roles',
      permission: 'organization-members:assign-roles',
    },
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
  referenceNames: (rows) =>
    resolveReferenceNames(
      rows,
      [
        { resource: 'organizations', key: 'organizationId' },
        { resource: 'positions', key: 'positionId' },
        { resource: 'departments', key: 'departmentId' },
      ],
      scope.canPermission,
    ),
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
