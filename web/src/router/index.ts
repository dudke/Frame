// 页面路由 登录状态与访问权限守卫
import { language, t } from '@/i18n'
import { appearance } from '@/stores/appearance'
import { watch, type Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/common/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource, generatedRoutes } from '@/modules/navigation'
import { recordMenuVisit } from '@/modules/menu-visits'
import { canOpen } from '@/modules/navigation'

const generatedPages = import.meta.glob<{ default: Component }>('../views/**/*.vue')
const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/Authentication/LoginView.vue'),
      meta: { public: true, title: '登录' },
    },
    {
      path: '/',
      component: () => import('@/layouts/AdminLayout.vue'),
      children: [
        ...([{path:'entries',resource:'accounting'}, {path:'overview',resource:'accounting-overview'}, {path:'accounts',resource:'accounting-accounts'}, {path:'categories',resource:'accounting-categories'}, {path:'templates',resource:'accounting-templates'}, {path:'currencies',resource:'accounting-currencies'}]).map(item=>({path:'personal/accounting/'+item.path,name:item.resource,component:()=>import('@/views/Personal/AccountingView.vue'),props:{section:item.path},meta:{resource:item.resource}})),
        ...([{path:'notebooks',resource:'notebooks'}, {path:'entries',resource:'notes'}]).map(item=>({path:'personal/notes/'+item.path,name:item.resource,component:()=>import('@/views/Personal/NotesView.vue'),props:{section:item.path},meta:{resource:item.resource}})),
        { path: 'personal/notes/history', name: 'note-history', component: () => import('@/views/Personal/NoteHistoryView.vue'), meta: { resource: 'note-history' } },
        { path: 'configuration/system-config', name: 'system-config', component: () => import('@/views/Configuration/SystemConfig.vue'), meta: { resource: 'system-config' } },
        { path: 'configuration/language-resources', name: 'language-resources', component: () => import('@/views/Configuration/LanguageResources.vue'), meta: { resource: 'language-resources' } },
        { path: 'configuration/dictionary', name: 'dictionary', component: () => import('@/views/Configuration/Dictionary.vue'), meta: { resource: 'dictionary' } },
        { path: 'logs/audit-logs', name: 'audit-logs', component: () => import('@/views/Logs/AuditLogs.vue'), meta: { resource: 'audit-logs' } },
        { path: 'logs/exception-logs', name: 'exception-logs', component: () => import('@/views/Logs/ExceptionLogs.vue'), meta: { resource: 'exception-logs' } },
        { path: 'configuration/mail', name: 'mail', component: () => import('@/views/Configuration/Mail.vue'), meta: { resource: 'mail' } },
        { path: 'configuration/rabbitmq', name: 'rabbitmq', component: () => import('@/views/Configuration/RabbitMq.vue'), meta: { resource: 'rabbitmq' } },
        { path: 'configuration/redis', name: 'redis', component: () => import('@/views/Configuration/Redis.vue'), meta: { resource: 'redis' } },
        { path: 'configuration/scheduled-jobs', name: 'scheduled-jobs', component: () => import('@/views/Configuration/ScheduledJobs.vue'), meta: { resource: 'scheduled-jobs' } },
        { path: 'logs/job-logs', name: 'job-logs', component: () => import('@/views/Logs/JobLogs.vue'), meta: { resource: 'job-logs' } },
        {
          path: '',
          name: 'overview',
          component: () => import('@/views/Dashboard/OverviewView.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'system/users',
          name: 'users',
          component: () => import('@/views/System/Users.vue'),
          meta: { resource: 'users' },
        },
        {
          path: 'system/roles',
          name: 'roles',
          component: () => import('@/views/System/Roles.vue'),
          meta: { resource: 'roles' },
        },
        {
          path: 'system/menus',
          name: 'menus',
          component: () => import('@/views/System/Menus.vue'),
          meta: { resource: 'menus' },
        },
        {
          path: 'platform/organizations',
          name: 'organizations',
          component: () => import('@/views/Platform/Organizations.vue'),
          meta: { resource: 'organizations' },
        },
        {
          path: 'organization/positions',
          name: 'positions',
          component: () => import('@/views/Organization/Positions.vue'),
          meta: { resource: 'positions' },
        },
        {
          path: 'logs/login-logs',
          name: 'login-logs',
          component: () => import('@/views/Logs/LoginLogs.vue'),
          meta: { resource: 'login-logs' },
        },
        {
          path: 'logs/operation-logs',
          name: 'operation-logs',
          component: () => import('@/views/Logs/OperationLogs.vue'),
          meta: { resource: 'operation-logs' },
        },
        {
          path: 'platform/code-generator',
          name: 'code-generator',
          component: () => import('@/views/Platform/CodeGenerator.vue'),
          meta: { resource: 'code-generator' },
        },
        {
          path: 'organization/departments',
          name: 'departments',
          component: () => import('@/views/Organization/Departments.vue'),
          meta: { resource: 'departments' },
        },
        {
          path: 'system/sessions',
          name: 'sessions',
          component: () => import('@/views/System/Sessions.vue'),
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

router.beforeEach(async (to) => {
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
  if (to.path === '/login' && auth.profile) return '/'
  if (to.name === 'code-generator' && !auth.profile?.isAdministrator) return '/403'
  if (to.meta.resource) {
    const module = moduleByResource(String(to.meta.resource))
    if (!module) return '/404'
    if (!canOpen(module, auth.profile)) return '/403'
  }
})
router.afterEach((to,from,failure) => {
  if(!failure && to.path!==from.path && to.meta.resource)recordMenuVisit(String(to.meta.resource))
  const title = moduleByResource(String(to.meta.resource))?.title || to.meta.title || 'Frame'
  document.title = `${t(title)} · ${appearance.systemName}`
})
watch([language, () => appearance.systemName], () => {
  const route = router.currentRoute.value
  document.title = `${t(moduleByResource(String(route.meta.resource))?.title || route.meta.title || 'Frame')} · ${appearance.systemName}`
})
export default router
