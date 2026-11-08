// 集成维护接口 分页查询携带统一字段条件 写操作由服务端验证组织权限
import { request } from '@/api/Common/client'
export interface Page<T> { items: T[]; total: number; page: number; pageSize: number }
export interface MailConfig { updatedAt?: string | null; code?: string; name?: string; isDefault?: boolean; verifiedAt?: string | null; host: string; port: number; security: string; from: string; userName: string; password: string; enabled: boolean; hasPassword?: boolean; configured?: boolean }
export type MailAccount = Omit<MailConfig,'password'|'hasPassword'|'configured'> & {code:string;name:string}
export interface MailAttachment { key: string; name: string; length: number }
export interface MailDraft { updatedAt?: string | null; accountCode?: string; attachmentsJson: string; id: string; to: string; subject: string; body: string; html: boolean; status: string; createdAt: string; error: string }
export type MailDraftSummary = Pick<MailDraft, 'id'|'to'|'subject'|'status'|'createdAt'|'error'>
export interface MailHistory { id: string; messageId: string; to: string; subject: string; isSuccess: boolean; result: string; elapsedMilliseconds: number; createdAt: string }
export interface RedisConfig { updatedAt?: string | null; code?: string; name?: string; isDefault?: boolean; verifiedAt?: string | null; host: string; port: number; database: number; ssl: boolean; user: string; password: string; enabled: boolean; hasPassword?: boolean }
export type RedisAccount = Omit<RedisConfig,'password'|'hasPassword'> & {code:string;name:string}
export interface RedisHistory { id: string; host: string; port: number; database: number; ssl: boolean; actorName: string; isSuccess: boolean; elapsedMilliseconds: number; result: string; createdAt: string }
export interface Job { updatedAt?: string | null; taskGroup: string; id: string; code: string; name: string; cron: string; timeZone: string; task: string; payload: string; enabled: boolean; createdAt: string }
export interface InternalJob { name:string; title:string; interval:string; state:string; enabled:boolean; nextFireAt:string|null; previousFireAt:string|null }
export interface JobLog { id: string; jobId: string; jobName: string; trigger: string; status: string; result: string; elapsedMilliseconds: number; createdAt: string; completedAt: string | null }
export const query = (values: Record<string, string | number | boolean | undefined>) => '?' + new URLSearchParams(Object.entries(values).filter(([,value]) => value !== undefined && value !== '').map(([key,value]) => [key,String(value)])).toString()
export const integrations = {
  uploadAttachment: (file: File, forSend = false) => { const body=new FormData();body.append('file',file);return request<MailAttachment>(forSend ? '/mail/send/attachments' : '/mail/attachments',{method:'POST',body,timeout:60000}) },
  sendMail: (body: Pick<MailDraft,'to'|'subject'|'body'|'html'|'accountCode'|'updatedAt'> & {attachments: MailAttachment[]}, id?: string) => request<string>('/mail/send' + query({id}), {method:'POST',body,timeout:60000}),
  mailConfig: (code?: string) => request<MailConfig>('/mail/config'+query({code})),
  mailAccounts: () => request<MailAccount[]>('/mail/accounts'),
  selectMailAccount: (code:string) => request('/mail/accounts/'+encodeURIComponent(code)+'/select',{method:'POST'}),
  saveMailConfig: (body: MailConfig) => request<string>('/mail/config', {method:'PUT',body}),
  testMail: (code?:string) => request('/mail/test'+query({code}), {method:'POST'}),
  drafts: (page: number, pageSize: number, search: string, filters?: string) => request<Page<MailDraftSummary>>('/mail/drafts' + query({page,pageSize,search,filters})),
  history: (page: number, pageSize: number, search: string, success?: boolean, filters?: string) => request<Page<MailHistory>>('/mail/history' + query({page,pageSize,search,success,filters})),
  message: (id: string) => request<MailDraft>('/mail/messages/' + id),
  saveDraft: (body: Pick<MailDraft,'to'|'subject'|'body'|'html'|'accountCode'|'updatedAt'> & {attachments: MailAttachment[]}, id?: string) => request<Pick<MailDraft,'id'|'updatedAt'>>('/mail/drafts' + query({id}), {method:'POST',body}),
  deleteDraft: (id: string) => request('/mail/drafts/' + id, {method:'DELETE'}),
  sendDraft: (id: string, accountCode?:string) => request('/mail/drafts/' + id + '/send'+query({accountCode}), {method:'POST',timeout:60000}),
  redisHistory: (page: number, pageSize: number, filters?: string) => request<Page<RedisHistory>>('/redis/history' + query({page,pageSize,filters})),
  redisConfig: (code?:string) => request<RedisConfig>('/redis/config'+query({code})),
  redisAccounts: () => request<RedisAccount[]>('/redis/accounts'),
  redisBrowse: (code:string,cursor:string) => request<{cursor:string;keys:string[];total:number}>('/redis/browse'+query({code,cursor})),
  redisBrowseValue: (code:string,key:string) => request<{type:string;count:number;value:unknown;ttlSeconds:number|null}>('/redis/browse/value'+query({code,key})),
  selectRedis: (code:string) => request('/redis/accounts/'+encodeURIComponent(code)+'/select',{method:'POST'}),
  saveRedis: (body: RedisConfig) => request<string>('/redis/config', {method:'PUT',body}),
  testRedis: (code?:string) => request<{success: boolean; milliseconds: number}>('/redis/test'+query({code}), {method:'POST'}),
  writeRedis: (body: {key: string; value: string; ttlSeconds: number},code?:string) => request('/redis/values'+query({code}), {method:'POST',body}),
  readRedis: (key: string,code?:string) => request<{exists: boolean; value: string | null}>('/redis/values' + query({key,code})),
  internalJobs: () => request<{schedulerStarted:boolean;items:InternalJob[]}>('/scheduled-jobs/internal'),
  setInternalJobEnabled: (name:string,enabled:boolean) => request('/scheduled-jobs/internal/'+encodeURIComponent(name)+'/enabled',{method:'PUT',body:{enabled}}),
  internalJobLogs: (name:string) => request<{createdAt:string;status:string}[]>('/scheduled-jobs/internal/'+encodeURIComponent(name)+'/logs'),
  jobs: (page: number, pageSize: number, search: string, filters?: string) => request<Page<Job>>('/job-maintenance' + query({page,pageSize,search,filters})),
  saveJob: (body: Omit<Job,'id'|'createdAt'>, id?: string) => request<Job>('/job-maintenance' + query({id}), {method:'POST',body}),
  triggerJob: (id: string) => request('/job-maintenance/' + id + '/trigger', {method:'POST'}),
  deleteJob: (id: string) => request('/job-maintenance/' + id, {method:'DELETE'}),
  jobLogs: (page: number, pageSize: number, search: string, status: string, jobId?: string, filters?: string) => request<Page<JobLog>>('/job-maintenance/logs' + query({page,pageSize,search,status,jobId,filters})),
}
