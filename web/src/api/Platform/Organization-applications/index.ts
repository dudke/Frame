import { request } from '@/api/Common/client'
import type { FieldDefinition, Page, Query, Row } from '@/api/Common/admin'
const endpoint = '/platform/organization-applications'
export const applicationsApi = {
  fields: () => request<FieldDefinition[]>(endpoint + '/fields', { loginOrganization: true }),
  page: (query: Query, signal?: AbortSignal) => {
    const search = new URLSearchParams({ page: String(query.page), pageSize: String(query.pageSize) })
    if (query.filters?.length) search.set('filters', JSON.stringify(query.filters))
    return request<Page>(endpoint + '?' + search, { signal, loginOrganization: true })
  },
  review: (id: string, approve: boolean, note: string) => request<{status:string;smsStatus:string}>(endpoint + '/' + id + '/review', { method: 'POST', loginOrganization: true, body: { approve, note }, timeout: 180000 }),
}
