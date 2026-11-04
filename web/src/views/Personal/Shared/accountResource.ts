// 账号列表复用系统字段查询与分页，始终通过账号 API 读取归属范围。
import { request } from '@/api/Common/client'
import type { FieldDefinition, Page, Query, Row } from '@/api/Common/admin'
export function accountRequests(base: string, pagePath = base, headers:()=>Record<string,string> = ()=>({})) {
  return {
    fields: () => request<FieldDefinition[]>(base + '/fields',{headers:headers()}),
    page: async (query: Query, signal?: AbortSignal): Promise<Page> => {
      const params = new URLSearchParams({
        page: String(query.page),
        pageSize: String(query.pageSize),
      })
      if (query.filters?.length) params.set('filters', JSON.stringify(query.filters))
      const data = await request<Page>(pagePath + '?' + params, { signal, headers:headers() })
      return { ...data, page: query.page, pageSize: query.pageSize }
    },
    get: (id: string) => request<Row>(base + '/' + id,{headers:headers()}),
  }
}
