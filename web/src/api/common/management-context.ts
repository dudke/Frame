// 目标组织请求上下文和权限判断 不修改登录会话
import { ref } from 'vue'

// 仅用于管理请求 不更改登录组织或令牌
export const managementContext = ref<{
  resource: string
  organizationId: string
  permissions: string[]
} | null>(null)

// 判断指定组织中的业务操作权限
export function managementPermission(
  permission: string,
  fallback: (value: string) => boolean,
  administrator: boolean,
) {
  if (administrator) return true
  return managementContext.value
    ? managementContext.value.permissions.includes(permission)
    : fallback(permission)
}

export interface OrganizationOption { id: string; name: string; permissions: string[] }
export const organizationOptions = ref<OrganizationOption[]>([])
export const selectedOrganizationIds = ref<string[]>([])
export const rowOrganizations = new Map<string,string>()
// 建立当前功能允许使用的组织范围
export function establishGlobalScope(resource: string) {
  const selected = organizationOptions.value.filter(item=>selectedOrganizationIds.value.includes(item.id))
  const permissions = selected.length ? selected[0]!.permissions.filter(code=>selected.every(item=>item.permissions.includes(code))) : []
  managementContext.value = {resource,organizationId:selectedOrganizationIds.value[0] || '',permissions}
}