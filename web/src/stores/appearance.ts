import { reactive, ref } from 'vue'
import { request } from '@/api/client'
import type { FrameworkSettings } from '@/api/admin'
import { selectedOrganizationIds } from '@/api/management-context'
import { setOnlineTranslations } from '@/i18n'

export const appearance = reactive({ systemName: 'Frame', welcomeMessage: '欢迎使用管理工作台' })
export const runtimeSettings = ref<FrameworkSettings | null>(null)
let version = 0
let resourceScope = ''
export function resetAppearance() {
  version++
  resourceScope = ''
  runtimeSettings.value = null
  setOnlineTranslations({})
  Object.assign(appearance, { systemName: 'Frame', welcomeMessage: '欢迎使用管理工作台' })
}
/** 组织界面参数和翻译使用同一目标 防止切换组织后的异步结果串用 */
export async function refreshAppearance() {
  const current = ++version
  const single = selectedOrganizationIds.value.length === 1
  const scope = single ? selectedOrganizationIds.value[0]! : 'login'
  if (scope !== resourceScope) { resourceScope = scope; setOnlineTranslations({}) }
  const options = { loginOrganization: !single, headers: single ? { 'X-Organization-Id': selectedOrganizationIds.value[0]! } : undefined }
  const [result, translations] = await Promise.all([
    request<{ systemName: string; welcomeMessage: string; settings: FrameworkSettings }>('/system/appearance', options),
    request<Record<string, Record<string, string>>>('/language-resources/runtime', options),
  ])
  if (current === version) {
    Object.assign(appearance, {systemName:result.systemName,welcomeMessage:result.welcomeMessage})
    runtimeSettings.value = result.settings
    setOnlineTranslations(translations)
  }
}
