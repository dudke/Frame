import type { Module } from '../module-common'
import { identity, enabled, commonColumns } from '../module-common'

export default {
  resource: 'positions',
  title: '岗位管理',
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
