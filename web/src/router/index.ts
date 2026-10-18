// 页面路由、登录状态与访问权限守卫。
import { language, t } from '@/i18n'
import { appearance } from '@/stores/appearance'
import { watch, type Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource, generatedRoutes } from '@/modules/navigation'
import { canOpen } from '@/modules/navigation'

const generatedPages = import.meta.glob<{ default: Component }>('../views/Generated/**/*.vue')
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
        { path: 'system/system-config', name: 'system-config', component: () => import('@/views/SystemManagement/SystemConfig.vue'), meta: { resource: 'system-config' } },
        { path: 'system/language-resources', name: 'language-resources', component: () => import('@/views/SystemManagement/LanguageResources.vue'), meta: { resource: 'language-resources' } },
        { path: 'system/dictionary', name: 'dictionary', component: () => import('@/views/SystemManagement/Dictionary.vue'), meta: { resource: 'dictionary' } },
        { path: 'system/audit-logs', name: 'audit-logs', component: () => import('@/views/Logs/AuditLogs.vue'), meta: { resource: 'audit-logs' } },
        { path: 'system/exception-logs', name: 'exception-logs', component: () => import('@/views/Logs/ExceptionLogs.vue'), meta: { resource: 'exception-logs' } },
        { path: 'system/mail', name: 'mail', component: () => import('@/views/SystemManagement/Mail.vue'), meta: { resource: 'mail' } },
        { path: 'system/rabbitmq', name: 'rabbitmq', component: () => import('@/views/SystemManagement/RabbitMq.vue'), meta: { resource: 'rabbitmq' } },
        { path: 'system/redis', name: 'redis', component: () => import('@/views/SystemManagement/Redis.vue'), meta: { resource: 'redis' } },
        { path: 'system/redis-test', name: 'redis-test', redirect: { path: '/system/redis', query: { tab: 'test' } } },
        { path: 'system/scheduled-jobs', name: 'scheduled-jobs', component: () => import('@/views/SystemManagement/ScheduledJobs.vue'), meta: { resource: 'scheduled-jobs' } },
        { path: 'system/job-logs', name: 'job-logs', component: () => import('@/views/Logs/JobLogs.vue'), meta: { resource: 'job-logs' } },
        {
          path: '',
          name: 'overview',
          component: () => import('@/views/Dashboard/OverviewView.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'system/users',
          name: 'users',
          component: () => import('@/views/SystemManagement/Users.vue'),
          meta: { resource: 'users' },
        },
        {
          path: 'system/roles',
          name: 'roles',
          component: () => import('@/views/SystemManagement/Roles.vue'),
          meta: { resource: 'roles' },
        },
        {
          path: 'system/menus',
          name: 'menus',
          component: () => import('@/views/SystemManagement/Menus.vue'),
          meta: { resource: 'menus' },
        },
        {
          path: 'system/organizations',
          name: 'organizations',
          component: () => import('@/views/PlatformManagement/Organizations.vue'),
          meta: { resource: 'organizations' },
        },
        {
          path: 'system/positions',
          name: 'positions',
          component: () => import('@/views/Organization/Positions.vue'),
          meta: { resource: 'positions' },
        },
        {
          path: 'system/login-logs',
          name: 'login-logs',
          component: () => import('@/views/Logs/LoginLogs.vue'),
          meta: { resource: 'login-logs' },
        },
        {
          path: 'system/operation-logs',
          name: 'operation-logs',
          component: () => import('@/views/Logs/OperationLogs.vue'),
          meta: { resource: 'operation-logs' },
        },
        {
          path: 'system/code-generator',
          name: 'code-generator',
          component: () => import('@/views/PlatformManagement/CodeGenerator.vue'),
          meta: { resource: 'code-generator' },
        },
        {
          path: 'system/departments',
          name: 'departments',
          component: () => import('@/views/Organization/Departments.vue'),
          meta: { resource: 'departments' },
        },
        {
          path: 'system/organization-members',
          name: 'organization-members',
          component: () => import('@/views/Organization/OrganizationMembers.vue'),
          meta: { resource: 'organization-members' },
        },
        {
          path: 'system/sessions',
          name: 'sessions',
          component: () => import('@/views/Authentication/Sessions.vue'),
          meta: { resource: 'sessions' },
        },
        ...generatedRoutes.map((item) => ({
          path: `system/${item.resource}`,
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
router.afterEach((to) => {
  const title = moduleByResource(String(to.meta.resource))?.title || to.meta.title || 'Frame'
  document.title = `${t(title)} · ${appearance.systemName}`
})
watch([language, () => appearance.systemName], () => {
  const route = router.currentRoute.value
  document.title = `${t(moduleByResource(String(route.meta.resource))?.title || route.meta.title || 'Frame')} · ${appearance.systemName}`
})
export default router
