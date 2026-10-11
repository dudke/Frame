// 共用查询转换逻辑 具体字段在各业务模块的 queryFields 配置
// 控件类型默认取后端字段元数据 可在 type 中指定 text date number boolean
import type { FieldDefinition } from './api/admin'
import type { Field } from './module-common'
export interface QueryField {
  key: string
  type?: FieldDefinition['type']
  dorp?: string
}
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
      !field.key.endsWith('Id') &&
      !['isDeleted', 'databaseName'].includes(field.key),
  )
}
export function selectQueryFields(fields: FieldDefinition[], configured: QueryField[] = []) {
  return configured.flatMap((config) => {
    const field = configureQueryFields(fields, configured).find(
      (item) => item.key === config.key && item.searchable,
    )
    return field ? [{ ...field, type: config.type ?? field.type }] : []
  })
}
