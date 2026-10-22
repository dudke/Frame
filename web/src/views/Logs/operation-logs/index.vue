<!-- 页面路由 /logs/operation-logs
后端目录 api/Domains/logs/operation-logs
数据表 log_operation_log
实体 OperationLog
-->
<!-- 操作审计查询与详情页面 -->
<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import type { Module } from '@/components/common/resource/resource'

import { moduleLabels, operationLabels, statusLabels, logChoices, formatLogValue } from '@/views/logs/shared/log-labels'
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
    { key: 'elapsedMilliseconds', type: 'number' },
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

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  format: formatLogValue,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,

})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
