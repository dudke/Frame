import type { Module } from '../module-common'
import { identity, enabled, commonColumns } from '../module-common'

export default {
  resource: 'organizations',
  importable: false,
  title: '组织管理',
  description: '维护组织层级与数据归属',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  group: '组织管理',
  fields: [
    ...identity('组织').map((field) =>
      field.key === 'code'
        ? {
            ...field,
            immutable: true,
            maxLength: 32,
            hint: '2–32 位小写字母数字或下划线，决定数据库名，创建后不可更改',
          }
        : field,
    ),
    {
      key: 'parentId',
      label: '上级组织',
      type: 'reference',
      reference: 'organizations',
      default: null,
    },
    enabled,
  ],
  columns: [
    { key: 'name', label: '组织名称' },
    { key: 'code', label: '组织编码' },
    { key: 'databaseName', label: '数据库' },
    { key: 'databaseSizeBytes', label: '数据库占用大小', format: 'bytes' },
    { key: 'tableCount', label: '表数量' },
    { key: 'parentId', label: '上级组织', format: 'organization' },
    ...commonColumns,
  ],
} satisfies Module
