<script setup lang="ts">
import { language, t } from '@/i18n'

import { computed, h, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import {
  ElButton,
  ElCheckbox,
  ElPopover,
  ElMessage,
  ElMessageBox,
  ElTreeV2,
  TableV2FixedDir,
  type Column as TableColumn,
} from 'element-plus'
import { adminApi, type Row, type FieldDefinition, type FieldFilter } from '@/api/admin'
import { moduleByResource, type Assignment, type Column } from '@/modules'
import { useAuthStore } from '@/stores/auth'
import EntityDialog from '@/components/EntityDialog.vue'
import DetailTable from '@/components/DetailTable.vue'
import AssignmentDialog from '@/components/AssignmentDialog.vue'
import PasswordDialog from '@/components/PasswordDialog.vue'
import FieldQuery from '@/components/FieldQuery.vue'
import ImportDialog from '@/components/ImportDialog.vue'
import { buildTree } from '@/tree'
import AppIcon from '@/components/AppIcon.vue'
import TableFilterIcon from '@/components/TableFilterIcon.vue'
import { isMultiline } from '@/module-common'
import { selectQueryFields, selectableQueryFields, configureQueryFields } from '@/query-config'
import WidthHandle from '@/components/WidthHandle.vue'
import { useColumnWidths } from '@/resize'

const route = useRoute()
const auth = useAuthStore()
const module = computed(() => moduleByResource(String(route.params.resource)))
const treeWidth = ref(230)
const { widths: columnWidths, resize: resizeColumn } = useColumnWidths(
  () => `frame.columns:${auth.profile?.user.id}:${module.value?.resource}`,
)
const rows = ref<Row[]>([])
const page = ref(1)
const pageSize = ref(20)
const filters = ref<FieldFilter[]>([])
const columnFilters = ref<Record<string, FieldFilter[]>>({})
const openedColumnFilters = ref<Record<string, boolean>>({})
const selectedIds = ref<Set<string>>(new Set())
const configuredFields = computed(() =>
  configureQueryFields(fields.value, module.value?.queryFields, module.value?.fields),
)
const queryFields = computed(() =>
  selectQueryFields(configuredFields.value, module.value?.queryFields),
)
const availableQueryFields = computed(() =>
  selectableQueryFields(
    configuredFields.value.map((field) =>
      field.dorp &&
      !field.dorp.startsWith('enum-') &&
      !auth.can(field.dorp + ':read') &&
      !auth.can(field.dorp + ':dorp')
        ? { ...field, dorp: undefined }
        : field,
    ),
  ),
)
const queryPreferenceKey = computed(
  () =>
    `frame.query.fields:${auth.profile?.user.id}:${auth.profile?.organizationId}:${module.value?.resource}`,
)
function selectRow(id: string, checked: boolean) {
  const next = new Set(selectedIds.value)
  if (checked) next.add(id)
  else next.delete(id)
  selectedIds.value = next
}
function filterColumn(key: string, value: FieldFilter[]) {
  columnFilters.value = { ...columnFilters.value, [key]: value }
  page.value = 1
  void load()
}
const fields = ref<FieldDefinition[]>([])
const importVisible = ref(false)
const defaults = ref<Record<string, unknown>>({})
const menuRows = ref<Row[]>([])
const treeNodes = computed(() => buildTree(menuRows.value))
const selectedNode = ref<Row | null>(null)
const menuTree = ref<InstanceType<typeof ElTreeV2>>()
const expandedNodes = ref<Set<string>>(new Set())
let treeVersion = 0
let referenceVersion = 0
function expandNode(row: Row) {
  expandedNodes.value.add(row.id)
}
function collapseNode(row: Row) {
  expandedNodes.value.delete(row.id)
}
const effectiveFilters = computed<FieldFilter[]>(() => [
  ...filters.value.filter((filter) => !columnFilters.value[filter.field]?.length),
  ...Object.values(columnFilters.value).flat(),
  ...(isMenu.value
    ? [
        {
          field: 'parentId',
          operator: selectedNode.value ? 'eq' : 'isNull',
          values: selectedNode.value ? [selectedNode.value.id] : [],
        },
      ]
    : []),
])
const isMenu = computed(() => module.value?.resource === 'menus')
const total = ref(0)
const loading = ref(false)
const loadError = ref('')
const busy = ref('')
const editVisible = ref(false)
const editRecord = ref<Row | null>(null)
const detailVisible = ref(false)
const detailRecord = ref<Row | null>(null)
const assignmentVisible = ref(false)
const assignment = ref<Assignment | null>(null)
const assignmentRecord = ref<Row | null>(null)
const passwordVisible = ref(false)
const passwordRecord = ref<Row | null>(null)
const referenceNames = ref<Record<string, string>>({})
let abort: AbortController | null = null
const can = (action: string) => !!module.value && auth.can(`${module.value.resource}:${action}`)
const assignments = computed(
  () => module.value?.assignments?.filter((item) => auth.can(item.permission)) || [],
)
const hasActions = computed(
  () =>
    !!module.value &&
    (module.value.readonly ||
      can('read') ||
      can('update') ||
      can('delete') ||
      assignments.value.length ||
      auth.can('users:reset-password')),
)
const actionWidth = computed(() =>
  module.value?.readonly
    ? 90
    : Math.min(
        510,
        80 +
          (can('update') ? 55 : 0) +
          (can('delete') ? 55 : 0) +
          (isMenu.value && can('create') ? 90 : 0) +
          assignments.value.length * 95 +
          (module.value?.resource === 'users' && auth.can('users:reset-password') ? 90 : 0),
      ),
)
const pageSizes = computed(() =>
  Array.from(
    new Set(
      [20, 50, 100, 200, 1000, 10000, auth.settings?.maxPageSize || 20].filter(
        (n) => n <= (auth.settings?.maxPageSize || 20),
      ),
    ),
  ).sort((a, b) => a - b),
)
function formatDate(value: unknown) {
  if (!value) return '—'
  const date = new Date(String(value))
  return Number.isNaN(date.getTime())
    ? String(value)
    : date.toLocaleString(language.value, { hour12: false })
}
function format(value: unknown, column: Column) {
  if (value === null || value === undefined || value === '') return '—'
  if (column.format === 'date') return formatDate(value)
  if (column.format === 'kind')
    return (
      (
        { api: t('接口'), menu: t('菜单'), button: t('按钮'), directory: t('目录') } as Record<
          string,
          string
        >
      )[String(value)] || String(value)
    )
  if (column.format === 'bytes') {
    const bytes = Number(value)
    return bytes >= 1073741824
      ? `${(bytes / 1073741824).toFixed(2)} GiB`
      : `${(bytes / 1048576).toFixed(2)} MiB`
  }
  if (column.format === 'duration') return `${value} ms`
  if (column.format === 'organization' || column.format === 'position')
    return referenceNames.value[String(value)] || String(value)
  return String(value)
}
// 仅渲染可见行，分页选择较大时也能保持界面流畅。
const tableColumns = computed<TableColumn[]>(() => {
  if (!module.value) return []
  const columns: TableColumn[] = module.value.columns.map((column) => ({
    key: column.key,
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
                    () => h(TableFilterIcon, { opened: openedColumnFilters.value[column.key] }),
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
            column.key === 'isSuccess'
              ? row[column.key]
                ? t('成功')
                : t('失败')
              : row[column.key]
                ? t('启用')
                : t('停用'),
          ],
        )
      if (column.key === 'displayName')
        return h('span', { class: 'table-user' }, [
          h('span', { class: 'mini-avatar' }, String(row.displayName || '?').slice(0, 1)),
          h('span', String(row.displayName || '—')),
        ])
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
      title: t('操作'),
      width: actionWidth.value,
      fixed: TableV2FixedDir.RIGHT,
      cellRenderer: ({ rowData }) => {
        const row = rowData as Row
        const button = (label: string, action: () => unknown, danger = false) =>
          h(
            ElButton,
            {
              link: true,
              type: danger ? 'danger' : 'primary',
              disabled: !!busy.value,
              onClick: action,
            },
            () => [
              h(AppIcon, {
                name: danger
                  ? 'delete'
                  : label.includes('编辑')
                    ? 'edit'
                    : label.includes('密码')
                      ? 'key'
                      : label.includes('添加')
                        ? 'plus'
                        : label.includes('详情')
                          ? 'search'
                          : 'settings',
                size: 15,
              }),
              t(label),
            ],
          )
        return h('div', { class: 'row-actions' }, [
          button(t('详情'), () => detail(row)),
          ...(!module.value!.readonly && can('update') ? [button(t('编辑'), () => edit(row))] : []),
          ...assignments.value.map((option) => button(option.label, () => assign(row, option))),
          ...(module.value!.resource === 'users' && auth.can('users:reset-password')
            ? [button(t('重置密码'), () => resetPassword(row))]
            : []),
          ...(isMenu.value && row.kind !== 'button' && can('create')
            ? [button(t('添加子级'), () => createChild(row))]
            : []),
          ...(!module.value!.readonly && can('delete')
            ? [button(t('删除'), () => remove(row), true)]
            : []),
        ])
      },
    })
  return columns
})
async function load() {
  if (!module.value) return
  abort?.abort()
  const current = new AbortController()
  abort = current
  loading.value = true
  loadError.value = ''
  try {
    const response = await adminApi.page(
      module.value.resource,
      { page: page.value, pageSize: pageSize.value, filters: effectiveFilters.value },
      current.signal,
    )
    if (current.signal.aborted || abort !== current) return
    rows.value = response.items
    selectedIds.value = new Set()
    total.value = response.total
    if (!rows.value.length && total.value > 0 && page.value > 1) {
      page.value = Math.ceil(total.value / pageSize.value)
      await load()
    }
  } catch (cause) {
    if (!current.signal.aborted) {
      rows.value = []
      loadError.value = cause instanceof Error ? cause.message : t('数据读取失败')
    }
  } finally {
    if (abort === current) loading.value = false
  }
}
async function loadReferenceNames() {
  const version = ++referenceVersion
  const resourceName = module.value?.resource
  const names: Record<string, string> = {}
  if (resourceName !== 'users' && resourceName !== 'organizations') return
  for (const resource of ['organizations', 'positions']) {
    if (!auth.can(`${resource}:read`)) continue
    try {
      const response = await adminApi.page(resource, {
        page: 1,
        pageSize: Math.min(1000, auth.settings!.maxPageSize),
      })
      if (module.value?.resource !== resourceName || version !== referenceVersion) return
      for (const row of response.items) names[row.id] = String(row.name || row.id)
    } catch {
      /* 显示原始 ID，不阻止主列表 */
    }
  }
  if (module.value?.resource === resourceName && version === referenceVersion)
    referenceNames.value = names
}
function search(value?: FieldFilter[]) {
  if (Array.isArray(value)) {
    filters.value = value
    columnFilters.value = {}
  }
  page.value = 1
  void load()
}
async function run(key: string, action: () => Promise<void>) {
  if (busy.value) return
  busy.value = key
  try {
    await action()
  } catch (cause) {
    if (cause !== 'cancel' && cause !== 'close')
      ElMessage.error(cause instanceof Error ? cause.message : t('操作失败'))
  } finally {
    busy.value = ''
  }
}
function create() {
  defaults.value = isMenu.value
    ? {
        parentId: selectedNode.value?.id || null,
        organizationId: selectedNode.value?.organizationId || auth.profile?.organizationId,
      }
    : {}
  editRecord.value = null
  editVisible.value = true
}
function createChild(row: Row) {
  defaults.value = { parentId: row.id, organizationId: row.organizationId }
  editRecord.value = null
  editVisible.value = true
}
function createSibling() {
  defaults.value = {
    parentId: selectedNode.value?.parentId || null,
    organizationId: selectedNode.value?.organizationId || auth.profile?.organizationId,
  }
  editRecord.value = null
  editVisible.value = true
}
function selectNode(row: Row | null) {
  selectedNode.value = row
  page.value = 1
  void load()
}
async function loadTree() {
  if (!isMenu.value) return
  const version = ++treeVersion
  const response = await adminApi.page('menus', { page: 1, pageSize: auth.settings!.maxTreeNodes })
  if (version !== treeVersion || !isMenu.value) return
  if (response.total > auth.settings!.maxTreeNodes)
    throw new Error(t('菜单树超过配置上限，请提高 Framework:MaxTreeNodes'))
  // 数据替换后恢复选中节点及展开路径 选中节点删除时回退最近有效上级
  const previous = new Map(menuRows.value.map((row) => [row.id, row]))
  const available = new Map(response.items.map((row) => [row.id, row]))
  let selected = selectedNode.value
  const visited = new Set<string>()
  while (selected && !available.has(selected.id) && !visited.has(selected.id)) {
    visited.add(selected.id)
    selected = previous.get(String(selected.parentId || '')) || null
  }
  selectedNode.value = selected ? available.get(selected.id) || null : null
  expandedNodes.value = new Set([...expandedNodes.value].filter((id) => available.has(id)))
  let ancestor = selectedNode.value
  visited.clear()
  while (ancestor?.parentId && !visited.has(ancestor.id)) {
    visited.add(ancestor.id)
    expandedNodes.value.add(String(ancestor.parentId))
    ancestor = available.get(String(ancestor.parentId)) || null
  }
  menuRows.value = response.items
  await nextTick()
  if (version !== treeVersion) return
  menuTree.value?.setExpandedKeys([...expandedNodes.value])
  if (selectedNode.value) menuTree.value?.setCurrentKey(selectedNode.value.id)
}
function fittedColumns(width: number): TableColumn[] {
  const columns = tableColumns.value
  const extra = Math.max(0, width - columns.reduce((sum, column) => sum + column.width, 0))
  const count =
    columns.filter((column) => !['actions', 'selection', 'index'].includes(String(column.key)))
      .length || 1
  const fittedWidths = Object.fromEntries(
    columns.map((column) => [
      String(column.key),
      columnWidths.value[String(column.key)] ??
        column.width +
          (Object.keys(columnWidths.value).length ||
          ['actions', 'selection', 'index'].includes(String(column.key))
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
async function edit(row: Row) {
  defaults.value = {}
  await run(`edit:${row.id}`, async () => {
    editRecord.value = await adminApi.get(module.value!.resource, row.id)
    editVisible.value = true
  })
}
async function detail(row: Row) {
  await run(`detail:${row.id}`, async () => {
    detailRecord.value = module.value!.readonly
      ? row
      : await adminApi.get(module.value!.resource, row.id)
    detailVisible.value = true
  })
}
async function remove(row: Row) {
  await run(`delete:${row.id}`, async () => {
    await ElMessageBox.confirm(
      t('确定删除“{0}”吗？', [row.name || row.displayName || row.userName || row.id]),
      t('删除确认'),
      {
        confirmButtonText: t('删除'),
        cancelButtonText: t('取消'),
        type: 'warning',
        confirmButtonClass: 'el-button--danger',
      },
    )
    await adminApi.remove(module.value!.resource, row.id)
    ElMessage.success(t('已删除'))
    await saved()
  })
}
function assign(row: Row, option: Assignment) {
  assignmentRecord.value = row
  assignment.value = option
  assignmentVisible.value = true
}
function resetPassword(row: Row) {
  passwordRecord.value = row
  passwordVisible.value = true
}
async function saved() {
  await loadTree()
  await load()
  await loadReferenceNames()
  await auth.loadProfile().catch(() => {})
}
const detailEntries = computed(() => {
  if (!detailRecord.value || !module.value) return []
  const labels = new Map(
    [...module.value.columns, ...module.value.fields, ...fields.value].map((item) => [
      item.key,
      item.label,
    ]),
  )
  for (const [key, label] of Object.entries({
    id: t('主键 ID'),
    parentId: t('上级 ID'),
    organizationId: t('所属组织 ID'),
    createdAt: t('创建时间'),
    updatedAt: t('最后修改时间'),
    updateByUserId: t('最后修改用户 ID'),
    userId: t('用户 ID'),
    traceId: t('链路标识'),
    isSuccess: t('操作结果'),
    clientIp: t('客户端地址'),
  }))
    if (!labels.has(key)) labels.set(key, label)
  return (
    Object.entries(detailRecord.value)
      // 详情只展示业务信息 隐藏主键 组织编码和内部关联标识 保留审计链路
      .filter(
        ([key]) =>
          !['password', 'isDeleted', 'details', 'id', 'organizationCode'].includes(key) &&
          (!key.endsWith('Id') || key === 'traceId'),
      )
      .map(([key, value]) => ({
        key,
        label: labels.get(key) || key,
        multiline: isMultiline({
          key,
          label: labels.get(key) || key,
          type: module.value?.fields.find((field) => field.key === key)?.type,
        }),
        value: key.endsWith('At')
          ? formatDate(value)
          : typeof value === 'boolean'
            ? value
              ? t('是')
              : t('否')
            : (value ?? '—'),
      }))
  )
})
watch(
  () => route.params.resource,
  () => {
    page.value = 1
    filters.value = []
    columnFilters.value = {}
    selectedIds.value = new Set()
    fields.value = []
    referenceVersion++
    referenceNames.value = {}
    selectedNode.value = null
    treeVersion++
    expandedNodes.value = new Set()
    menuRows.value = []
    importVisible.value = false
    rows.value = []
    total.value = 0
    editVisible.value = false
    assignmentVisible.value = false
    detailVisible.value = false
    passwordVisible.value = false
    pageSize.value = Math.min(20, auth.settings?.maxPageSize || 20)
    const resource = module.value?.resource
    if (resource)
      void adminApi
        .fields(resource)
        .then((result) => {
          if (module.value?.resource === resource) fields.value = result
        })
        .catch((cause) => {
          loadError.value = String(cause)
        })
    void load()
    void loadTree().catch((cause) => {
      loadError.value = String(cause)
    })
    void loadReferenceNames()
  },
  { immediate: true },
)
onBeforeUnmount(() => abort?.abort())
</script>
<template>
  <section v-if="module" class="resource-page">
    <FieldQuery
      :fields="queryFields"
      :available-fields="availableQueryFields"
      :preference-key="queryPreferenceKey"
      @search="search"
      ><template #after-query>
        <el-button v-if="!module.readonly && can('create')" type="primary" @click="create"
          ><AppIcon name="plus" :size="17" />{{ t(isMenu ? '添加子级' : '新增') }}</el-button
        >
        <el-button
          v-if="isMenu && selectedNode && can('create')"
          type="primary"
          plain
          @click="createSibling"
          ><AppIcon name="plus" :size="16" />{{ t('添加同级') }}</el-button
        >
      </template>
      <template #actions>
        <el-button
          type="info"
          class="icon-button"
          :aria-label="t('刷新列表')"
          :loading="loading"
          @click="saved"
          ><AppIcon name="refresh" :size="17"
        /></el-button>
        <el-button
          v-if="!module.readonly && module.importable !== false && can('import')"
          type="warning"
          :loading="busy === 'import'"
          :disabled="!!busy && busy !== 'import'"
          @click="importVisible = true"
          ><AppIcon name="upload" :size="16" />{{ t('导入') }}</el-button
        >
        <el-button
          v-if="!module.readonly && can('export')"
          type="success"
          :loading="busy === 'export'"
          :disabled="!!busy && busy !== 'export'"
          @click="
            run('export', () => adminApi.export(module!.resource, module!.title, effectiveFilters))
          "
          ><AppIcon name="download" :size="16" />{{ t('导出') }}</el-button
        >
      </template>
      ></FieldQuery
    >
    <div class="resource-body" :class="{ 'with-tree': isMenu }">
      <aside
        v-if="isMenu"
        class="menu-tree-panel content-card"
        :style="{ '--tree-width': `${treeWidth}px` }"
      >
        <WidthHandle
          storage-key="frame.menu.tree.width"
          :initial="230"
          :minimum="180"
          :maximum="600"
          label="拖动调整菜单层级宽度"
          @change="treeWidth = $event"
        />
        <div class="tree-panel-heading">
          {{ t('菜单层级')
          }}<el-button type="primary" link @click="selectNode(null)"
            >{{ t('根节点') }}</el-button>
        </div>
        <el-tree-v2
          ref="menuTree"
          :data="treeNodes"
          :props="{ value: 'id', label: 'label', children: 'children' }"
          :height="520"
          highlight-current
          :current-node-key="selectedNode?.id"
          @node-click="selectNode($event as Row)"
          @node-expand="expandNode($event as Row)"
          @node-collapse="collapseNode($event as Row)"
        />
      </aside>
      <div class="content-card resource-table-card">
        <div v-if="isMenu" class="table-toolbar">
          <span class="table-context">{{
            t(isMenu ? t('{0} / 下级菜单', [selectedNode?.name || t('根节点')]) : '')
          }}</span>
        </div>
        <el-alert
          v-if="loadError"
          :title="t(loadError)"
          type="error"
          show-icon
          :closable="false"
          class="table-alert"
          ><template #default
            ><el-button type="warning" link @click="load"
              ><AppIcon name="refresh" :size="16" />{{ t('重新加载') }}</el-button
            ></template
          ></el-alert
        >
        <div v-loading="loading" class="virtual-table">
          <el-auto-resizer
            ><template #default="{ width, height }">
              <el-table-v2
                :columns="fittedColumns(width)"
                :data="rows"
                :width="width"
                :height="height"
                :row-height="58"
                :header-height="48"
                row-key="id"
                :row-event-handlers="{
                  onDblclick: ({ rowData, event }) => {
                    if (
                      module?.detail &&
                      can('read') &&
                      !(event.target as HTMLElement).closest('button, input, .el-checkbox')
                    )
                      void detail(rowData as Row)
                  },
                }"
                fixed
              >
                <template #empty
                  ><el-empty
                    :description="
                      t(loadError ? t('数据暂不可用') : t('暂无数据，试试新增或调整查询条件'))
                    "
                    :image-size="75"
                /></template>
              </el-table-v2> </template
          ></el-auto-resizer>
        </div>
        <div class="table-footer">
          <span>{{
            t('共 {0} 条记录 · 已选 {1} 条', [total.toLocaleString(), selectedIds.size])
          }}</span
          ><el-pagination
            v-model:current-page="page"
            v-model:page-size="pageSize"
            :page-sizes="pageSizes"
            :total="total"
            layout="sizes, prev, pager, next, jumper"
            @size-change="() => search()"
            @current-change="load"
          />
        </div>
      </div>
    </div>
    <ImportDialog v-model="importVisible" :module="module" @saved="saved" />
    <EntityDialog
      v-model="editVisible"
      :module="module"
      :record="editRecord"
      :defaults="defaults"
      @saved="saved"
    />
    <AssignmentDialog
      v-model="assignmentVisible"
      :module="module"
      :record="assignmentRecord"
      :assignment="assignment"
      @saved="saved"
    />
    <PasswordDialog
      v-model="passwordVisible"
      :user-id="passwordRecord?.id"
      :user-name="String(passwordRecord?.displayName || '')"
      @saved="saved"
    />
    <el-dialog
      v-model="detailVisible"
      :title="t(t('{0}详情', [module.title.replace('管理', '')]))"
      :width="module.detail ? 'min(1200px, 95vw)' : 'min(900px, 95vw)'"
      destroy-on-close
      ><el-descriptions :column="detailEntries.length > 4 ? 2 : 1" border class="entity-details"
        ><el-descriptions-item
          v-for="entry in detailEntries"
          :key="entry.key"
          :label="t(entry.label)"
          :span="entry.multiline && detailEntries.length > 4 ? 2 : 1"
          ><span class="detail-value">{{ t(entry.value) }}</span></el-descriptions-item
        ></el-descriptions
      >
      <DetailTable
        v-if="module.detail && detailVisible && detailRecord"
        :key="detailRecord.id"
        :resource="module.resource"
        :master-id="detailRecord.id"
        :config="module.detail"
      />
    </el-dialog>
  </section>
</template>
