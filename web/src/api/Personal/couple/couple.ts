// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
// 页面路由 /personal/couple/plans
import { request, authenticatedBlob, ApiError } from '@/api/common/client'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/common/admin'

export interface CoupleContent {
  location:string;allDay:boolean;startsAtUtc:string|null;endsAtUtc:string|null;requireConfirmation:boolean;
  minimumBudget:number;maximumBudget:number;revealAtUtc:string|null;unlockAtUtc:string|null;selectedIds:string[];
  taste:string;avoid:string;allergies:string;clothing:string;shoe:string;preferences:string;giftClues:string;
  title:string; date:string; endDate:string; category:string; notes:string; visibility:string; annual:boolean;
  counter:string; milestones:boolean; lunar:boolean; month:number; day:number; leapMonth:boolean; leapPolicy:string;
  shortPolicy:string; flow:string; pain:number; mood:string; link:string; priority:number; status:string;
  reminder:boolean; aheadDays:number[]; reminderTime:string; timeZone:string; remindBoth:boolean;
  source:string; clientRequestId:string; revision:number;
}
export interface CoupleRecord {
  id:string; kind:string; visibility:string; revision:number; mine:boolean; content:CoupleContent; lifecycle:string;bodyAvailable:boolean;revealed:boolean;memoryDate?:string;
  nextDate:string; remainingDays:number|null; elapsedDays:number|null;
  createdAt?:string|null;updatedAt?:string|null;
  files:{id:string; name:string; length:string}[];
}
export interface Pair { id:string; firstUserId:string; secondUserId:string; firstName:string;secondName:string;firstAvatar:string;secondAvatar:string;status:string; togetherDate:string; expiresAt:string;timeZone:string;organizationId:string }
export interface CoupleHome { userId:string; selfName:string;selfAvatar:string; pair:Pair|null; invites:Pair[]; schedulerEnabled:boolean }
export interface CouplePage { items:CoupleRecord[]; total:number; page:number; pageSize:number }
export interface CoupleNotice {id:string; title:string; content:string; readAt:string|null; createdAt:string}
export interface InteractionContent {text:string;notes:string;assigneeId:string|null;dueDate:string;done:boolean;sort:number;revision:number;parentRevision:number;source:string;clientRequestId:string}
export interface CoupleInteraction {id:string;kind:string;revision:number;mine:boolean;authorId:string;content:InteractionContent}
export interface CalendarEvent {date:string;endDate:string;record:CoupleRecord}
// 情侣请求固定当前单组织 不使用个人空间代查请求头
function headers() {
  if(selectedOrganizationIds.value.length!==1)throw new ApiError(t('请先选择一个组织再执行此操作'),400)
  return {'X-Organization-Id':selectedOrganizationIds.value[0]!}
}
export const coupleApi={
  calendar:(from:string,until:string)=>request<CalendarEvent[]>('/personal/couple/calendar?'+new URLSearchParams({from,until}),{headers:headers()}),
  interactions:(id:string)=>request<{items:CoupleInteraction[];answersRevealed:boolean}>('/personal/couple/records/'+id+'/interactions',{headers:headers()}),
  interact:(parent:string,kind:string,body:InteractionContent,id?:string)=>request('/personal/couple/records/'+parent+'/interactions/'+kind+(id?'/'+id:''),{method:id?'PUT':'POST',body,headers:headers()}),
  removeInteraction:(parent:string,row:CoupleInteraction)=>request('/personal/couple/records/'+parent+'/interactions/'+row.id+'?revision='+row.revision,{method:'DELETE',headers:headers()}),
  lifecycle:(row:CoupleRecord,action:string)=>request<CoupleRecord>('/personal/couple/records/'+row.id+'/lifecycle/'+action+'?revision='+row.revision,{method:'POST',headers:headers()}),
  memories:(from:string,until:string,albumId?:string,printing=false)=>request<CoupleRecord[]>('/personal/couple/memories'+(printing?'/print':'')+'?'+new URLSearchParams({from,until,...(albumId?{albumId}:{})}),{headers:headers()}),
  home:()=>request<CoupleHome>('/personal/couple',{headers:headers()}),
  users:(keyword:string)=>request<{id:string;name:string;userName:string}[]>('/personal/couple/users?keyword='+encodeURIComponent(keyword),{headers:headers()}),
  invite:(body:unknown)=>request('/personal/couple/invitations',{method:'POST',body,headers:headers()}),
  together:(id:string,date:string)=>request('/personal/couple/relationships/'+id+'/date',{method:'PUT',body:{togetherDate:date,clientRequestId:crypto.randomUUID(),source:'web'},headers:headers()}),
  relation:(id:string,action:string)=>request('/personal/couple/'+(action==='unbind'?'relationships/':'invitations/')+id+'/'+action,{method:'POST',body:action==='accept'?{source:'web',clientRequestId:crypto.randomUUID()}:undefined,headers:headers()}),
  list:(kind:string,page=1,pageSize=20,keyword='',signal?:AbortSignal,filters:FieldFilter[]=[])=>request<CouplePage>('/personal/couple/records?'+new URLSearchParams({kind,page:String(page),pageSize:String(pageSize),keyword,filters:JSON.stringify(filters)}),{headers:headers(),signal}),
  detail:(id:string)=>request<CoupleRecord>('/personal/couple/records/'+id,{headers:headers()}),
  save:(kind:string,body:CoupleContent,id?:string)=>request<CoupleRecord>('/personal/couple/records/'+kind+(id?'/'+id:''),{method:id?'PUT':'POST',body,headers:headers()}),
  remove:(row:CoupleRecord)=>request('/personal/couple/records/'+row.id+'?revision='+row.revision,{method:'DELETE',headers:headers()}),
  statistics:()=>request<{count:number;intervals:number[];average:number|null;estimatedDate:string}>('/personal/couple/period-statistics',{headers:headers()}),
  notices:()=>request<CoupleNotice[]>('/personal/couple/reminders',{headers:headers()}),
  read:(id:string)=>request('/personal/couple/reminders/'+id+'/read',{method:'POST',headers:headers()}),
  upload:(id:string,file:File,key:string)=>{const body=new FormData();body.set('file',file);body.set('clientRequestId',key);return request('/personal/couple/records/'+id+'/files',{method:'POST',body,headers:headers()})},
  file:(id:string)=>authenticatedBlob('/personal/couple/files/'+id,{headers:headers()}),
  removeFile:(id:string)=>request('/personal/couple/files/'+id,{method:'DELETE',headers:headers()}),
}
// 首页和历史日历逐页读取 避免仅使用第一页造成遗漏
export async function allCoupleRecords(kind:string,pageSize=20){const items:CoupleRecord[]=[];let page=1,total=0;do{const result=await coupleApi.list(kind,page++,pageSize);items.push(...result.items);total=result.total}while(items.length<total);return items}
// 一次表单生命周期复用请求键 网络失败重试不会创建重复记录
export function newCoupleContent(kind:string):CoupleContent{return{
  location:'',allDay:true,startsAtUtc:null,endsAtUtc:null,requireConfirmation:false,minimumBudget:0,maximumBudget:0,revealAtUtc:null,unlockAtUtc:null,selectedIds:[],
  taste:'',avoid:'',allergies:'',clothing:'',shoe:'',preferences:'',giftClues:'',
  title:'',date:'',endDate:'',category:'custom',notes:'',visibility:kind==='period'?'none':['gift','capsule','question'].includes(kind)?'shared':'private',annual:kind==='birthday',
  counter:'countdown',milestones:false,lunar:false,month:1,day:1,leapMonth:false,leapPolicy:'normal',shortPolicy:'last',
  flow:'medium',pain:0,mood:'',link:'',priority:2,status:'todo',reminder:false,aheadDays:[0],reminderTime:'09:00',
  timeZone:Intl.DateTimeFormat().resolvedOptions().timeZone||'+8',remindBoth:false,source:'web',clientRequestId:crypto.randomUUID(),revision:0,
}}
