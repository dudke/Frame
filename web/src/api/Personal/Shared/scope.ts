import { computed } from 'vue'
import { useAuthStore } from '@/stores/auth'
// 仅用作个人页面的请求生命周期标识，禁止作为组织请求头发送。
export const personalScopeIds = computed(() => {
  const user = useAuthStore().profile?.user.id
  return user ? [String(user)] : []
})
export function isPersonalPermission(code: string) {
  return /^(notes|notebooks|note-history|accounting|couple|todos|chat|games|news)(:|-)/.test(code)
}
