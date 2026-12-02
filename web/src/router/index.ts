import {ElMessage} from 'element-plus'
import {canOpenWorkspaceTab,rememberWorkspaceTab,workspaceTabLimit,workspaceTabs} from '@/modules/workspace-tabs'
import { accountFeatures } from '@/modules/account-features'
// 页面路由 登录状态与访问权限守卫
import { language, t } from '@/i18n'
import { appearance } from '@/stores/appearance'
import { watch, type Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource, generatedRoutes } from '@/modules/navigation'
import { recordMenuVisit } from '@/modules/menu-visits'
import { canOpen, coupleRouteResource, accountHome } from '@/modules/navigation'

const generatedPages = import.meta.glob<{ default: Component }>('../views/**/*.vue')
const accountFeaturePages = Object.fromEntries(Object.entries(generatedPages).map(([path,page])=>[path.toLowerCase(),page]))
function accountFeaturePage(path: string) {
  const page = accountFeaturePages['../views' + path + '/index.vue']
  if (!page) throw new Error('Missing account page: ' + path)
  return page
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
        ...accountFeatures.map(feature=>({path:feature.path.slice(1),name:feature.resource,component:accountFeaturePage(feature.path),meta:{resource:feature.resource}})),
        { path: 'personal/todos/archive', name: 'todos-archive', component: () => import('@/views/Personal/Todos/Archive/index.vue'), meta: { resource: 'todos-tasks', title: '归档记录' } },
        { path: 'personal/todos/capture', name: 'todos-capture', component: () => import('@/views/Personal/Todos/Capture/index.vue'), meta: { resource: 'todos-tasks', title: '新增待办' } },
        { path: 'personal/todos/detail/:id', name: 'todos-detail', component: () => import('@/views/Personal/Todos/Detail/index.vue'), meta: { resource: 'todos-tasks', title: '待办详情' } },
        { path: 'personal/todos/capture/:id', redirect: to => ({ name: 'todos-detail', params: { id: to.params.id }, query: to.query }) },
        { path: 'personal/todos/sharing', name: 'todos-sharing', component: () => import('@/views/Personal/Todos/Sharing/index.vue'), meta: { resource: 'todos-lists', title: '共同待办' } },
        { path: '', redirect: '/dashboard' },
        {path:'personal/news/github',name:'news-github',component:()=>import('@/views/Personal/News/index.vue'),meta:{resource:'news-github'}},
        {path:'personal/news/chatgpt',name:'news-chatgpt',component:()=>import('@/views/Personal/News/index.vue'),meta:{resource:'news-chatgpt'}},
        {path:'personal/couple/home',name:'couple',component:()=>import('@/views/Personal/Couple/Home/index.vue'),meta:{resource:'couple'}},
        {path:'personal/couple/calendar',name:'couple-calendar',component:()=>import('@/views/Personal/Couple/Calendar/index.vue'),meta:{resource:'couple-calendar'}},
        {path:'personal/couple/period',name:'couple-period',component:()=>import('@/views/Personal/Couple/Period/index.vue'),meta:{resource:'couple-period'}},
        {path:'personal/couple/plans',name:'couple-plans',component:()=>import('@/views/Personal/Couple/Plans/index.vue'),meta:{resource:'couple-plans'}},
        {path:'personal/couple/capsule',name:'couple-capsule',component:()=>import('@/views/Personal/Couple/Capsule/index.vue'),meta:{resource:'couple-capsule'}},
        {path:'personal/couple/question',name:'couple-question',component:()=>import('@/views/Personal/Couple/Question/index.vue'),meta:{resource:'couple-question'}},
        {path:'personal/couple/album',name:'couple-album',component:()=>import('@/views/Personal/Couple/Album/index.vue'),meta:{resource:'couple-album'}},
        {path:'personal/couple/profile',name:'couple-profile',component:()=>import('@/views/Personal/Couple/Profile/index.vue'),meta:{resource:'couple-profile'}},
        {path:'personal/couple/reminders',name:'couple-reminders',component:()=>import('@/views/Personal/Couple/Reminders/index.vue'),meta:{resource:'couple-reminders'}},
        {path:'personal/accounting/entries',name:'accounting',component:()=>import('@/views/Personal/Accounting/Entries/index.vue'),meta:{resource:'accounting'}},
        {path:'personal/accounting/overview',name:'accounting-overview',component:()=>import('@/views/Personal/Accounting/Overview/index.vue'),meta:{resource:'accounting-overview'}},
        {path:'personal/accounting/accounts',name:'accounting-accounts',component:()=>import('@/views/Personal/Accounting/Accounts/index.vue'),meta:{resource:'accounting-accounts'}},
        {path:'personal/accounting/categories',name:'accounting-categories',component:()=>import('@/views/Personal/Accounting/Categories/index.vue'),meta:{resource:'accounting-categories'}},
        {path:'personal/accounting/templates',name:'accounting-templates',component:()=>import('@/views/Personal/Accounting/Templates/index.vue'),meta:{resource:'accounting-templates'}},
        {path:'personal/accounting/currencies',name:'accounting-currencies',component:()=>import('@/views/Personal/Accounting/Currencies/index.vue'),meta:{resource:'accounting-currencies'}},
        {path:'personal/notes/entries',name:'notes',component:()=>import('@/views/Personal/Notes/Entries/index.vue'),meta:{resource:'notes'}},
        {path:'personal/notes/capture',name:'notes-capture',component:()=>import('@/views/Personal/Notes/Capture/index.vue'),meta:{resource:'notes'}},
        {path:'personal/notes/notebooks',name:'notebooks',component:()=>import('@/views/Personal/Notes/Notebooks/index.vue'),meta:{resource:'notebooks'}},
        { path: 'personal/notes/history', name: 'note-history', component: () => import('@/views/Personal/Notes/History/index.vue'), meta: { resource: 'note-history' } },
        { path: 'configuration/system-config', name: 'system-config', component: () => import('@/views/Configuration/System-config/index.vue'), meta: { resource: 'system-config' } },
        { path: 'configuration/language-resources', name: 'language-resources', component: () => import('@/views/Configuration/Language-resources/index.vue'), meta: { resource: 'language-resources' } },
        { path: 'platform/organization-applications', name: 'organization-applications', component: () => import('@/views/Platform/Organization-applications/index.vue'), meta: { resource: 'organization-applications' } },
        { path: 'configuration/service-files', name: 'service-files', component: () => import('@/views/Configuration/Service-files/index.vue'), meta: { resource: 'service-files' } },
        { path: 'configuration/dictionary', name: 'dictionary', component: () => import('@/views/Configuration/Dictionary/index.vue'), meta: { resource: 'dictionary' } },
        { path: 'logs/audit-logs', name: 'audit-logs', component: () => import('@/views/Logs/Audit-logs/index.vue'), meta: { resource: 'audit-logs' } },
        { path: 'logs/exception-logs', name: 'exception-logs', component: () => import('@/views/Logs/Exception-logs/index.vue'), meta: { resource: 'exception-logs' } },
        { path: 'configuration/mail', name: 'mail', component: () => import('@/views/Configuration/Mail/index.vue'), meta: { resource: 'mail' } },
        { path: 'configuration/rabbitmq', name: 'rabbitmq', component: () => import('@/views/Configuration/Rabbitmq/index.vue'), meta: { resource: 'rabbitmq' } },
        { path: 'configuration/redis', name: 'redis', component: () => import('@/views/Configuration/Redis/index.vue'), meta: { resource: 'redis' } },
        { path: 'configuration/scheduled-jobs', name: 'scheduled-jobs', component: () => import('@/views/Configuration/Scheduled-jobs/index.vue'), meta: { resource: 'scheduled-jobs' } },
        { path: 'logs/job-logs', name: 'job-logs', component: () => import('@/views/Logs/Job-logs/index.vue'), meta: { resource: 'job-logs' } },
        {
          path: 'dashboard',
          name: 'overview',
          component: () => import('@/views/Dashboard/index.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'system/users',
          name: 'users',
          component: () => import('@/views/System/Users/index.vue'),
          meta: { resource: 'users' },
        },
        {
          path: 'system/roles',
          name: 'roles',
          component: () => import('@/views/System/Roles/index.vue'),
          meta: { resource: 'roles' },
        },
        {
          path: 'system/menus',
          name: 'menus',
          component: () => import('@/views/System/Menus/index.vue'),
          meta: { resource: 'menus' },
        },
        {
          path: 'platform/organizations',
          name: 'organizations',
          component: () => import('@/views/Platform/Organizations/index.vue'),
          meta: { resource: 'organizations' },
        },
        {
          path: 'organization/positions',
          name: 'positions',
          component: () => import('@/views/Organization/Positions/index.vue'),
          meta: { resource: 'positions' },
        },
        {
          path: 'logs/login-logs',
          name: 'login-logs',
          component: () => import('@/views/Logs/Login-logs/index.vue'),
          meta: { resource: 'login-logs' },
        },
        {
          path: 'logs/operation-logs',
          name: 'operation-logs',
          component: () => import('@/views/Logs/Operation-logs/index.vue'),
          meta: { resource: 'operation-logs' },
        },
        {
          path: 'platform/code-generator',
          name: 'code-generator',
          component: () => import('@/views/Platform/Code-generator/index.vue'),
          meta: { resource: 'code-generator' },
        },
        {
          path: 'organization/departments',
          name: 'departments',
          component: () => import('@/views/Organization/Departments/index.vue'),
          meta: { resource: 'departments' },
        },
        {
          path: 'system/sessions',
          name: 'sessions',
          component: () => import('@/views/System/Sessions/index.vue'),
          meta: { resource: 'sessions' },
        },
        ...generatedRoutes.map((item) => ({
          path: item.path.replace(/^\//, ''),
          name: item.resource,
          component: generatedPages[`../views/${item.page}`]!,
          meta: { resource: item.resource },
        })),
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
