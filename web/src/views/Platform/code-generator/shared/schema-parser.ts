// 解析粘贴的字段模板并校验格式
// 字段模板只接受约定表头 支持 Markdown 表格和复制自表格的制表符文本
import type { SchemaField } from '@/views/platform/code-generator/shared/SchemaFields.vue'

const headers = ['字段名称', '字段类型', '字段描述', '是否为空', '默认值']
const queryTypes: Record<string, string> = {
  NAME: 'text',
  DATE: 'date',
  INT: 'number',
  DECIMAL: 'number',
  BOOL: 'boolean',
}
// 解析字段表格并报告不支持的定义
export function parseSchemaTable(source: string): SchemaField[] {
  let columns: string[] | null = null
  const result: SchemaField[] = []
  for (const line of source.split(/\r?\n/).filter((line) => line.trim())) {
    const parts = (
      line.includes('|')
        ? line
            .trim()
            .replace(/^\||\|$/g, '')
            .split(/(?<!\\)\|/)
        : line.split('\t')
    ).map((value) => value.trim().replace(/\\\|/g, '|'))
    if (parts.every((value) => /^[-:\s]*$/.test(value))) continue
    if (parts.includes('字段名称')) {
      if (
        columns ||
        result.length ||
        headers.some((name) => parts.filter((value) => value === name).length !== 1) ||
        parts.some((value) => value && !headers.includes(value))
      )
        throw new Error('表头必须为字段名称、字段类型、字段描述、是否为空、默认值')
      columns = parts
      continue
    }
    const layout =
      columns ??
      (parts.length === 6
        ? ['字段名称', '字段类型', '字段描述', '是否为空', '', '默认值']
        : headers)
    if (parts.length !== layout.length || layout.some((name, index) => !name && parts[index]))
      throw new Error('表结构格式错误，请提供字段名称、字段类型、字段描述、是否为空、默认值五列')
    const values = Object.fromEntries(layout.map((name, index) => [name, parts[index]!]))
    const name = values['字段名称']!
    const type = values['字段类型']!.toUpperCase()
    const description = values['字段描述']!
    const nullable = values['是否为空']!.toLowerCase()
    const defaultValue = values['默认值']!
    if (
      !/^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$/.test(name) ||
      !description ||
      !queryTypes[type] ||
      !['是', '否', 'true', 'false', 'yes', 'no'].includes(nullable)
    )
      throw new Error('字段名称、字段类型、字段描述或是否为空填写有误')
    result.push({
      name,
      type,
      description,
      englishName: '',
      nullable: ['是', 'true', 'yes'].includes(nullable),
      isPrimaryKey: false,
      referenceResource: '',
      defaultValue:
        defaultValue === ''
          ? null
          : defaultValue === "''" || defaultValue === '""'
            ? ''
            : defaultValue,
      query: false,
      queryType: queryTypes[type]!,
      create: true,
      edit: true,
    })
  }
  return result
}
