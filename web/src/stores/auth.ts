// 登录资料 组织上下文及权限状态管理
import { t } from '@/i18n'
import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi, type Profile } from '@/api/common/admin'
import { hasSession, setSession, revokeCurrentSession } from '@/api/common/client'
import { resetAppearance, runtimeSettings, setLoginOrganization } from './appearance'
import { managementContext, selectedOrganizationIds, organizationOptions, rowOrganizations } from '@/api/common/management-context'

export const useAuthStore = defineStore('auth', () => {
  const profile = ref<Profile | null>(null)
  const loading = ref(false)
  const settings = runtimeSettings
  const permissionSet = computed(() => new Set(profile.value?.permissions || []))
  let initializing: Promise<void> | null = null
  let version = 0
  const can = (permission: string) =>
    !!profile.value?.isAdministrator || (managementContext.value ? managementContext.value.permissions.includes(permission) : permissionSet.value.has(permission))

  // 读取当前用户身份菜单和权限
  async function loadProfile() {
    const current = version
    const result = await authApi.profile()
    if (current === version && hasSession()) {
      profile.value = result
      setLoginOrganization(result.organizationId)
    }
  }
  // 初始化当前页面的数据和权限范围
  async function initialize() {
    if (!hasSession() || profile.value) return
    if (!initializing)
      initializing = loadProfile().finally(() => {
        initializing = null
      })
    return initializing
  }
  // 提交登录信息并加载账号权限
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
  // 取消旧请求并释放预览资源
  function clear() {
    resetAppearance()
    managementContext.value=null
    selectedOrganizationIds.value=[]
    organizationOptions.value=[]
    rowOrganizations.clear()
    version++
    setSession(null)
    profile.value = null
    settings.value = null
  }
  // 撤销登录会话并清理界面状态
  async function logout() {
    const revocation = revokeCurrentSession()
    clear()
    await revocation
  }
  return { profile, settings, loading, can, initialize, login, logout, clear, loadProfile }
})
