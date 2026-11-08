import { menuVisitsApi } from '@/api/System/Menus/menu-visits'
import { selectedOrganizationIds, organizationOptions } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { canOpen, moduleByResource } from '@/modules/navigation'
const pending = new Set<Promise<void>>()
// 只记录成功进入的业务菜单 查询条件改变不重复计数
export function recordMenuVisit(code:string){
  const auth=useAuthStore(),module=moduleByResource(code)
  if(!module || !auth.profile || !canOpen(module,auth.profile))return
  if(module.group==='小游戏')return
  for(const id of [...selectedOrganizationIds.value]){
    const organization=organizationOptions.value.find(item=>item.id===id)
    if(module.group!=='个人空间' && module.group!=='小游戏' && !auth.profile.isAdministrator && !organization?.permissions.includes(code+':read'))continue
    const operation:Promise<void>=menuVisitsApi.record(code,id).then(()=>undefined)
      .catch(cause=>{console.warn('菜单访问记录失败',cause)})
      .finally(()=>pending.delete(operation))
    pending.add(operation)
  }
}
// 工作台读取前等待本次页面导航发出的记录完成
export async function flushMenuVisits(){await Promise.all([...pending])}
