// 原生列表的列宽拖动 适用于生成历史 字段配置和明细编辑器
import type { ObjectDirective } from 'vue'
import { readWidths, saveWidths, startResize } from './resize'
import { t } from './i18n'
interface State {
  count: number
  group: HTMLTableColElement[]
  stop?: () => void
}
const states = new WeakMap<HTMLTableElement, State>()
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
