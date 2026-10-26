import { personalOwnerHeaders } from '@/api/Personal/Shared/personal-access'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds } from '@/api/Common/management-context'

export interface Option { id: string; code: string; name: string }
export interface OptionQuery { keyword?: string; code?: string; ids?: string[]; page?: number; pageSize?: number; consumer?: string; action?: 'create' | 'update' | 'read' | 'move' }
type Batch = Record<string, Option[]>
interface Group { keys: Set<string>; consumers: { key: string; resolve: (rows: Option[]) => void; reject: (error: unknown) => void }[] }
const groups = new Map<string, Group>()
// 合并多个选项来源并提交统一查询
function batch(keys: string[], query: OptionQuery = {}, loginOrganization = false, organizationId = selectedOrganizationIds.value[0]): Promise<Batch> {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) if (value !== undefined)
    for (const item of Array.isArray(value) ? value : [value]) search.append(key, String(item))
  const personalModule=query.consumer==='notes'||keys.some(key=>key==='note-notebooks')?'notes':query.consumer?.startsWith('accounting')||keys.some(key=>key.startsWith('accounting-'))?'accounting':null
  const platform = !!personalModule || keys.every(key=>key.startsWith("dictionary:couple_") || key.startsWith("dictionary:personal_") || key.startsWith("personal-"))
  return request<Batch>('/dorp/batch?' + search, { method: 'POST', body: keys, loginOrganization: platform || loginOrganization,
    headers: platform ? (personalModule ? personalOwnerHeaders(personalModule) : {}) : !loginOrganization && organizationId ? { 'X-Organization-Id': organizationId, ...(personalModule?personalOwnerHeaders(personalModule):{}) } : undefined })
}
// 同一轮渲染的字典和 Dorp 自动合并 查询结束即释放 不缓存选项权限
function get(key: string, query: OptionQuery = {}, loginOrganization = false, organization = selectedOrganizationIds.value[0]): Promise<Option[]> {
  const id = JSON.stringify([loginOrganization ? 'login' : organization, query, personalOwnerHeaders('notes'), personalOwnerHeaders('accounting')])
  let group = groups.get(id)
  if (!group) {
    group = { keys: new Set(), consumers: [] }; groups.set(id, group)
    queueMicrotask(async () => {
      groups.delete(id)
      const keys = [...group!.keys]
      try {
        const result: Batch = {}
        for (let offset = 0; offset < keys.length; offset += 16) Object.assign(result, await batch(keys.slice(offset, offset + 16), query, loginOrganization, organization))
        for (const consumer of group!.consumers) consumer.resolve(result[consumer.key] || [])
      } catch (error) { for (const consumer of group!.consumers) consumer.reject(error) }
    })
  }
  group.keys.add(key)
  return new Promise((resolve, reject) => group!.consumers.push({ key, resolve, reject }))
}
export const optionsApi = { batch, get }
