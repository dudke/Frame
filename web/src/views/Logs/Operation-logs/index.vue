<!-- 页面路由 /logs/operation-logs
后端目录 api/Domains/Logs/Operation-logs
数据表 log_operation_log
实体 OperationLog
-->
<!-- 操作审计查询与详情页面 -->
<script setup lang="ts">
import { watch } from 'vue'
import { useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
const route = useRoute()
import { useManagementScope } from '@/components/Common/Resource/useManagementScope'
import type { Module } from '@/components/Common/Resource/resource'

import { moduleLabels, operationLabels, statusLabels, logChoices, formatLogValue } from '@/views/Logs/Shared/log-labels'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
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
    { key: 'module', label: '业务模块', type: 'dorp', dorp: 'dictionary:sys_log_module' },
    { key: 'action', label: '操作', type: 'dorp', dorp: 'dictionary:sys_log_action' },
    { key: 'httpMethod', label: '请求方法', type: 'dorp', dorp: 'dictionary:sys_http_method' },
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

const shortcutFilters = () => route.query.minElapsed === '1000' ? [{ field: 'elapsedMilliseconds', operator: 'gte', values: ['1000'] }] : []
const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  initialFilters: shortcutFilters,
  format: formatLogValue,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,

})
watch(() => route.query.minElapsed, () => state.search(shortcutFilters()))
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
