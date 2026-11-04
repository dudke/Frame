// 虚拟列表列渲染 当前页选择 表头筛选和拖动列宽
import { computed, h, type Ref, type ComputedRef } from 'vue'
import {
  ElButton,
  ElCheckbox,
  ElPopover,
  TableV2FixedDir,
  type Column as TableColumn,
} from 'element-plus'
import { t } from '@/i18n'
import type { Row, FieldDefinition, FieldFilter } from '@/api/Common/admin'
import type { Module, Column } from '@/components/Common/Resource/resource'
import type { ResourceOptions } from '@/components/Common/Resource/useResourceList'
import { useColumnWidths } from '@/components/Common/table'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { selectedOrganizationIds } from '@/api/Common/management-context'
interface ColumnsContext {
  module: ComputedRef<Module>
  rows: Ref<Row[]>
  page: Ref<number>
  pageSize: Ref<number>
  availableQueryFields: ComputedRef<FieldDefinition[]>
  columnFilters: Ref<Record<string, FieldFilter[]>>
  openedColumnFilters: Ref<Record<string, boolean>>
  selectedIds: Ref<Set<string>>
  busy: Ref<string>
  actionWidth: ComputedRef<number>
  hasActions: ComputedRef<boolean>
  can: (action: string) => boolean
  selectRow: (id: string, checked: boolean) => void
  filterColumn: (key: string, value: FieldFilter[]) => void
  format: (value: unknown, column: Column) => string
  detail: (row: Row) => Promise<void>
  edit: (row: Row) => Promise<void>
  remove: (row: Row) => Promise<void>
  columnWidths: ReturnType<typeof useColumnWidths>['widths']
  resizeColumn: ReturnType<typeof useColumnWidths>['resize']
  options: ResourceOptions
}
// 构造公共列表的列展示与操作入口
export function useResourceColumns(context: ColumnsContext) {
  const {
    module,
    rows,
    page,
    pageSize,
    availableQueryFields,
    columnFilters,
    openedColumnFilters,
    selectedIds,
    busy,
    actionWidth,
    hasActions,
    can,
    selectRow,
    filterColumn,
    format,
    detail,
    edit,
    remove,
    columnWidths,
    resizeColumn,
    options,
  } = context
  // 仅渲染可见行 分页选择较大时也能保持界面流畅
  const tableColumns = computed<TableColumn[]>(() => {
    if (!module.value) return []
    const visibleColumns: Column[] = [...(options.organizationScope !== false && selectedOrganizationIds.value.length>1 ? [{key:'organizationName',label:'所属组织',width:160}] : []), ...module.value.columns]
    const columns: TableColumn[] = visibleColumns.map((column) => ({
      key: column.key,
      align: 'center',
      dataKey: column.key,
      title: t(column.label),
      headerCellRenderer: () =>
        h('div', { class: 'column-heading' }, [
          h('span', t(column.label)),
          availableQueryFields.value.some((field) => field.key === column.key)
            ? h(
                ElPopover,
                {
                  trigger: 'click',
                  width: 430,
                  onShow: () => {
                    openedColumnFilters.value[column.key] = true
                  },
                  onHide: () => {
                    openedColumnFilters.value[column.key] = false
                  },
                },
                {
                  reference: () =>
                    h(
                      ElButton,
                      {
                        link: true,
                        class: 'column-filter-trigger',
                        type: columnFilters.value[column.key]?.length ? 'primary' : undefined,
                        'aria-label': t(column.label) + ' ' + t('筛选'),
                        title: t('筛选'),
                      },
                      () =>
                        h(AppIcon, {
                          name: 'filter',
                          size: 12,
                          strokeWidth: 1.5,
                          active: openedColumnFilters.value[column.key],
                        }),
                    ),
                  default: () =>
                    h(FieldQuery, {
                      initialFilters: columnFilters.value[column.key],
                      fields: availableQueryFields.value.filter(
                        (field) => field.key === column.key && field.searchable,
                      ),
                      onSearch: (value: FieldFilter[]) => filterColumn(column.key, value),
                    }),
                },
              )
            : null,
        ]),
      width: Math.min(
        360,
        Math.max(
          column.width || 110,
          ...rows.value.slice(0, 100).map((row) => {
            const text = format(row[column.key], column)
            return Array.from(text).reduce(
              (width, character) => width + (character.charCodeAt(0) > 255 ? 14 : 8),
              32,
            )
          }),
        ),
      ),
      cellRenderer: ({ rowData }) => {
        const row = rowData as Row
        if (column.format === 'status')
          return h(
            'span',
            {
              class: ['status-label', row[column.key] ? 'positive' : 'negative'],
            },
            [
              h('i'),
              column.activeText || column.inactiveText
                ? t(String(row[column.key] ? column.activeText || '是' : column.inactiveText || '否'))
              : column.key === 'isSuccess'
                ? row[column.key]
                  ? t('成功')
                  : t('失败')
                : row[column.key]
                  ? t('启用')
                  : t('停用'),
            ],
          )
        const custom = options.cell?.(row, column)
        if (custom) return custom
        const text = format(row[column.key], column)
        return h(
          'span',
          {
            title: text,
            class: ['cell-text', ['code', 'userName'].includes(column.key) ? 'code-text' : ''],
          },
          text,
        )
      },
    }))
    columns.unshift(
      {
        key: 'selection',
        align: 'center',
        title: '',
        width: 46,
        fixed: TableV2FixedDir.LEFT,
        headerCellRenderer: () =>
          h(ElCheckbox, {
            modelValue: rows.value.length > 0 && selectedIds.value.size === rows.value.length,
            indeterminate: selectedIds.value.size > 0 && selectedIds.value.size < rows.value.length,
            'aria-label': t('全选当前页'),
            'onUpdate:modelValue': (value: unknown) => {
              selectedIds.value = new Set(value ? rows.value.map((row) => row.id) : [])
            },
          }),
        cellRenderer: ({ rowData }) =>
          h(ElCheckbox, {
            modelValue: selectedIds.value.has(rowData.id),
            'aria-label': t('选择记录'),
            'onUpdate:modelValue': (value: unknown) => selectRow(rowData.id, Boolean(value)),
          }),
      },
      {
        key: 'index',
        align: 'center',
        title: t('序号'),
        width: 80,
        fixed: TableV2FixedDir.LEFT,
        cellRenderer: ({ rowIndex }) =>
          h('span', String((page.value - 1) * pageSize.value + rowIndex + 1)),
      },
    )
    if (hasActions.value)
      columns.push({
        key: 'actions',
        align: 'center',
        title: t('操作'),
        width: actionWidth.value,
        fixed: TableV2FixedDir.RIGHT,
        cellRenderer: ({ rowData }) => {
          const row = rowData as Row
          const button = (
            label: string,
            action: () => unknown,
            danger = false,
            icon = 'settings',
          ) =>
            h(
              ElButton,
              {
                link: true,
                type: danger ? 'danger' : icon === 'edit' ? 'warning' : 'primary',
                disabled: !!busy.value,
                onClick: action,
              },
              () => [
                h(AppIcon, {
                  name: icon,
                  size: 15,
                }),
                t(label),
              ],
            )
          return h('div', { class: 'row-actions' }, [
            ...((options.canRow?.('detail',row) ?? true)?[button('详情', () => detail(row), false, 'search')]:[]),
            ...(!module.value!.readonly && can('update') && (options.canRow?.('update', row) ?? true)
              ? [button('编辑', () => edit(row), false, 'edit')]
              : []),
            ...(options.actions?.(row) || []),
            ...(!module.value!.readonly && can('delete') && (options.canRow?.('delete', row) ?? true)
              ? [button('删除', () => remove(row), true, 'delete')]
              : []),
          ])
        },
      })
    return columns
  })
  // 根据容器宽度分配表格列宽
  function fittedColumns(width: number): TableColumn[] {
    const columns = tableColumns.value
    const extra = Math.max(0, width - columns.reduce((sum, column) => sum + (columnWidths.value[String(column.key)] ?? column.width), 0))
    const count =
      columns.filter((column) => !['actions', 'selection', 'index'].includes(String(column.key)))
        .length || 1
    const fittedWidths = Object.fromEntries(
      columns.map((column) => [
        String(column.key),
        (columnWidths.value[String(column.key)] ?? column.width) +
            (['actions', 'selection', 'index'].includes(String(column.key))
              ? 0
              : extra / count),
      ]),
    )
    return columns.map((column): TableColumn => {
      const key = String(column.key)
      const currentWidth = fittedWidths[key]!
      return {
        ...column,
        width: currentWidth,
        headerCellRenderer: (props) =>
          h('div', { class: 'resizable-column-heading' }, [
            column.headerCellRenderer ? column.headerCellRenderer(props) : h('span', column.title),
            h('span', {
              class: 'column-resizer',
              title: t('拖动调整列宽'),
              onPointerdown: (event: PointerEvent) =>
                resizeColumn(event, key, currentWidth, fittedWidths),
              onClick: (event: MouseEvent) => event.stopPropagation(),
            }),
          ]),
      }
    })
  }

  return { fittedColumns }
}
