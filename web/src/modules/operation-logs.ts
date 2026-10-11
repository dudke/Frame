import type { Module } from '../module-common'

export default {
  resource: 'operation-logs',
  title: '操作审计',
  description: '追踪操作结果、接口耗时与请求链路',
  queryFields: [
    { key: 'userName', dorp: 'users' },
    { key: 'module' },
    { key: 'statusCode', dorp: 'enum-http-status-code' },
    { key: 'createdAt' },
  ],
  group: '日志审计',
  readonly: true,
  fields: [],
  columns: [
    { key: 'userName', label: '操作账号' },
    { key: 'module', label: '业务模块' },
    { key: 'action', label: '操作' },
    { key: 'requestPath', label: '请求路径', width: 200 },
    { key: 'statusCode', label: '状态码', width: 85 },
    { key: 'elapsedMilliseconds', label: '耗时', format: 'duration', width: 90 },
    { key: 'createdAt', label: '操作时间', format: 'date', width: 180 },
  ],
} satisfies Module
