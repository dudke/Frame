import {ElMessage} from 'element-plus'
import {canOpenWorkspaceTab,rememberWorkspaceTab,workspaceTabLimit,workspaceTabs} from '@/modules/workspace-tabs'
import { coupleSections, couplePath } from '@/views/Personal/Couple/Shared/sections'
import { accountFeatures } from '@/modules/account-features'
// 页面路由 登录状态与访问权限守卫
import { language, t } from '@/i18n'
import { appearance } from '@/stores/appearance'
import { watch, type Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource, moduleRoutes } from '@/modules/navigation'
import { recordMenuVisit } from '@/modules/menu-visits'
import { canOpen, coupleRouteResource, accountHome } from '@/modules/navigation'

// 仅发现页面入口，避免将所有弹窗、编辑器和业务子组件作为独立路由分块。
const pages = import.meta.glob<{ default: Component }>('../views/**/index.vue')
const pageIndex = new Map<string, (typeof pages)[string]>()
for (const [path, loader] of Object.entries(pages)) {
  const key = path.toLowerCase()
  if (pageIndex.has(key)) throw new Error('Duplicate page path: ' + path)
  pageIndex.set(key, loader)
}
function resolvePage(page: string) {
  const loader = pageIndex.get(('../views/' + page).toLowerCase())
  if (!loader) throw new Error('Missing route page: ' + page)
  return loader
}
const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/Login/index.vue'),
      meta: { public: true, title: '登录' },
    },
    {
      path: '/',
      component: () => import('@/layouts/AdminLayout.vue'),
      children: [
        { path: '', redirect: '/dashboard' },
        { path: 'dashboard', name: 'overview', component: () => import('@/views/Dashboard/index.vue'), meta: { title: '工作台' } },
        ...moduleRoutes.map(item => ({
          path: item.path.slice(1), name: item.name, component: resolvePage(item.page),
          meta: { resource: item.resource },
        })),
        // 兼容旧版菜单同步误写的地址，收藏和已打开页签仍可回到正确入口。
        ...accountFeatures.map(feature => ({
          path: 'system/' + feature.resource,
          redirect: (to: import('vue-router').RouteLocation) => ({ path: feature.path, query: to.query, hash: to.hash }),
        })),
        // 已合并的旧菜单和收藏地址保留跳转，查询条件与锚点一并传递。
        ...coupleSections.filter(section => couplePath(section.section).split('?')[0] !== '/personal/couple/' + section.section).map(section => ({
          path: 'personal/couple/' + section.section,
          redirect: (to: import('vue-router').RouteLocation) => ({
            path: couplePath(section.section).split('?')[0]!,
            query: { ...to.query, tab: section.section }, hash: to.hash,
          }),
        })),
        { path: 'personal/todos/archive', name: 'todos-archive', component: () => import('@/views/Personal/Todos/Archive/index.vue'), meta: { resource: 'todos-tasks', title: '归档记录' } },
        { path: 'personal/todos/capture', name: 'todos-capture', component: () => import('@/views/Personal/Todos/Capture/index.vue'), meta: { resource: 'todos-tasks', title: '新增待办' } },
        { path: 'personal/todos/detail/:id', name: 'todos-detail', component: () => import('@/views/Personal/Todos/Detail/index.vue'), meta: { resource: 'todos-tasks', title: '待办详情' } },
        { path: 'personal/todos/capture/:id', redirect: to => ({ name: 'todos-detail', params: { id: to.params.id }, query: to.query, hash: to.hash }) },
        { path: 'personal/todos/sharing', name: 'todos-sharing', component: () => import('@/views/Personal/Todos/Sharing/index.vue'), meta: { resource: 'todos-lists', title: '共同待办' } },
        { path: 'personal/notes/capture', name: 'notes-capture', component: () => import('@/views/Personal/Notes/Capture/index.vue'), meta: { resource: 'notes' } },
        {
          path: '403',
          component: () => import('@/views/Common/StateView.vue'),
          meta: { title: '访问受限' },
        },
        {
          path: '404',
          component: () => import('@/views/Common/StateView.vue'),
          meta: { title: '页面不存在' },
        },
      ],
    },
    {
      path: '/unavailable',
      component: () => import('@/views/Common/StateView.vue'),
      meta: { public: true, title: '连接中断' },
    },
    { path: '/:pathMatch(.*)*', redirect: '/404' },
  ],
})

router.beforeEach(async (to,from) => {
  const auth = useAuthStore()
  if (!to.meta.public && !hasSession()) return { path: '/login', query: { redirect: to.fullPath } }
  if (hasSession()) {
    try {
      await auth.initialize()
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        auth.clear()
        return { path: '/login', query: { redirect: to.fullPath } }
      }
      if (to.path !== '/unavailable' && to.path !== '/login')
        return { path: '/unavailable', query: { redirect: to.fullPath } }
    }
  }
  if (auth.profile && !auth.profile.organizationId && (to.path === '/dashboard' || to.path === '/' || to.path === '/login')) return accountHome(auth.profile)
  if (to.path === '/login' && auth.profile) return '/dashboard'
  if (to.name === 'code-generator' && !auth.profile?.isAdministrator) return '/403'
  if (to.meta.resource) {
    const resource = coupleRouteResource(to.path,to.query.tab,auth.profile)
    if(resource===null)return '/403'
    const module = moduleByResource(resource||String(to.meta.resource))
    if (!module) return '/404'
    if (!canOpen(module, auth.profile)) return '/403'
  }
  if(!canOpenWorkspaceTab(to,auth.profile)){if(from.meta.public||!from.name)return workspaceTabs.value[workspaceTabs.value.length-1]!.fullPath;ElMessage.warning(t('最多打开 {0} 个菜单，请先关闭已有页签',[workspaceTabLimit]));return false}
})
router.afterEach((to,from,failure) => {
  if(!failure)rememberWorkspaceTab(to,useAuthStore().profile)
  const resource=coupleRouteResource(to.path,to.query.tab,useAuthStore().profile)||String(to.meta.resource)
  const previous=coupleRouteResource(from.path,from.query.tab,useAuthStore().profile)||String(from.meta.resource)
  if(!failure && (to.path!==from.path||resource!==previous) && to.meta.resource)recordMenuVisit(resource)
  const title = to.meta.title || moduleByResource(coupleRouteResource(to.path,to.query.tab,useAuthStore().profile)||String(to.meta.resource))?.title || 'Frame'
  document.title = `${t(title)} · ${appearance.systemName}`
})
watch([language, () => appearance.systemName], () => {
  const route = router.currentRoute.value
  document.title = `${t(route.meta.title || moduleByResource(coupleRouteResource(route.path,route.query.tab,useAuthStore().profile)||String(route.meta.resource))?.title || 'Frame')} · ${appearance.systemName}`
})
export default router
