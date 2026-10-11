import type { Module } from '../module-common'
import { identity, enabled, commonColumns } from '../module-common'

export default {
  resource: 'menus',
  title: '菜单管理',
  description: '维护导航结构、页面路径与按钮入口',
  queryFields: [{ key: 'name' }, { key: 'kind' }, { key: 'enabled' }],
  group: '系统管理',
  fields: [
    ...identity('菜单'),
    { key: 'parentId', label: '上级菜单', type: 'reference', reference: 'menus', default: null },
    {
      key: 'kind',
      label: '菜单类型',
      type: 'select',
      choices: [
        { label: '目录', value: 'directory' },
        { label: '菜单', value: 'menu' },
        { label: '按钮', value: 'button' },
      ],
      default: 'menu',
    },
    { key: 'path', label: '页面路径', maxLength: 300, hint: '例如 /system/users' },
    { key: 'component', label: '页面组件', maxLength: 300 },
    {
      key: 'permissionCode',
      label: '权限编码',
      maxLength: 100,
      hint: '例如 users:read，按钮须填写对应接口动作编码',
    },
    { key: 'sort', label: '排序', type: 'number', default: 0 },
    enabled,
  ],
  columns: [
    { key: 'name', label: '菜单名称' },
    { key: 'code', label: '菜单编码' },
    { key: 'path', label: '页面路径' },
    { key: 'kind', label: '类型', format: 'kind' },
    { key: 'sort', label: '排序', width: 80 },
    ...commonColumns,
  ],
} satisfies Module
