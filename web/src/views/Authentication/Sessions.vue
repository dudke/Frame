<!-- 组织会话查询和撤销页面 -->
<script setup lang="ts">
import { h } from 'vue'
import { ElButton, ElMessage, ElMessageBox } from 'element-plus'
import { t } from '@/i18n'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { referenceNames as resolveReferenceNames } from '@/components/common/resource/reference-names'
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'sessions',
  title: '登录会话管理',
  group: '系统管理',
  description: '只显示未撤销且未到期的登录会话，退出后凭据失效并从列表移除',
  readonly: true,
  revocable: true,
  fields: [],
  queryFields: [{ key: 'expiresAt' }, { key: 'createdAt' }, { key: 'updatedAt' }],
  columns: [
    { key: 'userId', label: '用户', format: 'user' },
    { key: 'organizationId', label: '组织', format: 'organization' },
    { key: 'expiresAt', label: '到期时间', format: 'date' },
    { key: 'createdAt', label: '创建时间', format: 'date' },
  ],
} satisfies Module

const scope = useManagementScope(module.resource, true, async () => {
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
  actionWidth: 90,
  actions: (row) =>
    scope.can('delete')
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'danger',
              disabled: !!state.busy.value,
              onClick: () =>
                state.run('revoke:' + row.id, async () => {
                  await ElMessageBox.confirm(t('确定让这次登录退出吗？对方需要重新登录才能继续使用。'), t('退出登录'), {
                    confirmButtonText: t('退出登录'),
                    draggable: true,
                    cancelButtonText: t('取消'),
                    type: 'warning',
                    confirmButtonClass: 'el-button--danger',
                  })
                  await adminApi.remove(module.resource, row.id)
                  // 服务端确认后移除当前行 随后重新查询核对实际状态
                  state.rows.value = state.rows.value.filter(item => item.id !== row.id)
                  state.total.value = Math.max(0, state.total.value - 1)
                  state.selectedIds.value.delete(row.id)
                  await state.saved()
                  if (state.loadError.value) return
                  if (state.rows.value.some(item => item.id === row.id))
                    throw new Error(t('会话尚未退出 请刷新后重试'))
                  ElMessage.success(t('已退出该会话'))
                }),
            },
            () => [h(AppIcon, { name: 'delete', size: 15 }), t('退出登录')],
          ),
        ]
      : [],
  referenceNames: (rows) =>
    resolveReferenceNames(
      rows,
      [
        { resource: 'organizations', key: 'organizationId' },
        { resource: 'users', key: 'userId' },
      ],
      scope.canPermission,
    ),
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
