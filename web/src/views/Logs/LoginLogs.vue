<!-- 登录日志查询与详情页面 -->
<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'login-logs',
  title: '登录日志',
  description: '查询登录结果、失败原因与客户端地址',
  queryFields: [{ key: 'userName', dorp: 'users' }, { key: 'isSuccess' }, { key: 'clientIp' }, { key: 'loginMethod' }, { key: 'createdAt' }],
  group: '日志审计',
  readonly: true,
  fields: [],
  columns: [
    { key: 'userName', label: '登录账号' },
    { key: 'isSuccess', label: '登录结果', format: 'status', width: 100 },
    { key: 'reason', label: '结果说明' },
    { key: 'clientIp', label: '登录者 IP', width: 160 },
    { key: 'loginMethod', label: '登录方式', width: 100 },
    { key: 'userAgent', label: '浏览器与设备', width: 260 },
    { key: 'createdAt', label: '登录时间', format: 'date', width: 180 },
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
  format: (value, column) => column.key === 'clientIp' ? (String(value) === '::1' ? '127.0.0.1' : String(value).replace(/^::ffff:/, '')) : undefined,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
