// 只批量读取当前页引用的标识 名称回显仍遵守来源权限与目标组织
import { optionsApi } from '@/api/Common/options'
import { rowOrganizations, selectedOrganizationIds } from '@/api/Common/management-context'
import { runtimeSettings } from '@/stores/appearance'
import type { Row } from '@/api/Common/admin'

// 读取引用记录名称用于列表回显
export async function referenceNames(rows: Row[], sources: { resource: string; key: string }[], can: (permission: string) => boolean) {
  const names: Record<string, string> = {}
  const groups = new Map<string, { keys: Set<string>; ids: Set<string> }>()
  for (const { resource, key } of sources) {
    if (!can(`${resource}:read`) && !can(`${resource}:dorp`)) continue
    for (const row of rows) {
      if (!row[key]) continue
      const organization = rowOrganizations.get(row.id) || selectedOrganizationIds.value[0] || ''
      const group = groups.get(organization) || { keys: new Set<string>(), ids: new Set<string>() }
      group.keys.add(resource); group.ids.add(String(row[key])); groups.set(organization, group)
    }
  }
  const size = Math.min(200, runtimeSettings.value?.maxPageSize || 200, runtimeSettings.value?.maxFilterValues || 200)
  for (const [organization, group] of groups) {
    const ids = [...group.ids], keys = [...group.keys]
    for (let index = 0; index < ids.length; index += size) {
      try {
        const result = await optionsApi.batch(keys, { ids: ids.slice(index, index + size), pageSize: size }, false, organization)
        for (const options of Object.values(result)) for (const option of options) names[option.id] = option.name
      } catch { /* 不可访问的引用保留原始标识 不阻止主列表读取 */ }
    }
  }
  return names
}
