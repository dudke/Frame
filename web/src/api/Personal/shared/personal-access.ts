import { ref, watch } from 'vue'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'

export type PersonalResource = 'notes' | 'accounting'
export const personalOwners = { notes: ref<string|null>(null), accounting: ref<string|null>(null) }
let viewerActor:string|undefined

// 登录账号变化时清空两个模块的查看对象
export function synchronizePersonalActor(id:string|undefined){
  if(viewerActor!==id){personalOwners.notes.value=null;personalOwners.accounting.value=null;viewerActor=id}
}

// 组织变化后回到本人视角 不将上一个组织的成员带入新组织
watch(()=>selectedOrganizationIds.value.join(','),()=>{personalOwners.notes.value=null;personalOwners.accounting.value=null})

// 每个请求携带当前读取对象 服务端仍逐次校验权限与组织成员关系
export function personalOwnerHeaders(resource:PersonalResource):Record<string,string>{
  const id=personalOwners[resource].value
  return id?{'X-Personal-User-Id':id}:{}
}

// 查看他人只读 即使同时拥有本人编辑权限也不展示写入操作
export function personalReadOnly(resource:PersonalResource){
  const id=personalOwners[resource].value
  return !!id&&id!==useAuthStore().profile?.user.id
}

// 保留原有页面及动作权限 查看他人不会额外取得导出或维护权限
export function canPersonal(resource:PersonalResource,permission:string){
  return useAuthStore().can(permission)&&(!personalReadOnly(resource)||permission.endsWith(':read')||permission.endsWith(':export')||permission.endsWith(':view-others'))
}
