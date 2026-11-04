import { ref } from 'vue'
import { useAuthStore } from '@/stores/auth'

export type PersonalResource = 'notes' | 'accounting' | 'games-records'
export const personalOwners = { notes: ref<string|null>(null), accounting: ref<string|null>(null), 'games-records':ref<string|null>(null) }
let viewerActor:string|undefined

// 登录账号变化时清空各模块的查看对象
export function synchronizePersonalActor(id:string|undefined){
  if(viewerActor!==id){personalOwners.notes.value=null;personalOwners.accounting.value=null;personalOwners['games-records'].value=null;viewerActor=id}
}

// 查看对象按登录账号维护，不随顶部组织筛选变化。

// 每个请求携带当前读取对象 服务端逐次校验对应的查看他人按钮权限
export function personalOwnerHeaders(resource:PersonalResource):Record<string,string>{
  const id=personalOwners[resource].value
  if(resource==='games-records' && !id && useAuthStore().can('games-records:view-others'))return {'X-Personal-User-Id':'all'}
  return id?{'X-Personal-User-Id':id}:{}
}

// 查看他人只读 即使同时拥有本人编辑权限也不展示写入操作
export function personalReadOnly(resource:PersonalResource){
  const id=personalOwners[resource].value
  return resource==='games-records'&&!id?useAuthStore().can('games-records:view-others'):!!id&&id!==useAuthStore().profile?.user.id
}

// 保留原有页面及动作权限 查看他人不会额外取得导出或维护权限
export function canPersonal(resource:PersonalResource,permission:string){
  const auth=useAuthStore()
  const allowed=resource==='accounting' ? !!auth.profile?.isAdministrator||!!auth.profile?.permissions.includes(permission) : auth.can(permission)
  return allowed&&(!personalReadOnly(resource)||permission.endsWith(':read')||permission.endsWith(':export')||permission.endsWith(':view-others'))
}
