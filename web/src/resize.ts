// 拖动宽度与本机偏好 不写入业务数据
import { computed, onBeforeUnmount, ref, toValue, type MaybeRefOrGetter } from 'vue'
export function readWidths(key: string): Record<string, number> {
  try {
    const value = JSON.parse(localStorage.getItem(key) || '{}')
    return Object.fromEntries(
      Object.entries(value).filter(
        ([, width]) =>
          typeof width === 'number' && Number.isFinite(width) && width >= 40 && width <= 1600,
      ),
    ) as Record<string, number>
  } catch {
    return {}
  }
}
export function saveWidths(key: string, values: Record<string, number>) {
  try {
    localStorage.setItem(key, JSON.stringify(values))
  } catch {
    /* 本机存储不可用时只保留当前会话 */
  }
}
export function startResize(
  event: PointerEvent,
  width: number,
  change: (value: number) => void,
  finish: () => void = () => {},
  minimum = 60,
  maximum = 1000,
) {
  event.preventDefault()
  event.stopPropagation()
  const start = event.clientX
  const move = (next: PointerEvent) =>
    change(Math.max(minimum, Math.min(maximum, Math.round(width + next.clientX - start))))
  const stop = () => {
    window.removeEventListener('pointermove', move)
    window.removeEventListener('pointerup', stop)
    window.removeEventListener('pointercancel', stop)
    finish()
  }
  window.addEventListener('pointermove', move)
  window.addEventListener('pointerup', stop)
  window.addEventListener('pointercancel', stop)
  return stop
}
export function useColumnWidths(key: MaybeRefOrGetter<string>) {
  const changes = ref<Record<string, Record<string, number>>>({})
  const widths = computed(() => changes.value[toValue(key)] || readWidths(toValue(key)))
  let stop: (() => void) | undefined
  function resize(
    event: PointerEvent,
    column: string,
    width: number,
    initialWidths: Record<string, number> = {},
  ) {
    stop?.()
    const storageKey = toValue(key)
    changes.value[storageKey] = { ...initialWidths, ...widths.value }
    stop = startResize(
      event,
      width,
      (value) => {
        changes.value[storageKey]![column] = value
      },
      () => saveWidths(storageKey, changes.value[storageKey]!),
    )
  }
  onBeforeUnmount(() => stop?.())
  return { widths, resize }
}
