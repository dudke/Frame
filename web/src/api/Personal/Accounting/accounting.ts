// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
import { personalOwnerHeaders } from '@/api/Personal/Shared/personal-access'
export interface CurrencyOption {code:string;name:string;decimals:number;exchangeRate:number}
import { request, authenticatedBlob } from '@/api/Common/client'
import type { FieldDefinition, Page, Query, Row } from '@/api/Common/admin'

export interface AccountingFile { id: string; entryId: string; fileName: string; length: string }
export interface Entry { id: string; kind: string; readOnly?:boolean; transferDirection?:'in'|'out'|'both'; amount: number; currency:string; exchangeRate:number; baseAmount:number; accountId: string; toAccountId: string | null; categoryId: string | null; occurredAt: string; remark: string; content: string; merchant: string; tags: string; attachments: AccountingFile[]; source: string; clientRequestId: string; updatedAt: string }
export interface Account { sharedSpaceId?:string|null; createdByUserId?:string|null; id: string; name: string; openingBalance: number; balance: number; updatedAt: string }
export interface Category { isDefault?:boolean; sharedSpaceId?:string|null; createdByUserId?:string|null; isOwn?:boolean; id: string; name: string; kind: string; parentId: string|null; monthlyBudget: number; updatedAt: string }
export interface Settings { accounts: Account[]; categories: Category[] }
export interface EntryPage { items: Entry[]; total: number; totals: { kind: string; amount: number }[] }
export interface Statistic { categoryId: string|null; kind: string; amount: number }
export interface OverviewRecent {id:string;kind:string;amount:number;currency:string;occurredAt:string;categoryName:string;accountName:string}
export interface Workspace {contributorOptions:{userId:string;name:string}[];accounts:{id:string;name:string;sharedSpaceId:string|null}[];contributors:{userId:string;name:string;count:number;income:number;expense:number;transfer:number}[];currencies:CurrencyOption[];income:number;expense:number;netAssets:number;accountCount:number;spending:{categoryId:string;name:string;amount:number}[];budget:{total:number;spent:number;items:{id:string;name:string;amount:number;spent:number}[]};recent:OverviewRecent[]}

