// 登录资料、组织上下文及权限状态管理。
import { t } from '@/i18n'
import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi, type Profile, type FrameworkSettings } from '@/api/admin'
import { hasSession, setSession } from '@/api/client'
import { managementContext, selectedOrganizationIds, organizationOptions, rowOrganizations } from '@/api/management-context'

export const useAuthStore = defineStore('auth', () => {
  const profile = ref<Profile | null>(null)
  const loading = ref(false)
  const settings = ref<FrameworkSettings | null>(null)
  const permissionSet = computed(() => new Set(profile.value?.permissions || []))
  let initializing: Promise<void> | null = null
  let version = 0
  const can = (permission: string) =>
    !!profile.value?.isAdministrator || (managementContext.value ? managementContext.value.permissions.includes(permission) : permissionSet.value.has(permission))

  async function loadProfile() {
    const current = version
    const [result, limits] = await Promise.all([authApi.profile(), authApi.settings()])
    if (current === version && hasSession()) {
      profile.value = result
      settings.value = limits
    }
  }
  async function initialize() {
    if (!hasSession() || profile.value) return
    if (!initializing)
      initializing = loadProfile().finally(() => {
        initializing = null
      })
    return initializing
  }
  async function login(userName: string, password: string, organizationId: string) {
    loading.value = true
    try {
      setSession(await authApi.login(userName.trim(), password, organizationId))
      await loadProfile()
    } catch (error) {
      clear()
      throw error
    } finally {
      loading.value = false
    }
  }
  function clear() {
    managementContext.value=null
    selectedOrganizationIds.value=[]
    organizationOptions.value=[]
    rowOrganizations.clear()
    version++
    setSession(null)
    profile.value = null
    settings.value = null
  }
  async function logout() {
    try {
      if (hasSession()) await authApi.logout()
    } finally {
      clear()
    }
  }
  return { profile, settings, loading, can, initialize, login, logout, clear, loadProfile }
})
