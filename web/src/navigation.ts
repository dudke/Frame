import { modules, type Module } from '@/modules'
import type { Profile } from '@/api/admin'

/** 业务页必须同时具备接口查询权限和菜单授权；日志使用独立查询权限。 */
export function canOpen(module: Module, profile: Profile | null) {
  if (module.resource === 'code-generator') return !!profile?.isAdministrator
  if (profile?.isAdministrator) return true
  if (!profile?.permissions.includes(`${module.resource}:read`)) return false
  return (
    module.readonly ||
    profile.menus.some(
      (menu) =>
        menu.kind !== 'button' &&
        (menu.code === module.resource || menu.path === `/system/${module.resource}`),
    )
  )
}

export function navigation(profile: Profile | null) {
  return (
    modules
      .filter((module) => canOpen(module, profile))
      // 生成模块的入口取决于当前组织菜单 关闭生成菜单时不自动添加侧栏入口
      .filter(
        (module) =>
          !module.generated ||
          profile?.menus.some(
            (menu) =>
              menu.kind !== 'button' &&
              (menu.code === module.resource || menu.path === `/system/${module.resource}`),
          ),
      )
      .map((module) => {
        const menu = profile?.menus.find(
          (item) => item.code === module.resource || item.path === `/system/${module.resource}`,
        )
        let parent = menu
        const trail = menu ? [{ id: menu.id, label: menu.name }] : []
        const visited = new Set<string>()
        while (parent?.parentId && !visited.has(parent.id)) {
          visited.add(parent.id)
          const ancestor = profile?.menus.find((item) => item.id === parent!.parentId)
          if (!ancestor) break
          if (visited.has(ancestor.id)) break
          trail.unshift({ id: ancestor.id, label: ancestor.name })
          parent = ancestor
        }
        const group =
          parent?.code === 'organization'
            ? '组织管理'
            : parent?.code === 'logs'
              ? '日志审计'
              : parent?.code === 'system'
                ? '系统管理'
                : module.group
        return {
          ...module,
          trail: trail.length
            ? trail
            : [
                { id: 'group:' + group, label: group },
                { id: 'page:' + module.resource, label: module.title },
              ],
          group,
          label: menu?.name || module.title,
          order: menu?.sort || 0,
          path: `/system/${module.resource}`,
        }
      })
      .sort((a, b) => a.order - b.order)
  )
}
