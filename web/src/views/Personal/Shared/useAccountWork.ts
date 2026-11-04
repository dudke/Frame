import { ref, watch, onBeforeUnmount } from 'vue'
import { useAuthStore } from '@/stores/auth'
// 账号或显式读取范围切换使在途响应失效；组织切换保持账号数据。
export function useAccountWork(scope?:()=>unknown) {
  const auth = useAuthStore(),
    busy = ref(false),
    error = ref('')
  let generation = 0
  const stop = watch(
    [() => auth.profile?.user.id,()=>scope?.()],
    () => {
      generation++
      error.value = ''
      busy.value = false
    },
  )
  onBeforeUnmount(() => {
    generation++
    stop()
  })
  async function run<T>(work: () => Promise<T>, apply?: (value: T) => void) {
    if (busy.value) return
    const version = generation
    busy.value = true
    error.value = ''
    try {
      const result = await work()
      if (version === generation) apply?.(result)
      return version === generation ? result : undefined
    } catch (cause) {
      if (version === generation)
        error.value = cause instanceof Error ? cause.message : String(cause)
    } finally {
      if (version === generation) busy.value = false
    }
  }
  return { auth, busy, error, run }
}
