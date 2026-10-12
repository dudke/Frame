// 根据页面声明的来源与外键回显关联名称 保留停用记录的精确查询及来源权限校验
import { request } from '@/api/client'
import { adminApi, type Row } from '@/api/admin'
import { t } from '@/i18n'

export async function referenceNames(
  rows: Row[],
  sources: { resource: string; key: string }[],
  can: (permission: string) => boolean,
) {
  const names: Record<string, string> = {}
  for (const { resource, key } of sources) {
    if (!can(`${resource}:read`) && !can(`${resource}:dorp`)) continue
    try {
      const options = await request<(Row & { name: string })[]>(`/dorp/${resource}`)
      for (const option of options) names[option.id] = option.name
      if (can(`${resource}:read`))
        for (const id of new Set(
          rows
            .map((row) => row[key])
            .filter(Boolean)
            .map(String),
        )) {
          if (names[id]) continue
          try {
            const row = await adminApi.get(resource, id)
            names[id] = String(row.name || row.displayName || t('关联数据不可用'))
          } catch {
            /* 关联不可访问时保留原始值 */
          }
        }
    } catch {
      /* 不阻止主列表读取 */
    }
  }
  return names
}
