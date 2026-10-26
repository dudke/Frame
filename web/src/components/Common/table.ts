// 表格列宽拖动 本机宽度偏好及原生表格列宽指令
// 拖动宽度与本机偏好 不写入业务数据
import { computed, onBeforeUnmount, ref, toValue, type MaybeRefOrGetter } from 'vue'
// 读取已保存的列宽偏好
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
// 保存用户调整后的列宽
export function saveWidths(key: string, values: Record<string, number>) {
  try {
    localStorage.setItem(key, JSON.stringify(values))
  } catch {
    /* 本机存储不可用时只保留当前会话 */
  }
}
// 开始拖动列宽并在结束时释放监听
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
// 为表格管理列宽和拖动状态
export function useColumnWidths(key: MaybeRefOrGetter<string>) {
  const changes = ref<Record<string, Record<string, number>>>({})
  const widths = computed(() => changes.value[toValue(key)] || readWidths(toValue(key)))
  let stop: (() => void) | undefined
  // 根据拖动位置更新目标宽度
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

// 原生列表的列宽拖动 适用于生成历史 字段配置和明细编辑器
import type { ObjectDirective } from 'vue'
import { t } from '@/i18n'
interface State {
  count: number
  group: HTMLTableColElement[]
  stop?: () => void
}
const states = new WeakMap<HTMLTableElement, State>()
// 为表格绑定列宽调整能力
function attach(table: HTMLTableElement, key: string) {
  const headers = [...table.querySelectorAll<HTMLTableCellElement>('thead th')]
  const previous = states.get(table)
  if (
    !headers.length ||
    (previous?.count === headers.length &&
      headers.every((header) => header.querySelector('.column-resizer')))
  )
    return
  previous?.stop?.()
  table
    .querySelectorAll('.column-resizer, colgroup[data-resizable]')
    .forEach((element) => element.remove())
  const widths = readWidths(key)
  const measured = headers.map(
    (header, index) => widths[String(index)] || Math.max(60, header.getBoundingClientRect().width),
  )
  const group = document.createElement('colgroup')
  group.dataset.resizable = 'true'
  const columns = measured.map((width) => {
    const column = document.createElement('col')
    column.style.width = `${width}px`
    group.append(column)
    return column
  })
  table.prepend(group)
  table.style.tableLayout = 'fixed'
  const update = () => {
    table.style.width = `${measured.reduce((sum, value) => sum + value, 0)}px`
  }
  update()
  const state: State = { count: headers.length, group: columns }
  states.set(table, state)
  headers.forEach((header, index) => {
    header.style.position = 'relative'
    const handle = document.createElement('span')
    handle.className = 'column-resizer'
    handle.title = t('拖动调整列宽')
    handle.addEventListener('click', (event) => event.stopPropagation())
    handle.addEventListener('pointerdown', (event) => {
      state.stop?.()
      state.stop = startResize(
        event,
        measured[index]!,
        (width) => {
          measured[index] = width
          columns[index]!.style.width = `${width}px`
          update()
        },
        () =>
          saveWidths(
            key,
            Object.fromEntries(measured.map((width, position) => [String(position), width])),
          ),
      )
    })
    header.append(handle)
  })
}
export const resizableTable: ObjectDirective<HTMLTableElement, string> = {
  mounted: (table, binding) => attach(table, `frame.native.columns:${binding.value}`),
  updated: (table, binding) => attach(table, `frame.native.columns:${binding.value}`),
  beforeUnmount: (table) => {
    states.get(table)?.stop?.()
    states.delete(table)
  },
}
