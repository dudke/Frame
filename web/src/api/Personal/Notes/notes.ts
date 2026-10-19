import { request, authenticatedBlob, ApiError } from '@/api/common/client'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { t } from '@/i18n'

export interface NoteFile { id: string; noteId: string; fileName: string; length: string }
export interface Note { id: string; title: string; content: string; tags: string[]; isPinned: boolean; createdAt: string; updatedAt: string; version: string; attachments: NoteFile[] }
export interface NotePage { items: Note[]; total: number; page: number; pageSize: number }
export interface NoteOptions { tags: string[]; tagNames: Record<string,string>; maxUploadBytes: string }
export interface NoteDraft { id?: string; title: string; content: string; tags: string; isPinned: boolean; version?: string; attachments: NoteFile[] }

// 私人便签始终明确指定单个组织 避免全局管理的多组织合并改变结果
export function noteHeaders() {
  if (selectedOrganizationIds.value.length !== 1) throw new ApiError(t('请先选择一个组织再执行此操作'), 400)
  return { 'X-Organization-Id': selectedOrganizationIds.value[0]! }
}
export const notesApi = {
  exportQuery: (query: URLSearchParams) => authenticatedBlob('/notes/export?' + query, { headers: noteHeaders(), timeout: 120000 }),
  template: () => authenticatedBlob('/notes/import-template', {headers:noteHeaders()}),
  importWorkbook: (file: File) => {
    const body = new FormData(); body.set('file', file)
    return request<{ inserted: number; skipped: number }>('/notes/import', { method: 'POST', body, headers: noteHeaders(), timeout: 120000 })
  },
  list: (query: URLSearchParams, signal?: AbortSignal) => request<NotePage>('/notes?' + query, { headers: noteHeaders(), signal }),
  options: () => request<NoteOptions>('/notes/options', { headers: noteHeaders() }),
  detail: (id: string) => request<Note>('/notes/' + id, { headers: noteHeaders() }),
  async save(draft: NoteDraft, files: File[]) {
    const body = new FormData()
    body.set('title', draft.title); body.set('contentJson', JSON.stringify(draft.content)); body.set('tags', draft.tags); body.set('isPinned', String(draft.isPinned))
    if (draft.version) body.set('version', draft.version)
    for (const attachment of draft.attachments) body.append('retainedAttachmentIds', attachment.id)
    for (const file of files) body.append('files', file, file.name)
    return request<Note>('/notes' + (draft.id ? '/' + draft.id : ''), { method: draft.id ? 'PUT' : 'POST', body, headers: noteHeaders(), timeout: 120000 })
  },
  remove: (note: Note) => request('/notes/' + note.id + '?version=' + encodeURIComponent(note.version), { method: 'DELETE', headers: noteHeaders() }),
  file: (file: NoteFile, signal?: AbortSignal) => authenticatedBlob('/notes/attachments/' + file.id, { headers: noteHeaders(), signal }),
}

// 附件只按明确的文件类型预览 不执行 HTML 或 SVG 中的脚本
export function previewKind(name: string): 'image' | 'pdf' | 'text' | 'audio' | 'video' | 'download' {
  const extension = name.split('.').pop()?.toLowerCase() || ''
  if (['png','jpg','jpeg','gif','webp','avif','bmp'].includes(extension)) return 'image'
  if (extension === 'pdf') return 'pdf'
  if (['md','markdown','txt','csv','tsv','json','xml','log','yaml','yml','js','ts','cs','css','sql','ini'].includes(extension)) return 'text'
  if (['mp3','wav','ogg','m4a','flac'].includes(extension)) return 'audio'
  if (['mp4','webm','ogv','mov'].includes(extension)) return 'video'
  return 'download'
}
// 取得预览文件使用的内容类型
export function previewMime(name: string) {
  const extension = name.split('.').pop()?.toLowerCase() || ''
  return ({ png:'image/png', jpg:'image/jpeg', jpeg:'image/jpeg', gif:'image/gif', webp:'image/webp', avif:'image/avif', bmp:'image/bmp', pdf:'application/pdf', mp3:'audio/mpeg', wav:'audio/wav', ogg:'audio/ogg', m4a:'audio/mp4', flac:'audio/flac', mp4:'video/mp4', webm:'video/webm', ogv:'video/ogg', mov:'video/quicktime' } as Record<string,string>)[extension] || 'application/octet-stream'
}
// 将文件字节数转换为易读的容量文本
export function fileSize(length: string | number) {
  const value = Number(length)
  return value >= 1048576 ? (value / 1048576).toFixed(1) + ' MB' : value >= 1024 ? (value / 1024).toFixed(1) + ' KB' : value + ' B'
}
