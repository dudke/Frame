import { language, t } from '@/i18n'
import { watch } from 'vue'
import { createRouter, createWebHistory } from 'vue-router'
import { hasSession, ApiError } from '@/api/client'
import { useAuthStore } from '@/stores/auth'
import { moduleByResource } from '@/modules'
import { canOpen } from '@/navigation'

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
        {
          path: '',
          name: 'overview',
          component: () => import('@/views/Dashboard/OverviewView.vue'),
          meta: { title: '工作台' },
        },
        {
          path: 'system/code-generator',
          name: 'code-generator',
          component: () => import('@/views/SystemManagement/CodeGeneratorView.vue'),
          meta: { title: '代码生成器' },
        },
        {
          path: 'system/:resource',
          name: 'resource',
          component: () => import('@/views/Common/ResourceView.vue'),
        },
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
  if (to.name === 'resource') {
    const module = moduleByResource(String(to.params.resource))
    if (!module) return '/404'
    if (!canOpen(module, auth.profile)) return '/403'
  }
})
router.afterEach((to) => {
  const title = moduleByResource(String(to.params.resource))?.title || to.meta.title || 'Frame'
  document.title = `${t(title)} · Frame`
})
watch(language, () => {
  const route = router.currentRoute.value
  document.title = `${t(moduleByResource(String(route.params.resource))?.title || route.meta.title || 'Frame')} · Frame`
})
export default router
