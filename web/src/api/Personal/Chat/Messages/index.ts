import { createUuid } from '@/api/Common/uuid'
import { request } from '@/api/Common/client'
import type { Conversation, ChatMessage, ChatAttachment } from '../Shared/types'
const base = '/personal/chat/messages'
export const messagesApi = {
  list: (page: number, keyword = '', signal?: AbortSignal) =>
    request<{ items: Conversation[]; total: number }>(
      base + '?' + new URLSearchParams({ page: String(page), keyword }),
      { signal },
    ),
  unread: () => request<{ unread: number }>(base + '/unread'),
  open: (targetUserId: string) =>
    request<string>(base + '/open', {
      method: 'POST',
      body: { targetUserId, clientRequestId: createUuid() },
    }),
  history: (id: string, cursor: { before?: string; after?: string; filters?: string } = {}) =>
    request<{ items: ChatMessage[]; hasMore: boolean; lastSequence: string }>(
      base + '/' + id + '?' + new URLSearchParams({ pageSize: '50', ...cursor }),
    ),
  send: (id: string, body: string, clientRequestId: string, attachmentId?: string) =>
    request<ChatMessage>(base + '/' + id + '/send', {
      method: 'POST',
      body: { body, clientRequestId, attachmentId },
    }),
  upload: (id: string, file: File, clientRequestId: string) => {
    const body = new FormData()
    body.append('file', file)
    body.append('clientRequestId', clientRequestId)
    return request<ChatAttachment>(base + '/' + id + '/attachments', { method: 'POST', body })
  },
  read: (id: string, messageId: string) =>
    request(base + '/' + id + '/read', { method: 'POST', body: { messageId } }),
  preferences: (row: Conversation, pinned: boolean, hidden: boolean) =>
    request(base + '/' + row.id + '/preferences', {
      method: 'PUT',
      body: { version: row.member.version, pinned, hidden, clientRequestId: createUuid() },
    }),
}

export type IncomingCall = { id: string; conversationId: string; callerName: string; kind: 'voice' | 'video' }

const calls = '/personal/chat/calls'
export const callsApi = {
  incoming: () => request<{ enabled: boolean; incoming: IncomingCall | null }>(calls + '/incoming'),
  start: (id: string, kind: 'voice' | 'video') =>
    request<{ url: string }>(calls + '/conversations/' + encodeURIComponent(id), {
      method: 'POST', body: { kind },
    }),
  join: (id: string) => request<{ url: string }>(calls + '/' + encodeURIComponent(id) + '/join', {
    method: 'POST',
  }),
}
