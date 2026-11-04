// 登录资料 组织上下文及权限状态管理
import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi, type Profile } from '@/api/Common/admin'
import { hasSession, setSession, revokeCurrentSession, request, type TokenPair } from '@/api/Common/client'
import { resetAppearance, runtimeSettings, setLoginOrganization } from './appearance'
import { managementContext, selectedOrganizationIds, organizationOptions, rowOrganizations } from '@/api/Common/management-context'
import { isPersonalPermission } from '@/api/Personal/Shared/scope'
import { synchronizePersonalActor } from '@/api/Personal/Shared/personal-access'

export const useAuthStore = defineStore('auth', () => {
  const profile = ref<Profile | null>(null)
  const loading = ref(false)
  const settings = runtimeSettings
  const permissionSet = computed(() => new Set(profile.value?.permissions || []))
  let initializing: Promise<void> | null = null
  let version = 0
  let profileRequest: { version: number; promise: Promise<Profile | null> } | null = null
  const can = (permission: string) =>
    !!profile.value?.isAdministrator || (isPersonalPermission(permission) ? permissionSet.value.has(permission) : managementContext.value ? managementContext.value.permissions.includes(permission) : permissionSet.value.has(permission))

  // 读取当前用户身份菜单和权限
  function loadProfile(force = false): Promise<Profile | null> {
    if (force) version++
    const current = version
    if (profileRequest?.version === current) return profileRequest.promise
    // 只合并同一会话的在途读取，完成后不缓存权限响应。
    const promise = authApi.profile().then((result) => {
      if (current !== version || !hasSession()) return null
      // /me 仅传输一份当前组织权限，在本地补齐管理筛选所需的结构。
      for (const organization of result.organizations) {
        if (organization.id === result.organizationId)
          organization.permissions = result.permissions
      }
      synchronizePersonalActor(result.user.id)
      profile.value = result
      setLoginOrganization(result.organizationId || '')
      return result
    }).finally(() => {
      if (profileRequest?.promise === promise) profileRequest = null
    })
    profileRequest = { version: current, promise }
    return promise
  }
  // 初始化当前页面的数据和权限范围
  async function initialize() {
    if (!hasSession() || profile.value) return
    if (!initializing)
      initializing = loadProfile().then(() => undefined).finally(() => {
        initializing = null
      })
    return initializing
  }
  // 提交登录信息并加载账号权限
  async function login(userName: string, password: string, organizationId: string) {
    loading.value = true
    try {
      setSession(await authApi.login(userName.trim(), password, organizationId))
      await loadProfile(true)
    } catch (error) {
      clear()
      throw error
    } finally {
      loading.value = false
    }
  }
  async function switchOrganization(id:string,leave=false) {
    const result=await request<TokenPair>(leave?'/auth/leave-organization':'/auth/switch-organization',{method:'POST',body:{organizationId:id}})
    setSession(result)
    managementContext.value=null;rowOrganizations.clear()
    version++
    profile.value=null
    let activeProfile: Profile | null
    try {
      activeProfile = await loadProfile()
    } catch(error) {
      clear()
      throw error
    }
    if(!activeProfile?.organizationId)resetAppearance()
    organizationOptions.value=activeProfile?.organizations||[]
    selectedOrganizationIds.value=activeProfile?.organizationId?[activeProfile.organizationId]:[]
  }
  // 取消旧请求并释放预览资源
  function clear() {
    synchronizePersonalActor(undefined)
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
  return { profile, settings, loading, can, initialize, login, logout, clear, loadProfile, switchOrganization }
})
