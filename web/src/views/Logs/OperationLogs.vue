<!-- 操作审计查询与详情页面 -->
<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import { t } from '@/i18n'

import { moduleLabels, operationLabels, statusLabels, logChoices } from './log-labels'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'operation-logs',
  title: '操作审计',
  description: '追踪操作结果、接口耗时与请求链路',
  queryFields: [
    { key: 'userName', dorp: 'users' },
    { key: 'module' },
    { key: 'action' },
    { key: 'httpMethod' },
    { key: 'statusCode', dorp: 'enum-http-status-code' },
    { key: 'createdAt' },
  ],
  group: '日志审计',
  readonly: true,
  fields: [
    { key: 'module', label: '业务模块', type: 'select', choices: logChoices(moduleLabels) },
    { key: 'action', label: '操作', type: 'select', choices: logChoices(operationLabels) },
    { key: 'httpMethod', label: '请求方法', type: 'select', choices: ['GET','POST','PUT','PATCH','DELETE'].map(value => ({value,label:value})) },
  ],
  columns: [
    { key: 'userName', label: '操作账号' },
    { key: 'module', label: '业务模块' },
    { key: 'action', label: '操作' },
    { key: 'httpMethod', label: '请求方法', width: 100 },
    { key: 'requestPath', label: '请求路径', width: 200 },
    { key: 'statusCode', label: '状态码', width: 210 },
    { key: 'elapsedMilliseconds', label: '耗时', format: 'duration', width: 90 },
    { key: 'createdAt', label: '操作时间', format: 'date', width: 180 },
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
  format: (value, column) => column.key === 'module' ? t(moduleLabels[String(value)] || String(value)) : column.key === 'action' ? t(operationLabels[String(value)] || String(value)) : column.key === 'statusCode' ? String(value) + '（' + t(statusLabels[String(value)] || '其他状态') + '）' : undefined,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
