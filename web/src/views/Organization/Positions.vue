<!-- 岗位字典管理页面 -->
<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'positions',
  title: '岗位维护',
  description: '维护岗位字典与人员任职信息',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  group: '组织管理',
  fields: [...identity('岗位'), enabled],
  columns: [
    { key: 'name', label: '岗位名称' },
    { key: 'code', label: '岗位编码' },
    ...commonColumns,
  ],
} satisfies Module

const scope = useManagementScope(module.resource, false, async () => {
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
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
