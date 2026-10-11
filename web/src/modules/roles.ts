import type { Module } from '../module-common'
import { identity, enabled, commonColumns } from '../module-common'

export default {
  resource: 'roles',
  title: '角色管理',
  description: '维护角色及菜单按钮授权',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  group: '系统管理',
  fields: [...identity('角色'), enabled],
  columns: [
    { key: 'name', label: '角色名称' },
    { key: 'code', label: '角色编码' },
    ...commonColumns,
  ],
  assignments: [
    { kind: 'menus', label: '分配菜单', resource: 'menus', permission: 'roles:assign-menus' },
  ],
} satisfies Module
