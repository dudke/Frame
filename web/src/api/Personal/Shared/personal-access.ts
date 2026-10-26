import { ref } from 'vue'
import { useAuthStore } from '@/stores/auth'

export type PersonalResource = 'notes' | 'accounting'
export const personalOwners = { notes: ref<string|null>(null), accounting: ref<string|null>(null) }
let viewerActor:string|undefined

// 登录账号变化时清空两个模块的查看对象
export function synchronizePersonalActor(id:string|undefined){
  if(viewerActor!==id){personalOwners.notes.value=null;personalOwners.accounting.value=null;viewerActor=id}
}

// 查看对象按登录账号维护，不随顶部组织筛选变化。

// 每个请求携带当前读取对象 服务端逐次校验平台按钮权限与明确的账号读取授权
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
  const auth=useAuthStore()
  const allowed=resource==='accounting' ? !!auth.profile?.isAdministrator||!!auth.profile?.permissions.includes(permission) : auth.can(permission)
  return allowed&&(!personalReadOnly(resource)||permission.endsWith(':read')||permission.endsWith(':export')||permission.endsWith(':view-others'))
}
