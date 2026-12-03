import { accountFeatures } from './account-features'
import { coupleSections, coupleGroups, coupleGroup, couplePath } from '@/views/Personal/Couple/Shared/sections'
// 页面导航目录 模块发现 菜单分组及访问权限 不包含业务字段配置
// 导航元数据与业务字段配置分离 业务配置由各页面维护
import type { Module } from '@/components/Common/Resource/resource'
export type NavigationModule = Pick<
  Module,
  'resource' | 'title' | 'group' | 'readonly' | 'generated' | 'adminOnly'
> & { parent?: string }
const builtin: NavigationModule[] = [
  ...accountFeatures,
  { resource: 'news-github', title: 'GitHub', group: '个人空间', parent: '热点咨询' },
  { resource: 'news-chatgpt', title: 'ChatGPT', group: '个人空间', parent: '热点咨询' },
  ...coupleSections.map(item=>({resource:item.resource,title:item.title,group:'个人空间',parent:'共享空间'})),
  { resource: 'accounting-overview', title: '收支概览', group: '个人空间', parent: '个人记账' },
  { resource: 'accounting', title: '记账流水', group: '个人空间', parent: '个人记账' },
  { resource: 'accounting-accounts', title: '我的账户', group: '个人空间', parent: '个人记账' },
  { resource: 'accounting-categories', title: '分类与预算', group: '个人空间', parent: '个人记账' },
  { resource: 'accounting-currencies', title: '汇率维护', group: '个人空间', parent: '个人记账' },
  { resource: 'accounting-templates', title: '快捷模板', group: '个人空间', parent: '个人记账' },
  { resource: 'notebooks', title: '我的便签本', group: '个人空间', parent: '个人便签' },
  { resource: 'notes', title: '全部便签', group: '个人空间', parent: '个人便签' },
  { resource: 'note-history', title: '历史记录', group: '个人空间', parent: '个人便签' },
  { resource: 'system-config', title: '系统配置', group: '配置与功能' },
  { resource: 'language-resources', title: '语言资源维护', group: '配置与功能' },
  { resource: 'organization-applications', title: '组织申请记录', group: '平台管理', readonly: true, adminOnly: true },
  { resource: 'service-files', title: '服务文件维护', group: '配置与功能' },
  { resource: 'dictionary', title: '业务字典', group: '配置与功能' },
  { resource: 'audit-logs', title: '审计日志', group: '日志审计', readonly: true },
  { resource: 'exception-logs', title: '异常日志', group: '日志审计', readonly: true },
  { resource: 'mail', title: '邮件维护', group: '配置与功能' },
  { resource: 'rabbitmq', title: 'RabbitMQ维护', group: '配置与功能' },
  { resource: 'redis', title: 'Redis维护', group: '配置与功能' },
  { resource: 'scheduled-jobs', title: '定时任务维护', group: '配置与功能' },
  { resource: 'job-logs', title: '任务运行日志', group: '日志审计', readonly: true },
  {
    resource: 'users',
    title: '用户维护',
    group: '系统管理',
  },
  {
    resource: 'roles',
    title: '角色维护',
    group: '系统管理',
  },
  {
    resource: 'menus',
    title: '菜单维护',
    group: '系统管理',
  },
  {
    resource: 'organizations',
    title: '组织维护',
    group: '平台管理',
    adminOnly: true,
  },
  {
    resource: 'positions',
    title: '岗位维护',
    group: '组织管理',
  },
  { resource: 'departments', title: '部门维护', group: '组织管理' },
  { resource: 'sessions', title: '登录会话管理', group: '系统管理', readonly: true },
  {
    resource: 'login-logs',
    title: '上线记录',
    group: '日志审计',
    readonly: true,
  },
  {
    resource: 'operation-logs',
    title: '操作审计',
    group: '日志审计',
    readonly: true,
  },
  {
    resource: 'code-generator',
    title: '代码生成器',
    group: '平台管理',
    adminOnly: true,
  },
]
export const generatedRoutes = Object.values(
  import.meta.glob<{ default: { resource: string; title: string; group: string; page: string; path: string } }>(
    '../views/**/*.route.json',
    { eager: true },
  ),
).map((item) => item.default)
export const modules: NavigationModule[] = [
  ...builtin,
  ...generatedRoutes.map((item) => ({ ...item, generated: true })),
]
const modulesByResource = new Map(modules.map(module => [module.resource, module]))
const featuresByResource = new Map(accountFeatures.map(feature => [feature.resource, feature]))
const sectionsByResource = new Map<string, typeof coupleSections[number]>(coupleSections.map(section => [section.resource, section]))
const generatedByResource = new Map(generatedRoutes.map(route => [route.resource, route]))
// 内置和生成页面按所属功能模块组织路径
const groupPaths: Record<string,string> = {
  '个人空间':'personal', '平台管理':'platform', '组织管理':'organization',
  '日志审计':'logs', '配置与功能':'configuration', '系统管理':'system',
}
// 按菜单所属模块取得页面路径
export function modulePath(resource: string) {
  if (resource === 'news-github') return '/personal/news/github'
  if (resource === 'news-chatgpt') return '/personal/news/chatgpt'
  const feature=featuresByResource.get(resource);if(feature)return feature.path
  const shared=sectionsByResource.get(resource)
  if(shared)return couplePath(shared.section)
  const notePaths: Record<string,string> = {notes:'entries',notebooks:'notebooks','note-history':'history'}
  if(notePaths[resource])return '/personal/notes/'+notePaths[resource]
  const accountingPaths: Record<string,string> = {accounting:'entries','accounting-overview':'overview','accounting-accounts':'accounts','accounting-categories':'categories','accounting-templates':'templates','accounting-currencies':'currencies'}
  if(accountingPaths[resource])return '/personal/accounting/'+accountingPaths[resource]
  const generated = generatedByResource.get(resource)
  if (generated) return generated.path
  const module = modulesByResource.get(resource)
  return '/' + (groupPaths[module?.group || ''] || 'system') + '/' + resource
}
export const moduleByResource = (resource: string) =>
  modulesByResource.get(resource)

