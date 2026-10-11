import type { Module } from '../module-common'

export default {
  resource: 'login-logs',
  title: '登录日志',
  description: '查询登录结果、失败原因与客户端地址',
  queryFields: [{ key: 'userName', dorp: 'users' }, { key: 'isSuccess' }, { key: 'createdAt' }],
  group: '日志审计',
  readonly: true,
  fields: [],
  columns: [
    { key: 'userName', label: '登录账号' },
    { key: 'isSuccess', label: '登录结果', format: 'status', width: 100 },
    { key: 'reason', label: '结果说明' },
    { key: 'clientIp', label: '客户端地址', width: 160 },
    { key: 'createdAt', label: '登录时间', format: 'date', width: 180 },
  ],
} satisfies Module
