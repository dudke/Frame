export interface ChatUser {
  id: string
  userName: string
  name: string
  avatarData: string | null
  remark?: string
  blockVersion?: number
}
export interface ChatAttachment {
  id: string
  fileName: string
  contentType: string
  length: string
  conversationId: string
  messageId: string | null
}
export interface ChatMessage {
  isSystem?: boolean
  attachment?: ChatAttachment | null
  id: string
  ownerUserId: string
  conversationId: string
  sequence: string
  body: string
  clientRequestId: string
  createdAt: string
}
export interface ChatMember {
  id: string
  version: number
  pinned: boolean
  hidden: boolean
  readSequence: string
}
export interface Conversation {
  contactId?: string
  id: string
  member: ChatMember
  user: ChatUser | null
  last: Pick<ChatMessage, 'body' | 'createdAt'> | null
  unread: number
}
export interface Contact {
  contact: { id: string; version: number }
  user: ChatUser
  blocked: boolean
  blockVersion: number
}
export interface Application {
  request: { id: string; version: number; status: string }
  user: ChatUser
  incoming: boolean
}
export interface Block {
  block: { id: string; version: number }
  user: ChatUser
}
export interface ContactsPage {
  items: Contact[]
  total: number
  requests: Application[]
  requestTotal: number
  blocks: Block[]
  blockTotal: number
}
