// 使用顶部统一组织筛选 保留业务页权限适配接口
import { computed, ref } from 'vue'
import { establishGlobalScope, managementPermission, organizationOptions, selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
// 建立当前模块的组织管理范围
export function useManagementScope(resource: string, _allowAll: boolean, changed: () => Promise<void>) {
  const auth=useAuthStore()
  const organizations=organizationOptions
  const organizationId=computed(()=>selectedOrganizationIds.value.length>1?'all':selectedOrganizationIds.value[0] || auth.profile?.organizationId || '')
  const allowsAll=ref(false)
  const canPermission=(permission:string)=>managementPermission(permission,auth.can,!!auth.profile?.isAdministrator)
  const can=(action:string)=> (action==='read' || selectedOrganizationIds.value.length<=1) && canPermission(`${resource}:${action}`)
  // 初始化当前页面的数据和权限范围
  async function initialize(){establishGlobalScope(resource)}
  // 切换管理范围后重新读取数据
  async function change(){establishGlobalScope(resource);await changed()}
  return {organizations,organizationId,allowsAll,canPermission,can,initialize,change}
}