export interface EntryContext { accounts: Pick<Account,'id'|'name'|'sharedSpaceId'|'createdByUserId'>[]; categories: Pick<Category,'id'|'name'|'kind'|'parentId'|'sharedSpaceId'|'createdByUserId'|'isOwn'>[]; maxUploadMB: number; selectedCurrency?:string; currencies?:CurrencyOption[]; selectedAccountId?: string; templates?: QuickTemplate[]; historyTags?:string[] }
export interface BudgetItem { categoryId: string; name: string; amount: number }
export interface BudgetData { categories: Category[]; items: BudgetItem[]; version: string|null; spent: {categoryId:string;amount:number}[] }
export interface TemplateContent { currency:string; kind: string; categoryId: string; amount: number; tags: string; items: BudgetItem[] }
export interface QuickTemplate {id:string;name:string;content:Pick<TemplateContent,'kind'|'categoryId'|'amount'|'currency'|'tags'>}
export interface AccountingTemplate { id:string; name:string; type:string; updatedAt:string; content:TemplateContent }
export interface BudgetHistory { id:string; month:string; createdAt:string; items:BudgetItem[] }
// 仅用登录组织进行菜单授权，数据归账号或共享空间，不跟随管理组织筛选。
function headers() {
  return personalOwnerHeaders('accounting')
}
export const accountingApi = {
  invitations: () => request<{id:string;accountName:string;inviter:string}[]>('/personal/accounting/accounts/invitations',{headers:headers()}),
  shareUsers: (keyword:string) => request<{id:string;userName:string;name:string;organizations:string[]}[]>('/personal/accounting/accounts/users?keyword='+encodeURIComponent(keyword)),
  replyInvitation: (id:string,accept:boolean) => request('/personal/accounting/accounts/invitations/'+id+'/reply',{method:'POST',body:{accept},headers:headers()}),
  members: (id:string) => request<{ownerUserId:string;endedAt:string|null;members:{id:string;userId:string;name:string;status:string}[]}>('/personal/accounting/accounts/'+id+'/members',{headers:headers()}),
  invite: (id:string,userName:string) => request('/personal/accounting/accounts/'+id+'/invitations',{method:'POST',body:{userName},headers:headers()}),
  removeMember: (id:string,user:string) => request('/personal/accounting/accounts/'+id+'/members/'+user,{method:'DELETE',headers:headers()}),
  currencyDetail: (id:string) => request<Row>('/personal/accounting/currencies/'+id,{headers:headers()}),
  createCurrency: (body:object) => request('/personal/accounting/currencies',{method:'POST',body,headers:headers()}),
  saveCurrency: (id:string,body:object) => request('/personal/accounting/currencies/'+id,{method:'PUT',body,headers:headers()}),
  templatePage: (query:Query,signal?:AbortSignal) => request<Page>('/personal/accounting/templates/page?'+new URLSearchParams({page:String(query.page),pageSize:String(query.pageSize),filters:JSON.stringify(query.filters||[])}),{headers:headers(),signal}),
  templateContext: () => request<Pick<EntryContext,'categories'|'currencies'>>('/personal/accounting/templates/context',{headers:headers()}),
  templateDetail: (id:string) => request<Row>('/personal/accounting/templates/'+id,{headers:headers()}),
  templates: (budget=false) => request<AccountingTemplate[]>('/personal/accounting/'+(budget?'budget-templates':'templates'),{headers:headers()}),
  saveTemplate: (input:object,id?:string,budget=false) => request('/personal/accounting/'+(budget?'budget-templates':'templates')+(id?'/'+id:''),{method:id?'PUT':'POST',body:input,headers:headers()}),
  deleteTemplate: (id:string,version:string,budget=false) => request('/personal/accounting/'+(budget?'budget-templates':'templates')+'/'+id+'?'+new URLSearchParams({version}),{method:'DELETE',headers:headers()}),
  quick: (id:string,accountId:string|number,clientRequestId:string) => request<Entry>('/personal/accounting/quick/'+id,{method:'POST',body:{accountId,clientRequestId},headers:headers()}),
  createAccount: (name:string,entryId?:string) => request<Account>('/personal/accounting/capture'+(entryId?'/'+entryId:'')+'/accounts',{method:'POST',body:{name},headers:headers()}),
  budget: (month:string,from:string,until:string) => request<BudgetData>('/personal/accounting/budgets?'+new URLSearchParams({month,from,until}),{headers:headers()}),
  saveBudget: (body:object) => request<{version:string}>('/personal/accounting/budgets',{method:'POST',body,headers:headers()}),
  budgetHistory: (query:Query) => request<{items:BudgetHistory[];total:number}>('/personal/accounting/budgets/history?'+new URLSearchParams({page:String(query.page),pageSize:String(query.pageSize),filters:JSON.stringify(query.filters||[])}),{headers:headers()}),
  fields: (section:string) => request<FieldDefinition[]>('/personal/accounting/'+(section==='entries'?'':section+'/')+'fields',{headers:headers()}),
  page: (section:string, query:Query, signal?:AbortSignal, accountId?:string, dates?:{from?:string;until?:string}) => {
    const params=new URLSearchParams({page:String(query.page),pageSize:String(query.pageSize),filters:JSON.stringify(query.filters||[])})
    if(section==='entries') {
      if(accountId)params.set('accountId',accountId)
      if(dates?.from)params.set('from',dates.from)
      if(dates?.until)params.set('until',dates.until)
    }
    return request<Page & {totals?:{kind:string;amount:number}[]}>('/personal/accounting'+(section==='entries'?'':'/'+section)+'?'+params,{headers:headers(),signal})
  },
  defaultAccount: (id:string) => request('/personal/accounting/accounts/'+id+'/default',{method:'PUT',headers:headers()}),
  accountDetail: (id:string) => request<Row>('/personal/accounting/accounts/'+id,{headers:headers()}),
  createCategory: (input:object, entryId?:string) => request<Category>('/personal/accounting/capture'+(entryId?'/'+entryId:'')+'/categories',{method:'POST',body:input,headers:headers()}),
  context: () => request<Pick<EntryContext,'accounts'|'categories'|'currencies'|'selectedAccountId'>>('/personal/accounting/context', { headers: headers() }),
  captureContext: (id?:string) => request<EntryContext>('/personal/accounting/capture-context'+(id?'/'+id:''),{headers:headers()}),
  workspace: (from: string, until: string, signal?: AbortSignal, accountId?: string, contributorId?: string, includeBudget = true) => request<Workspace>('/personal/accounting/overview?' + new URLSearchParams({ from, until,...(accountId?{accountId}:{}),...(contributorId?{contributorId}:{}),includeBudget:String(includeBudget),recurring:'true',month:new Date(from).getFullYear()+'-'+String(new Date(from).getMonth()+1).padStart(2,'0') }), { headers: headers(), signal }),
  summary: (from: string, until: string, signal?: AbortSignal, accountId?: string, contributorId?: string) => request<Pick<Workspace,'income'|'expense'>>('/personal/accounting/overview?' + new URLSearchParams({ from, until, ...(accountId?{accountId}:{}), ...(contributorId?{contributorId}:{}), summary:'true', includeBudget:'false', month:new Date(from).getFullYear()+'-'+String(new Date(from).getMonth()+1).padStart(2,'0') }), { headers: headers(), signal }),
  detail: (id: string) => request<Entry>('/personal/accounting/'+id, { headers: headers() }),
  file: (file: {id:string}, signal?: AbortSignal) => authenticatedBlob('/personal/accounting/attachments/'+file.id, { headers: headers(), signal }),
  capture: (input: object, files: File[], retained: string[], id?: string) => {
    const body=new FormData();body.set('payload',JSON.stringify(input));files.forEach(file=>body.append('files',file,file.name));retained.forEach(value=>body.append('retainedAttachmentIds',value))
    return request<Entry>('/personal/accounting/capture'+(id?'/'+id:''),{method:id?'PUT':'POST',body,headers:headers(),timeout:120000})
  },
  saveSetting: (type: string, input: object, id?: string) => request('/personal/accounting/' + type + (id ? '/' + id : ''), { method: id ? 'PUT' : 'POST', body: input, headers: headers() }),
  remove: (type: string, id: string, version: string) => request('/personal/accounting/' + type + '/' + id + '?' + new URLSearchParams({ version }), { method: 'DELETE', headers: headers() }),
  export: (query: URLSearchParams) => authenticatedBlob('/personal/accounting/export?' + query, { headers: headers() }),
  template: () => authenticatedBlob('/personal/accounting/import-template', { headers: headers() }),
  import: (file: File) => { const body = new FormData(); body.set('file', file); return request<{ inserted: number; skipped: number }>('/personal/accounting/import', { method: 'POST', body, headers: headers(), timeout: 120000 }) },
}
