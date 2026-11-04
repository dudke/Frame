import { createUuid } from '@/api/Common/uuid'
import { request } from '@/api/Common/client'

export interface MenuVisit { code:string; name:string; path:string; visitCount:number|string; lastVisitedAt:string }
export const menuVisitsApi = {
  record:(menuCode:string,organizationId:string)=>request('/menu-visits',{method:'POST',body:{menuCode,visitId:createUuid()},headers:{'X-Organization-Id':organizationId},timeout:5000}),
  recent:(organizationId:string,signal?:AbortSignal)=>request<MenuVisit[]>('/menu-visits',{headers:{'X-Organization-Id':organizationId},signal}),
}
