// 页面路由 /personal/notes/entries
// 页面路由 /personal/notes/history
// 页面路由 /personal/notes/notebooks
import { request, authenticatedBlob } from '@/api/Common/client'
import { personalOwnerHeaders } from '@/api/Personal/Shared/personal-access'

export interface NoteFile { id: string; noteId: string; fileName: string; length: string }
export interface Note { id: string; notebookId: string; title: string; content: string; tags: string[]; isPinned: boolean; createdAt: string; updatedAt: string; version: string; attachments: NoteFile[] }
export interface Notebook { id: string; name: string; updatedAt: string; createdAt: string; createdByUserId?: string; icon?: string; isShared?: boolean }
export interface NotebookResult { books: Notebook[]; counts: { notebookId: string | null; count: number; latest: string }[] }
export interface NotePage { items: Note[]; total: number; page: number; pageSize: number }
export interface NoteOptions { notebookName: string; tags: string[]; tagNames: Record<string,string>; maxUploadBytes: string }
export type NoteOperation = 'create' | 'update' | 'move' | 'delete' | 'import' | 'baseline'
export interface NoteHistory { id: string; noteId: string; notebookId: string; notebookName: string; previousNotebookName: string; title: string; operation: NoteOperation; createdAt: string; versionAt: string }
export interface NoteHistoryDetail extends NoteHistory { content: string | null; changes?: {field:string;before:string;after:string}[] | null; tags: string[]; isPinned: boolean; attachments: { fileName: string; length: number }[] }
export interface NoteHistoryPage { items: NoteHistory[]; total: number; page: number; pageSize: number }
export interface NoteDraft { id?: string; notebookId: string | null; title: string; content: string; tags: string; isPinned: boolean; version?: string; attachments: NoteFile[] }

// 便签请求仅携带已选择账号，不携带顶部组织筛选。
export function noteHeaders() {
  return personalOwnerHeaders('notes')
}
export const notesApi = {
  history: (query: URLSearchParams, signal?: AbortSignal) => request<NoteHistoryPage>('/personal/notes/history?' + query, { headers: noteHeaders(), signal }),
  historyDetail: (id: string, signal?: AbortSignal) => request<NoteHistoryDetail>('/personal/notes/history/' + id + '?changes=true', { headers: noteHeaders(), signal }),
  notebooks: () => request<NotebookResult>('/personal/notes/notebooks', { headers: noteHeaders() }),
  saveNotebook: (name: string, book?: Notebook, icon?: string) => request('/personal/notes/notebooks' + (book ? '/' + book.id : ''), { method: book ? 'PUT' : 'POST', body: { name, version: book?.updatedAt || undefined, icon }, headers: noteHeaders() }),
  removeNotebook: (book: Notebook) => request('/personal/notes/notebooks/' + book.id + '?version=' + encodeURIComponent(book.updatedAt), { method: 'DELETE', headers: noteHeaders() }),
  pin: (id:string, isPinned:boolean, version:string) => request<{isPinned:boolean;version:string}>('/personal/notes/'+id+'/pin',{method:'PUT',body:{isPinned,version},headers:noteHeaders()}),
  shareUsers: (keyword:string) => request<{id:string;userName:string;name:string;organizations:string[]}[]>('/personal/notes/notebooks/users?'+new URLSearchParams({keyword}),{headers:noteHeaders()}),
  invitations: () => request<{id:string;notebookName:string}[]>('/personal/notes/notebooks/invitations',{headers:noteHeaders()}),
  members: (id:string) => request<{userId:string;userName:string;displayName:string;status:string}[]>('/personal/notes/notebooks/'+id+'/members',{headers:noteHeaders()}),
  invite: (id:string,userName:string) => request('/personal/notes/notebooks/'+id+'/invitations',{method:'POST',body:{userName},headers:noteHeaders()}),
  reply: (id:string,accept:boolean) => request('/personal/notes/notebooks/invitations/'+id+'/reply',{method:'POST',body:{accept},headers:noteHeaders()}),
  removeMember: (id:string,user:string) => request('/personal/notes/notebooks/'+id+'/members/'+user,{method:'DELETE',headers:noteHeaders()}),
  move: (note: Note, notebookId: string) => request('/personal/notes/' + note.id + '/notebook', { method: 'PUT', body: { notebookId, version: note.version }, headers: noteHeaders() }),
  exportQuery: (query: URLSearchParams) => authenticatedBlob('/personal/notes/export?' + query, { headers: noteHeaders(), timeout: 120000 }),
  template: () => authenticatedBlob('/personal/notes/import-template', {headers:noteHeaders()}),
  importWorkbook: (file: File, notebookId = '0') => {
    const body = new FormData(); body.set('file', file)
    return request<{ inserted: number; skipped: number }>('/personal/notes/import?notebookId=' + encodeURIComponent(notebookId), { method: 'POST', body, headers: noteHeaders(), timeout: 120000 })
  },
  list: (query: URLSearchParams, signal?: AbortSignal) => request<NotePage>('/personal/notes?' + query, { headers: noteHeaders(), signal }),
  options: (notebookId: string | null = null) => request<NoteOptions>('/personal/notes/options' + (notebookId===null?'':'?notebookId='+encodeURIComponent(notebookId)), { headers: noteHeaders() }),
  detail: (id: string) => request<Note>('/personal/notes/' + id, { headers: noteHeaders() }),
  async save(draft: NoteDraft, files: File[]) {
    const body = new FormData()
    body.set('notebookId', draft.notebookId || '0')
    body.set('title', draft.title); body.set('contentJson', JSON.stringify(draft.content)); body.set('tags', draft.tags); body.set('isPinned', String(draft.isPinned))
    if (draft.version) body.set('version', draft.version)
    for (const attachment of draft.attachments) body.append('retainedAttachmentIds', attachment.id)
    for (const file of files) body.append('files', file, file.name)
    return request<Note>('/personal/notes' + (draft.id ? '/' + draft.id : ''), { method: draft.id ? 'PUT' : 'POST', body, headers: noteHeaders(), timeout: 120000 })
  },
  remove: (note: Note) => request('/personal/notes/' + note.id + '?version=' + encodeURIComponent(note.version), { method: 'DELETE', headers: noteHeaders() }),
  file: (file: NoteFile, signal?: AbortSignal) => authenticatedBlob('/personal/notes/attachments/' + file.id, { headers: noteHeaders(), signal }),
}

export { previewKind, previewMime, fileSize } from '@/components/Common/Files/media'
