// 通用资源列表状态 筛选 分页 列渲染及 CRUD 交互 不包含具体业务分支

import { language, t } from '@/i18n'

import { computed, onBeforeUnmount, ref } from 'vue'

import { ElMessage, ElMessageBox } from 'element-plus'
import { useResourceColumns } from '@/components/Common/Resource/useResourceColumns'
import { adminApi, type Row, type FieldDefinition, type FieldFilter } from '@/api/Common/admin'
import type { Module, Column } from '@/components/Common/Resource/resource'
import { useAuthStore } from '@/stores/auth'
import { rowOrganizations } from '@/api/Common/management-context'

import { isMultiline } from '@/components/Common/Resource/resource'
import {
  selectQueryFields,
  selectableQueryFields,
  configureQueryFields,
} from '@/components/Common/Resource/resource'
import { useColumnWidths } from '@/components/Common/table'

export interface ResourceRequests {
  page: (
    query: Parameters<typeof adminApi.page>[1],
    signal?: AbortSignal,
  ) => ReturnType<typeof adminApi.page>
  fields: () => ReturnType<typeof adminApi.fields>
  get: (id: string) => ReturnType<typeof adminApi.get>
  remove: (id: string) => ReturnType<typeof adminApi.remove>
  save: (record: Row | null, body: Record<string, unknown>) => Promise<unknown>
  export: (filters: FieldFilter[]) => Promise<void>
}
export interface ResourceOptions {
  refreshProfile?: boolean
  queryPreferenceVersion?: string
  maxPageSize?: number
  appendPages?: boolean
  initialFilters?: () => FieldFilter[]
  detailFromServer?: boolean
  initialize?: () => Promise<void>
  can?: (action: string) => boolean
  canRow?: (action: string, row: Row) => boolean
  organizationScope?: boolean
  canPermission?: (permission: string) => boolean
  format?: (value: unknown, column: Column, names: Record<string, string>) => string | undefined
  requests?: Partial<ResourceRequests>
  filters?: () => FieldFilter[]
  defaults?: () => Record<string, unknown>
  beforeReload?: () => Promise<void>
  referenceNames?: (rows: Row[]) => Promise<Record<string, string>>
  cell?: (row: Row, column: Column) => import('vue').VNode | undefined
  actions?: (row: Row) => import('vue').VNode[]
  actionWidth?: number
}
// 管理资源列表及默认增删改查请求 页面仅覆盖具有业务差异的行为
export function useResourceList(config: Module, options: ResourceOptions = {}) {
  const auth = useAuthStore()
  const module = computed(() => config)
  const requests: ResourceRequests = {
    page: (query, signal) => adminApi.page(config.resource, query, signal),
    fields: () => adminApi.fields(config.resource),
    get: id => adminApi.get(config.resource, id),
    remove: id => adminApi.remove(config.resource, id),
    save: (record, body) => record
      ? adminApi.update(config.resource, record.id, body)
      : adminApi.create(config.resource, body),
    export: filters => adminApi.export(config.resource, config.title, filters),
    ...options.requests,
  }

  const { widths: columnWidths, resize: resizeColumn } = useColumnWidths(
    () => `frame.columns:${auth.profile?.user.id}:${module.value?.resource}`,
  )
  const rows = ref<Row[]>([])
  const page = ref(1)
  const pageSize = ref(Math.min(20, options.maxPageSize || Infinity, auth.settings?.maxPageSize || 20))
  const filters = ref<FieldFilter[]>(options.initialFilters?.() || [])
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
        !(options.canPermission || auth.can)(field.dorp + ':read') &&
        !(options.canPermission || auth.can)(field.dorp + ':dorp')
          ? { ...field, dorp: undefined }
          : field,
      ),
    ),
  )
  const queryPreferenceKey = computed(
    () =>
      `frame.query.fields:${auth.profile?.user.id}:${auth.profile?.organizationId}:${module.value?.resource}${options.queryPreferenceVersion ? `:${options.queryPreferenceVersion}` : ''}`,
  )
  // 更新当前页选中的记录
  function selectRow(id: string, checked: boolean) {
    const next = new Set(selectedIds.value)
    if (checked) next.add(id)
    else next.delete(id)
    selectedIds.value = next
  }
  // 合并表头查询条件并刷新数据
  function filterColumn(key: string, value: FieldFilter[]) {
    columnFilters.value = { ...columnFilters.value, [key]: value }
    page.value = 1
    void load()
  }
  const fields = ref<FieldDefinition[]>([])
  const importVisible = ref(false)
  const defaults = ref<Record<string, unknown>>({})
  const effectiveFilters = computed<FieldFilter[]>(() => [
    ...filters.value.filter((filter) => !columnFilters.value[filter.field]?.length),
    ...Object.values(columnFilters.value).flat(),
    ...(options.filters?.() || []),
  ])
  const total = ref(0)
  const loading = ref(false)
  const loadError = ref('')
  const busy = ref('')
  const editVisible = ref(false)
  const editRecord = ref<Row | null>(null)
  const detailVisible = ref(false)
  const detailRecord = ref<Row | null>(null)
  const referenceNames = ref<Record<string, string>>({})
  let abort: AbortController | null = null
  let active = true
  const can = (action: string) =>
    options.can ? options.can(action) : auth.can(`${config.resource}:${action}`)
  const hasActions = computed(() => true)
  const actionWidth = computed(
    () =>
      (config.readonly ? 90 : 80 + (can('update') ? 55 : 0) + (can('delete') ? 55 : 0)) +
      (options.actionWidth || 0),
  )
  const pageSizes = computed(() =>
    Array.from(
      new Set(
        [20, 50, 100, 200, 1000, 10000, auth.settings?.maxPageSize || 20].filter(
          (n) => n <= Math.min(options.maxPageSize || Infinity, auth.settings?.maxPageSize || 20),
        ),
      ),
    ).sort((a, b) => a - b),
  )
  // 按当前语言格式化日期时间
  function formatDate(value: unknown) {
    if (!value) return '—'
    const date = new Date(String(value))
    return Number.isNaN(date.getTime())
      ? String(value)
      : date.toLocaleString(language.value, { hour12: false })
  }
  // 按列定义格式化展示值
  function format(value: unknown, column: Column) {
    if (value === null || value === undefined || value === '') return '—'
    const custom = options.format?.(value, column, referenceNames.value)
    if (custom !== undefined) return custom
    if (column.format === 'date') return formatDate(value)
    if (column.format === 'status') {
      if (column.activeText || column.inactiveText)
        return t(value ? column.activeText || '是' : column.inactiveText || '否')
      return column.key === 'isSuccess' ? t(value ? '成功' : '失败') : t(value ? '启用' : '停用')
    }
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
    if (['organization', 'position', 'department', 'user'].includes(column.format || ''))
      return referenceNames.value[String(value)] || String(value)
    return String(value)
  }
  // 读取当前功能数据并更新加载状态
  async function load() {
    if(options.appendPages)page.value=1
    await fetchPage(false)
  }
  function loadMore(){
    if(options.appendPages&&!loading.value&&!loadError.value&&rows.value.length<total.value)void fetchPage(true)
  }
  async function fetchPage(append:boolean) {
    const requestedPage=append?page.value+1:page.value
    if (!active) return
    abort?.abort()
    const current = new AbortController()
    abort = current
    // 新查询立即使旧的引用名称请求失效，避免旧名称覆盖当前页。
    referenceVersion++
    loading.value = true
    loadError.value = ''
    try {
      const response = await requests.page(
        { page: requestedPage, pageSize: pageSize.value, filters: effectiveFilters.value },
        current.signal,
      )
      if (current.signal.aborted || abort !== current) return
      rows.value = append ? [...rows.value,...response.items] : response.items
      if(append)page.value=requestedPage
      referenceNames.value = {}
      selectedIds.value = new Set()
      total.value = response.total
      await loadReferenceNames()
      if (!active || current.signal.aborted || abort !== current) return
      if (!rows.value.length && total.value > 0 && page.value > 1) {
        page.value = Math.ceil(total.value / pageSize.value)
        await load()
      }
    } catch (cause) {
      if (active && !current.signal.aborted && abort === current) {
        if(!append)rows.value = []
        loadError.value = cause instanceof Error ? cause.message : t('数据读取失败')
      }
    } finally {
      if (abort === current) loading.value = false
    }
  }
  // 应用查询条件并加载匹配数据
  function search(value?: FieldFilter[]) {
    if (Array.isArray(value)) {
      filters.value = value
      columnFilters.value = {}
    }
    page.value = 1
    void load()
  }
  // 统一控制操作状态和错误提示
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
  // 初始化新增记录并打开编辑窗口
  function create() {
    defaults.value = options.defaults?.() || {}
    editRecord.value = null
    editVisible.value = true
  }
  // 准备所选记录的编辑状态
  async function edit(row: Row) {
    if (row.queryOrganizationId) rowOrganizations.set(row.id, String(row.queryOrganizationId))
    defaults.value = {}
    await run(`edit:${row.id}`, async () => {
      editRecord.value = await requests.get(row.id)
      editVisible.value = true
    })
  }
  // 读取完整记录后展示详情
  async function detail(row: Row) {
    if (row.queryOrganizationId) rowOrganizations.set(row.id, String(row.queryOrganizationId))
    await run(`detail:${row.id}`, async () => {
      detailRecord.value = module.value!.readonly && !options.detailFromServer ? row : await requests.get(row.id)
      detailVisible.value = true
    })
  }
  // 确认删除并刷新当前列表
  async function remove(row: Row) {
    await run(`delete:${row.id}`, async () => {
      await ElMessageBox.confirm(
        t('确定删除“{0}”吗？', [row.name || row.displayName || row.userName || row.id]),
        t('删除确认'),
        {
          confirmButtonText: t('删除'),
          draggable: true,
          cancelButtonText: t('取消'),
          type: 'warning',
          confirmButtonClass: 'el-button--danger',
        },
      )
      await requests.remove(row.id)
      ElMessage.success(t('已删除'))
      await saved()
    })
  }
  let referenceVersion = 0
  // 批量读取当前列表使用的引用名称
  async function loadReferenceNames() {
    const version = ++referenceVersion
    const names = await options.referenceNames?.(rows.value)
    if (active && version === referenceVersion && names) referenceNames.value = names
  }
  // 清空筛选状态并重新加载数据
  async function reset() {
    abort?.abort()
    referenceVersion++
    page.value = 1
    filters.value = options.initialFilters?.() || []
    columnFilters.value = {}
    openedColumnFilters.value = {}
    selectedIds.value = new Set()
    referenceNames.value = {}
    editVisible.value = detailVisible.value = importVisible.value = false
    rows.value = []
    total.value = 0
    fields.value = await requests.fields()
    await reload()
  }
  // 初始化和范围切换只读取列表所需数据，不重复下载完整身份菜单。
  async function reload() {
    await options.beforeReload?.()
    if (!active) return
    await load()
  }
  // 仅账号、授权或组织变更重新下载身份菜单；普通业务保存只刷新自身列表。
  async function saved() {
    await reload()
    if (!active) return
    if (options.refreshProfile ?? ['users', 'roles', 'menus', 'organizations', 'organization-applications'].includes(config.resource))
      await auth.loadProfile(true).catch(() => {})
  }
  const detailEntries = computed(() => {
    if (!detailRecord.value || !module.value) return []
    const labels = new Map(
        [...fields.value, ...module.value.columns, ...module.value.fields].map((item) => [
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
      organizationName: t('所属组织'),
    }))
      if (!labels.has(key)) labels.set(key, label)
    return (
      Object.entries(detailRecord.value)
        // 详情只展示业务信息 隐藏主键 组织编码和内部关联标识 保留审计链路
        .filter(
          ([key]) =>
            !['password', 'isDeleted', 'details', 'id', 'organizationCode', '__rowKey', 'avatarData', 'organizationIds', 'readOnly'].includes(key) &&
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
              : module.value?.columns.some((column) => column.key === key)
                ? format(value, module.value.columns.find((column) => column.key === key)!)
              : typeof value === 'boolean'
              ? value
                ? t('是')
                : t('否')
              : (value ?? '—'),
        }))
    )
  })
  const { fittedColumns } = useResourceColumns({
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
  })
  onBeforeUnmount(() => {
    active = false
    abort?.abort()
  })
  // 初始化当前页面的数据和权限范围
  async function initialize() {
    await options.initialize?.()
    if (!active) return
    fields.value = await requests.fields()
    await reload()
  }
  void initialize().catch((cause) => {
    if (active) loadError.value = String(cause)
  })

  return {
    filters,
    reset,
    requests,
    module,
    rows,
    page,
    pageSize,
    selectedIds,
    queryFields,
    availableQueryFields,
    queryPreferenceKey,
    total,
    loading,
    loadError,
    busy,
    editVisible,
    editRecord,
    detailVisible,
    detailRecord,
    importVisible,
    defaults,
    effectiveFilters,
    pageSizes,
    detailEntries,
    can,
    create,
    search,
    saved,
    load,
    loadMore,
    run,
    fittedColumns,
    detail,
  }
}