// 路由与菜单共用入口；合并页面只注册一次，子功能继续独立校验权限。
export const moduleRoutes = [...new Map(modules.map(module => {
  const path = modulePath(module.resource).split('?')[0]!
  const group = coupleGroups.find(group => path === '/personal/couple/' + group.section)
  return [path, {
    path,
    resource: group ? coupleSections.find(section => section.section === group.sections[0])!.resource : module.resource,
    name: group ? 'couple-' + group.section : module.resource,
    page: generatedByResource.get(module.resource)?.page ||
      (module.resource.startsWith('news-') ? 'Personal/News/index.vue' : path.slice(1) + '/index.vue'),
  }] as const
})).values()]

import type { Profile } from '@/api/Common/admin'

// 业务页必须同时具备接口查询权限和菜单授权 日志使用独立查询权限
export function canOpen(module: NavigationModule, profile: Profile | null) {
  if (module.adminOnly || module.resource === 'code-generator') return !!profile?.isAdministrator
  if (profile?.isAdministrator) return true
  if (profile?.managementResources?.includes(module.resource)) return true
  if (module.resource === 'redis' && profile?.permissions.includes('redis:test')) return true
  if (module.resource === 'scheduled-jobs' && (profile?.permissions.includes('job-logs:read') || profile?.managementResources?.includes('job-logs'))) return true
  const permission=sectionsByResource.has(module.resource)?'couple:read':`${module.resource}:read`
  if (!profile?.permissions.includes(permission)) return false
  return (
    module.readonly ||
    profile.menus.some(
      (menu) =>
        (menu.code === module.resource || menu.path === modulePath(module.resource)),
    )
  )
}

// 按已授权菜单构造导航层级
export function accountHome(profile: Profile | null) {
  const menu = profile?.menus.find(menu => {
    const module = moduleByResource(menu.code)
    return !!module && ['个人空间', '小游戏'].includes(module.group) && canOpen(module, profile)
  })
  return menu ? modulePath(menu.code) : '/403'
}

