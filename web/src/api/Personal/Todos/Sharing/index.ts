import { request } from '@/api/Common/client'
import { listsApi } from '../Lists'
const base = '/personal/todos/lists'

export const sharingApi = {
  lists: listsApi.list,
  shareUsers: (keyword: string) => request<{ id: string; userName: string; name: string }[]>(base + '/users?' + new URLSearchParams({ keyword })),
  invitations: () => request<{ id: string; listName: string }[]>(base + '/invitations'),
  members: (id: string) => request<{ userId: string; userName: string; displayName: string; status: string }[]>(base + '/' + id + '/members'),
  invite: (id: string, userName: string) => request(base + '/' + id + '/invitations', { method: 'POST', body: { userName } }),
  reply: (id: string, accept: boolean) => request(base + '/invitations/' + id + '/reply', { method: 'POST', body: { accept } }),
  remove: (id: string, user: string) => request(base + '/' + id + '/members/' + user, { method: 'DELETE' }),
}
