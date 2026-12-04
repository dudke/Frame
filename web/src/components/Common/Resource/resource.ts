// 通用资源字段类型 表单辅助 查询配置转换 具体业务配置由页面维护
import type { FieldDefinition, FieldFilter } from '@/api/Common/admin'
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
  validation?: 'phone' | 'email'
  wide?: boolean
  required?: boolean
  maxLength?: number
  choices?: Choice[]
  reference?: string
  referenceLabelKey?: string
  activeText?: string
  inactiveText?: string
  numeric?: boolean
  valueMode?: 'id' | 'code'
  dorp?: string
  createOnly?: boolean
  editOnly?: boolean
  immutable?: boolean
  default?: string | number | boolean | null
  adminOnly?: boolean
  hint?: string
}
export interface Column {
  activeText?: string
  inactiveText?: string
  key: string
  label: string
  width?: number
  format?:
    | 'date'
    | 'status'
    | 'kind'
    | 'organization'
    | 'position'
    | 'duration'
    | 'bytes'
    | 'department'
    | 'user'
    | 'dataScope'
}
export interface Assignment {
  kind: string
  label: string
  resource: string
  permission: string
}
export interface Module {
  adminOnly?: boolean
  resource: string
  title: string
  description: string
  group: string
  revocable?: boolean
  readonly?: boolean
  importable?: boolean
  generated?: boolean
  fields: Field[]
  columns: Column[]
  queryFields?: QueryField[]
  detail?: {
    resource: string
    foreignKey: string
    fields: Field[]
    columns: Column[]
    queryFields?: QueryField[]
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

// 备注类字段统一使用多行输入并占满一行
export function isMultiline(field: Pick<Field, 'key' | 'label' | 'type'>) {
  return (
    field.type === 'textarea' ||
    /remark|description|memo|note/i.test(field.key) ||
    field.label.includes('备注')
  )
}

// 共用查询转换逻辑 具体字段在各业务模块的 queryFields 配置
// 控件类型默认取后端字段元数据 可在 type 中指定 text date number boolean
export interface QueryField {
  key: string
  type?: FieldDefinition['type']
  dorp?: string
}
// 合并查询字段配置并排除不支持的字段
export function configureQueryFields(
  fields: FieldDefinition[],
  configured: QueryField[] = [],
  formFields: Field[] = [],
) {
  return fields.map((field) => ({
    ...field,
    label: formFields.find((item) => item.key === field.key)?.label || field.label,
    choices:
      formFields
        .find((item) => item.key === field.key)
        ?.choices?.map((choice) => ({ label: choice.label, value: String(choice.value) })) ||
      field.choices,
    dorp: configured?.find((item) => item.key === field.key)?.dorp || field.dorp,
  }))
}
// 下拉只公开可查询的业务字段 主键 组织及关联标识属于内部定位字段
export function selectableQueryFields(fields: FieldDefinition[]) {
  return fields.filter(
    (field) =>
      field.searchable &&
      field.key !== 'id' &&
      (!field.key.endsWith('Id') || field.key === 'traceId') &&
      !['isDeleted', 'databaseName'].includes(field.key),
  )
}
// 按配置顺序选择默认查询字段
export function selectQueryFields(fields: FieldDefinition[], configured: QueryField[] = []) {
  return configured.flatMap((config) => {
    const field = configureQueryFields(fields, configured).find(
      (item) => item.key === config.key && item.searchable,
    )
    return field ? [{ ...field, type: config.type ?? field.type }] : []
  })
}

// 构造查询字段的通用属性 业务字段由所属功能声明
export const queryField = (key: string, label: string, type: FieldDefinition['type'] = 'text', choices?: FieldDefinition['choices']): FieldDefinition =>
  ({ key, label, type, searchable: true, importable: false, ...(choices ? { choices } : {}) })

// 已读取的有界列表也使用 FieldQuery 的条件格式，并限定可查询字段。
export function matchesLocalFields<T extends object>(
  row: T, filters: readonly FieldFilter[], fields: readonly FieldDefinition[],
) {
  return filters.every(({ field, operator, values }) => {
    if (!fields.some((definition) => definition.searchable && definition.key === field)) return false
    const raw = row[field as keyof T]
    const actual = String(raw ?? '').toLowerCase()
    const [value, end] = values.map((entry) => entry.toLowerCase())
    if (value === undefined) return false
    switch (operator) {
      case 'eq': return actual === value
      case 'in': return values.some((entry) => entry.toLowerCase() === actual)
      case 'contains': return actual.includes(value)
      case 'notContains': return !actual.includes(value)
      case 'range': {
        const timestamp = Date.parse(String(raw))
        return end !== undefined && timestamp >= Date.parse(values[0]!) && timestamp < Date.parse(values[1]!)
      }
      default: return false
    }
  })
}
