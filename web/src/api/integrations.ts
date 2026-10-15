// 集成维护接口 分页查询携带统一字段条件 写操作由服务端验证组织权限
import { request } from './client'
export interface Page<T> { items: T[]; total: number; page: number; pageSize: number }
export interface MailConfig { host: string; port: number; security: string; from: string; userName: string; password: string; enabled: boolean; hasPassword?: boolean; configured?: boolean }
export interface MailAttachment { key: string; name: string; length: number }
export interface MailDraft { attachmentsJson: string; id: string; to: string; subject: string; body: string; html: boolean; status: string; createdAt: string; error: string }
export interface MailHistory { id: string; messageId: string; to: string; subject: string; isSuccess: boolean; result: string; elapsedMilliseconds: number; createdAt: string }
export interface RedisConfig { host: string; port: number; database: number; ssl: boolean; user: string; password: string; enabled: boolean; hasPassword?: boolean }
export interface RedisHistory { id: string; host: string; port: number; database: number; ssl: boolean; actorName: string; isSuccess: boolean; elapsedMilliseconds: number; result: string; createdAt: string }
export interface Job { taskGroup: string; id: string; code: string; name: string; cron: string; timeZone: string; task: string; payload: string; enabled: boolean; createdAt: string }
export interface JobLog { id: string; jobId: string; jobName: string; trigger: string; status: string; result: string; elapsedMilliseconds: number; createdAt: string; completedAt: string | null }
export const query = (values: Record<string, string | number | boolean | undefined>) => '?' + new URLSearchParams(Object.entries(values).filter(([,value]) => value !== undefined && value !== '').map(([key,value]) => [key,String(value)])).toString()
export const integrations = {
  uploadAttachment: (file: File) => { const body=new FormData();body.append('file',file);return request<MailAttachment>('/mail/attachments',{method:'POST',body,timeout:60000}) },
  mailConfig: () => request<MailConfig>('/mail/config'),
  saveMailConfig: (body: MailConfig) => request('/mail/config', {method:'PUT',body}),
  testMail: () => request('/mail/test', {method:'POST'}),
  drafts: (page: number, pageSize: number, search: string, filters?: string) => request<Page<MailDraft>>('/mail/drafts' + query({page,pageSize,search,filters})),
  history: (page: number, pageSize: number, search: string, success?: boolean, filters?: string) => request<Page<MailHistory>>('/mail/history' + query({page,pageSize,search,success,filters})),
  message: (id: string) => request<MailDraft>('/mail/messages/' + id),
  saveDraft: (body: Pick<MailDraft,'to'|'subject'|'body'|'html'> & {attachments: MailAttachment[]}, id?: string) => request<MailDraft>('/mail/drafts' + query({id}), {method:'POST',body}),
  deleteDraft: (id: string) => request('/mail/drafts/' + id, {method:'DELETE'}),
  sendDraft: (id: string) => request('/mail/drafts/' + id + '/send', {method:'POST',timeout:60000}),
  redisHistory: (page: number, pageSize: number, filters?: string) => request<Page<RedisHistory>>('/redis/history' + query({page,pageSize,filters})),
  redisConfig: () => request<RedisConfig>('/redis/config'),
  saveRedis: (body: RedisConfig) => request('/redis/config', {method:'PUT',body}),
  testRedis: () => request<{success: boolean; milliseconds: number}>('/redis/test', {method:'POST'}),
  writeRedis: (body: {key: string; value: string; ttlSeconds: number}) => request('/redis/values', {method:'POST',body}),
  readRedis: (key: string) => request<{exists: boolean; value: string | null}>('/redis/values' + query({key})),
  jobs: (page: number, pageSize: number, search: string, filters?: string) => request<Page<Job>>('/job-maintenance' + query({page,pageSize,search,filters})),
  saveJob: (body: Omit<Job,'id'|'createdAt'>, id?: string) => request<Job>('/job-maintenance' + query({id}), {method:'POST',body}),
  triggerJob: (id: string) => request('/job-maintenance/' + id + '/trigger', {method:'POST'}),
  deleteJob: (id: string) => request('/job-maintenance/' + id, {method:'DELETE'}),
  jobLogs: (page: number, pageSize: number, search: string, status: string, jobId?: string, filters?: string) => request<Page<JobLog>>('/job-maintenance/logs' + query({page,pageSize,search,status,jobId,filters})),
}
