export interface Choice {
  label: string
  value: string | number
}
export interface Field {
  key: string
  label: string
  type?:
    | 'text'
    | 'textarea'
    | 'password'
    | 'number'
    | 'switch'
    | 'select'
    | 'reference'
    | 'date'
    | 'dorp'
  required?: boolean
  maxLength?: number
  choices?: Choice[]
  reference?: string
  dorp?: string
  createOnly?: boolean
  editOnly?: boolean
  immutable?: boolean
  default?: string | number | boolean | null
  adminOnly?: boolean
  hint?: string
}
export interface Column {
  key: string
  label: string
  width?: number
  format?: 'date' | 'status' | 'kind' | 'organization' | 'position' | 'duration' | 'bytes'
}
export interface Assignment {
  kind: string
  label: string
  resource: string
  permission: string
}
export interface Module {
  resource: string
  title: string
  description: string
  group: string
  readonly?: boolean
  importable?: boolean
  generated?: boolean
  fields: Field[]
  columns: Column[]
  queryFields?: import('./query-config').QueryField[]
  detail?: {
    resource: string
    foreignKey: string
    fields: Field[]
    columns: Column[]
    queryFields?: import('./query-config').QueryField[]
  }
  assignments?: Assignment[]
}

export const identity = (name: string): Field[] => [
  { key: 'name', label: `${name}名称`, required: true, maxLength: 100 },
  {
    key: 'code',
    label: `${name}编码`,
    required: true,
    maxLength: 100,
    hint: '使用字母、数字、下划线、冒号或短横线',
  },
]
export const enabled: Field = { key: 'enabled', label: '启用状态', type: 'switch', default: true }
export const commonColumns: Column[] = [
  { key: 'enabled', label: '状态', width: 90, format: 'status' },
  { key: 'createdAt', label: '创建时间', width: 170, format: 'date' },
]

/** 备注类字段统一使用多行输入并占满一行。 */
export function isMultiline(field: Pick<Field, 'key' | 'label' | 'type'>) {
  return (
    field.type === 'textarea' ||
    /remark|description|memo|note/i.test(field.key) ||
    field.label.includes('备注')
  )
}