export function navigation(profile: Profile | null) {
  const menusById = new Map(profile?.menus.map(menu => [menu.id, menu]))
  const menusByCode = new Map(profile?.menus.map(menu => [menu.code, menu]))
  const menusByPath = new Map(profile?.menus.map(menu => [menu.path, menu]))
  const visible = modules
      .filter((module) => !['job-logs','couple-checklist','couple-reminders'].includes(module.resource) && canOpen(module, profile))
      // 生成模块的入口取决于当前组织菜单 关闭生成菜单时不自动添加侧栏入口
      .filter(
        (module) =>
          !module.generated ||
          profile?.menus.some(
            (menu) =>
              (menu.code === module.resource || menu.path === modulePath(module.resource)),
          ),
      )
      .map((module) => {
        const menu = menusByCode.get(module.resource) || menusByPath.get(modulePath(module.resource))
        const label = menu?.name || module.title
        let parent = menu
        const trail = menu ? [{ id: menu.id, label }] : []
        const visited = new Set<string>()
        while (parent?.parentId && !visited.has(parent.id)) {
          visited.add(parent.id)
          const ancestor = menusById.get(parent.parentId)
          if (!ancestor) break
          if (visited.has(ancestor.id)) break
          trail.unshift({ id: ancestor.id, label: ancestor.name })
          parent = ancestor
        }
        const group = module.group
        if (trail.length) trail[trail.length - 1]!.label = label
        if (!module.generated) {
          if (trail.length > 1) trail[0] = { id: 'group:' + group, label: group }
          else if (trail.length) trail.unshift({ id: 'group:' + group, label: group })
        }
        return {
          ...module,
          trail: trail.length
            ? trail
            : [
                { id: 'group:' + group, label: group },
                ...(module.parent ? [{id:'parent:'+module.parent,label:module.parent}] : []),
                { id: 'page:' + module.resource, label: module.title },
              ],
          group,
          label,
          order: menu?.sort || 0,
          path: modulePath(module.resource),
        }
      })
      .sort((a, b) => (a.resource === 'positions' ? Number.MAX_SAFE_INTEGER : a.order)
        - (b.resource === 'positions' ? Number.MAX_SAFE_INTEGER : b.order))
  const todo = visible.find(item => item.resource === 'todos-tasks')
  const lists = visible.find(item => item.resource === 'todos-lists')
  const history = visible.find(item => item.resource === 'todos-history')
  const extraPage = (source: typeof visible[number], resource: string, label: string, path: string) => ({
    ...source, resource, title: label, label, path,
    trail: [...source.trail.slice(0, -1), { id: 'page:' + resource, label }],
  })
  if (lists) visible.splice(visible.indexOf(lists) + 1, 0, extraPage(lists, 'todos-sharing', '共同待办', '/personal/todos/sharing'))
  if (todo) visible.splice(visible.indexOf(history || todo) + 1, 0, extraPage(todo, 'todos-archive', '归档记录', '/personal/todos/archive'))
  const seen=new Set<string>()
  return visible.filter(item=>{
    const section=coupleSections.find(section=>section.resource===item.resource)
    const group=section&&coupleGroup(section.section)
    if(!group)return true
    if(seen.has(group.section))return false
    seen.add(group.section)
    item.path='/personal/couple/'+group.section
    item.label=group.title
    item.trail[item.trail.length-1]!.label=group.title
    return true
  })
}

// 未指定标签时只选择已授权功能 非法或未授权标签不回退到其他页面
export function coupleRouteResource(path:string, tab:unknown, profile:Profile|null) {
  const group=coupleGroupsForPath(path)
  if(!group)return undefined
  if(tab!==undefined){
    if(typeof tab!=='string'||!(group.sections as readonly string[]).includes(tab))return null
    return coupleSections.find(item=>item.section===tab)?.resource||null
  }
  return coupleSections.find(item=>(group.sections as readonly string[]).includes(item.section)&&canOpen(moduleByResource(item.resource)!,profile))?.resource||null
}
function coupleGroupsForPath(path:string) {
  return coupleGroups.find(group=>path==='/personal/couple/'+group.section)
}
