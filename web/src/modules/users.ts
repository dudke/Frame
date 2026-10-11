import type { Module } from '../module-common'
import { enabled, commonColumns } from '../module-common'

export default {
  resource: 'users',
  title: '用户管理',
  description: '管理系统账号、岗位与用户角色',
  queryFields: [{ key: 'userName' }, { key: 'displayName' }, { key: 'enabled' }],
  group: '系统管理',
  fields: [
    { key: 'userName', label: '登录账号', required: true, immutable: true, maxLength: 100 },
    { key: 'displayName', label: '显示名称', required: true, maxLength: 100 },
    {
      key: 'password',
      label: '初始密码',
      type: 'password',
      required: true,
      createOnly: true,
      maxLength: 200,
      hint: '至少 6 位，无复杂度要求',
    },
    {
      key: 'isAdministrator',
      label: '是否管理员',
      type: 'switch',
      default: false,
      adminOnly: true,
    },
    {
      key: 'positionId',
      label: '所属岗位',
      type: 'reference',
      reference: 'positions',
      default: null,
    },
    enabled,
  ],
  columns: [
    { key: 'displayName', label: '用户' },
    { key: 'userName', label: '登录账号' },
    { key: 'organizationId', label: '组织', format: 'organization' },
    { key: 'positionId', label: '岗位', format: 'position' },
    ...commonColumns,
  ],
  assignments: [
    { kind: 'roles', label: '分配角色', resource: 'roles', permission: 'users:assign-roles' },
  ],
} satisfies Module
