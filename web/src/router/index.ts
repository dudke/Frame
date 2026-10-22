// 页面路由 登录状态与访问权限守卫
import { language, t } from '@/i18n'
import { appearance } from '@/stores/appearance'
import { watch, type Component } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/common/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource, generatedRoutes } from '@/modules/navigation'
import { recordMenuVisit } from '@/modules/menu-visits'
import { canOpen, coupleRouteResource } from '@/modules/navigation'

const generatedPages = import.meta.glob<{ default: Component }>('../views/**/*.vue')
const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/login',
      name: 'login',
      component: () => import('@/views/login/index.vue'),
      meta: { public: true, title: '登录' },
    },
    {
      path: '/',
      component: () => import('@/layouts/AdminLayout.vue'),
      children: [
        { path: '', redirect: '/dashboard' },
        {path:'personal/couple/home',name:'couple',component:()=>import('@/views/personal/couple/home/index.vue'),meta:{resource:'couple'}},
        {path:'personal/couple/calendar',name:'couple-calendar',component:()=>import('@/views/personal/couple/calendar/index.vue'),meta:{resource:'couple-calendar'}},
        {path:'personal/couple/period',name:'couple-period',component:()=>import('@/views/personal/couple/period/index.vue'),meta:{resource:'couple-period'}},
        {path:'personal/couple/plans',name:'couple-plans',component:()=>import('@/views/personal/couple/plans/index.vue'),meta:{resource:'couple-plans'}},
        {path:'personal/couple/capsule',name:'couple-capsule',component:()=>import('@/views/personal/couple/capsule/index.vue'),meta:{resource:'couple-capsule'}},
        {path:'personal/couple/question',name:'couple-question',component:()=>import('@/views/personal/couple/question/index.vue'),meta:{resource:'couple-question'}},
        {path:'personal/couple/album',name:'couple-album',component:()=>import('@/views/personal/couple/album/index.vue'),meta:{resource:'couple-album'}},
        {path:'personal/couple/profile',name:'couple-profile',component:()=>import('@/views/personal/couple/profile/index.vue'),meta:{resource:'couple-profile'}},
        {path:'personal/couple/reminders',name:'couple-reminders',component:()=>import('@/views/personal/couple/reminders/index.vue'),meta:{resource:'couple-reminders'}},
        {path:'personal/accounting/entries',name:'accounting',component:()=>import('@/views/personal/accounting/entries/index.vue'),meta:{resource:'accounting'}},
        {path:'personal/accounting/overview',name:'accounting-overview',component:()=>import('@/views/personal/accounting/overview/index.vue'),meta:{resource:'accounting-overview'}},
        {path:'personal/accounting/accounts',name:'accounting-accounts',component:()=>import('@/views/personal/accounting/accounts/index.vue'),meta:{resource:'accounting-accounts'}},
        {path:'personal/accounting/categories',name:'accounting-categories',component:()=>import('@/views/personal/accounting/categories/index.vue'),meta:{resource:'accounting-categories'}},
        {path:'personal/accounting/templates',name:'accounting-templates',component:()=>import('@/views/personal/accounting/templates/index.vue'),meta:{resource:'accounting-templates'}},
        {path:'personal/accounting/currencies',name:'accounting-currencies',component:()=>import('@/views/personal/accounting/currencies/index.vue'),meta:{resource:'accounting-currencies'}},
        {path:'personal/notes/entries',name:'notes',component:()=>import('@/views/personal/notes/entries/index.vue'),meta:{resource:'notes'}},
        {path:'personal/notes/notebooks',name:'notebooks',component:()=>import('@/views/personal/notes/notebooks/index.vue'),meta:{resource:'notebooks'}},
        { path: 'personal/notes/history', name: 'note-history', component: () => import('@/views/personal/notes/history/index.vue'), meta: { resource: 'note-history' } },
        { path: 'configuration/system-config', name: 'system-config', component: () => import('@/views/configuration/system-config/index.vue'), meta: { resource: 'system-config' } },
        { path: 'configuration/language-resources', name: 'language-resources', component: () => import('@/views/configuration/language-resources/index.vue'), meta: { resource: 'language-resources' } },
        { path: 'configuration/dictionary', name: 'dictionary', component: () => import('@/views/configuration/dictionary/index.vue'), meta: { resource: 'dictionary' } },
        { path: 'logs/audit-logs', name: 'audit-logs', component: () => import('@/views/logs/audit-logs/index.vue'), meta: { resource: 'audit-logs' } },
        { path: 'logs/exception-logs', name: 'exception-logs', component: () => import('@/views/logs/exception-logs/index.vue'), meta: { resource: 'exception-logs' } },
        { path: 'configuration/mail', name: 'mail', component: () => import('@/views/configuration/mail/index.vue'), meta: { resource: 'mail' } },
        { path: 'configuration/rabbitmq', name: 'rabbitmq', component: () => import('@/views/configuration/rabbitmq/index.vue'), meta: { resource: 'rabbitmq' } },
        { path: 'configuration/redis', name: 'redis', component: () => import('@/views/configuration/redis/index.vue'), meta: { resource: 'redis' } },
        { path: 'configuration/scheduled-jobs', name: 'scheduled-jobs', component: () => import('@/views/configuration/scheduled-jobs/index.vue'), meta: { resource: 'scheduled-jobs' } },
        { path: 'logs/job-logs', name: 'job-logs', component: () => import('@/views/logs/job-logs/index.vue'), meta: { resource: 'job-logs' } },
        {
          path: 'dashboard',
          name: 'overview',
          component: () => import('@/views/dashboard/index.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'system/users',
          name: 'users',
          component: () => import('@/views/system/users/index.vue'),
          meta: { resource: 'users' },
        },
        {
          path: 'system/roles',
          name: 'roles',
          component: () => import('@/views/system/roles/index.vue'),
          meta: { resource: 'roles' },
        },
        {
          path: 'system/menus',
          name: 'menus',
          component: () => import('@/views/system/menus/index.vue'),
          meta: { resource: 'menus' },
        },
        {
          path: 'platform/organizations',
          name: 'organizations',
          component: () => import('@/views/platform/organizations/index.vue'),
          meta: { resource: 'organizations' },
        },
        {
          path: 'organization/positions',
          name: 'positions',
          component: () => import('@/views/organization/positions/index.vue'),
          meta: { resource: 'positions' },
        },
        {
          path: 'logs/login-logs',
          name: 'login-logs',
          component: () => import('@/views/logs/login-logs/index.vue'),
          meta: { resource: 'login-logs' },
        },
        {
          path: 'logs/operation-logs',
          name: 'operation-logs',
          component: () => import('@/views/logs/operation-logs/index.vue'),
          meta: { resource: 'operation-logs' },
        },
        {
          path: 'platform/code-generator',
          name: 'code-generator',
          component: () => import('@/views/platform/code-generator/index.vue'),
          meta: { resource: 'code-generator' },
        },
        {
          path: 'organization/departments',
          name: 'departments',
          component: () => import('@/views/organization/departments/index.vue'),
          meta: { resource: 'departments' },
        },
        {
          path: 'system/sessions',
          name: 'sessions',
          component: () => import('@/views/system/sessions/index.vue'),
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
  if (to.path === '/login' && auth.profile) return '/dashboard'
  if (to.name === 'code-generator' && !auth.profile?.isAdministrator) return '/403'
  if (to.meta.resource) {
    const resource = coupleRouteResource(to.path,to.query.tab,auth.profile)
    if(resource===null)return '/403'
    const module = moduleByResource(resource||String(to.meta.resource))
    if (!module) return '/404'
    if (!canOpen(module, auth.profile)) return '/403'
  }
})
router.afterEach((to,from,failure) => {
  const resource=coupleRouteResource(to.path,to.query.tab,useAuthStore().profile)||String(to.meta.resource)
  const previous=coupleRouteResource(from.path,from.query.tab,useAuthStore().profile)||String(from.meta.resource)
  if(!failure && (to.path!==from.path||resource!==previous) && to.meta.resource)recordMenuVisit(resource)
  const title = moduleByResource(coupleRouteResource(to.path,to.query.tab,useAuthStore().profile)||String(to.meta.resource))?.title || to.meta.title || 'Frame'
  document.title = `${t(title)} · ${appearance.systemName}`
})
watch([language, () => appearance.systemName], () => {
  const route = router.currentRoute.value
  document.title = `${t(moduleByResource(coupleRouteResource(route.path,route.query.tab,useAuthStore().profile)||String(route.meta.resource))?.title || route.meta.title || 'Frame')} · ${appearance.systemName}`
})
export default router
