import { reactive, ref } from 'vue'
import { request } from '@/api/Common/client'
import type { FrameworkSettings } from '@/api/Common/admin'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { setOnlineTranslations } from '@/i18n'

export const appearance = reactive({ systemName: 'Frame', welcomeMessage: '欢迎使用管理工作台' })
export const runtimeSettings = ref<FrameworkSettings | null>(null)
let version = 0
let resourceScope = ''
let loginOrganizationId = ''
interface RuntimeResources {
  version: string
  appearance: { systemName: string; welcomeMessage: string; notificationPopupEnabled: boolean; settings: FrameworkSettings }
  translations: Record<string, Record<string, string>>
}
const pending = new Map<string, Promise<RuntimeResources>>()
const translationSnapshots = new Map<string, Pick<RuntimeResources,'version'|'translations'>>()
let resourceEpoch = 0
// 更新登录组织用于后续运行资源读取
export function setLoginOrganization(id: string) { loginOrganizationId = id }
// 同组织的界面与通知配置消费者只共享在途请求 不保存授权结果
export function getRuntimeResources(organizationId = loginOrganizationId): Promise<RuntimeResources> {
  const key = organizationId || 'login'
  const existing = pending.get(key)
  if (existing) return existing
  const cached = translationSnapshots.get(key), epoch = resourceEpoch
  const path = '/system/runtime-resources' + (cached ? '?knownVersion=' + encodeURIComponent(cached.version) : '')
  const task = request<Omit<RuntimeResources,'translations'> & {translations:RuntimeResources['translations']|null}>(path, {
    loginOrganization: !organizationId,
    headers: organizationId ? { 'X-Organization-Id': organizationId } : undefined,
  }).then(result => {
    const value: RuntimeResources = {...result,translations:result.translations??cached?.translations??{}}
    if (epoch === resourceEpoch) translationSnapshots.set(key,{version:value.version,translations:value.translations})
    return value
  }).finally(() => { if (pending.get(key) === task) pending.delete(key) })
  pending.set(key, task)
  return task
}
// 清理组织运行资源并恢复默认界面
export function resetAppearance() {
  version++
  resourceScope = ''
  runtimeSettings.value = null
  loginOrganizationId = ''
  pending.clear()
  translationSnapshots.clear()
  resourceEpoch++
  setOnlineTranslations({})
  Object.assign(appearance, { systemName: 'Frame', welcomeMessage: '欢迎使用管理工作台' })
}
// 组织界面参数和翻译使用同一目标 防止切换组织后的异步结果串用
export async function refreshAppearance() {
  const current = ++version
  const single = selectedOrganizationIds.value.length === 1
  const scope = single ? selectedOrganizationIds.value[0]! : 'login'
  if (scope !== resourceScope) { resourceScope = scope; setOnlineTranslations({}) }
  const { appearance: result, translations } = await getRuntimeResources(single ? selectedOrganizationIds.value[0]! : loginOrganizationId)
  if (current === version) {
    Object.assign(appearance, {systemName:result.systemName,welcomeMessage:result.welcomeMessage})
    runtimeSettings.value = result.settings
    setOnlineTranslations(translations)
  }
}
