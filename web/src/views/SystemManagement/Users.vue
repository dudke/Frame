<!-- 共享用户账号及密码重置页面 写操作仅向平台管理员开放 -->
<script setup lang="ts">
import { referenceNames as resolveReferenceNames } from '@/components/common/resource/reference-names'
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'users',
  title: '用户维护',
  description: '平台管理员维护共享账号，组织归属、部门和角色在组织成员中管理',
  queryFields: [{ key: 'userName' }, { key: 'displayName' }, { key: 'enabled' }],
  group: '系统管理',
  fields: [
    { key: 'userName', label: '登录账号', required: true, immutable: true, maxLength: 100 },
    { key: 'displayName', label: '显示名称', required: true, maxLength: 100 },
    { key: 'allowMultipleSessions', label: '允许多处登录', type: 'switch', default: false,
      hint: '默认关闭，再次登录会让该账号其他位置退出；关闭此项会撤销已有会话，需要重新登录' },
    {
      key: 'password',
      label: '初始密码',
      type: 'password',
      required: true,
      createOnly: true,
      maxLength: 200,
      hint: '至少 6 位，无复杂度要求',
    },
    {
      key: 'isAdministrator',
      activeText: '是',
      inactiveText: '否',
      label: '是否管理员',
      type: 'switch',
      default: false,
      adminOnly: true,
    },
    enabled,
  ],
  columns: [
    { key: 'displayName', label: '用户' },
    { key: 'userName', label: '登录账号' },
    { key: 'allowMultipleSessions', label: '允许多处登录', format: 'status' },
    ...commonColumns,
  ],
} satisfies Module

import { h, ref } from 'vue'
import { ElButton } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import PasswordDialog from '@/components/common/authorization/PasswordDialog.vue'
import { t } from '@/i18n'
import type { Row } from '@/api/admin'
const auth = useAuthStore()
const passwordVisible = ref(false)
const record = ref<Row | null>(null)
const scope = useManagementScope(module.resource, false, async () => {
  passwordVisible.value = false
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
  referenceNames: (rows) => resolveReferenceNames(rows, [], scope.canPermission),
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: (action) =>
    scope.can(action) &&
    (!['create', 'update', 'delete', 'import', 'reset-password'].includes(action) ||
      !!auth.profile?.isAdministrator),
  requests,
  actionWidth: 90,
  cell: (row, column) =>
    column.key === 'displayName'
      ? h('span', { class: 'table-user' }, [
          h('span', { class: 'mini-avatar' }, String(row.displayName || '?').slice(0, 1)),
          h('span', String(row.displayName || '—')),
        ])
      : undefined,
  actions: (row) =>
    state.can('reset-password')
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'primary',
              disabled: !!state.busy.value,
              onClick: () => {
                record.value = row
                passwordVisible.value = true
              },
            },
            () => [h(AppIcon, { name: 'key', size: 15 }), t('重置密码')],
          ),
        ]
      : [],
})
</script>
<template>
  <ResourceList :scope="scope" :state="state"></ResourceList
  ><PasswordDialog
    v-model="passwordVisible"
    :user-id="record?.id"
    :user-name="String(record?.displayName || '')"
    :reset="(password) => adminApi.resetPassword(record!.id, password)"
    @saved="state.saved"
  />
</template>
