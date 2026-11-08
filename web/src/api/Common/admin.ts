import { resourceApiPath } from '@/api/Common/resource-path'
// 通用接口请求封装及前后端数据类型
import { t } from '@/i18n'
import { download, request, revokeCurrentSession, type TokenPair } from '@/api/Common/client'

// 内置字典类型编码 与后端持久化映射保持一致
export const dictionaryTypes = { notificationCategory: 'notification_category' } as const

// 雪花标识始终用字符串 不在前端转成 Number
export type Id = string
export type Row = Record<string, unknown> & { id: Id }
export interface UserInfo extends Row {
  userName: string
  displayName: string
  organizationId: Id | null
}
export interface MenuInfo extends Row {
  name: string
  code: string
  parentId: Id | null
  path: string
  permissionCode: string
  kind: 'directory' | 'menu' | 'button'
  sort: number
}
export interface Profile {
  allowAppOrganizationSelection?: boolean
  requiresCredentials?: boolean
  organizations: import('@/api/Common/management-context').OrganizationOption[]
  managementResources?: string[]
  user: Pick<UserInfo, 'id' | 'userName' | 'displayName'>
  permissions: string[]
  menus: Pick<MenuInfo, 'id' | 'name' | 'code' | 'parentId' | 'path' | 'sort'>[]
  organizationId: Id | null
  isAdministrator: boolean
}
export interface Page<T = Row> {
  items: T[]
  total: number
  page: number
  pageSize: number
}
export interface Query {
  page: number
  pageSize: number
  filters?: FieldFilter[]
}

export interface RegistrationSettings {
  demoRegistrationEnabled: boolean
  organizationApplicationsEnabled: boolean
  userNameMaxLength: number
  nameMaxLength: number
  codeMaxLength: number
  enabled: boolean
  timeoutSeconds: number
  passwordMinLength: number
  passwordMaxLength: number
}
export interface PersonalProfile {
  emailChallengeId?: string
  emailCode?: string
  phoneChallengeId?: string
  phoneCode?: string
  displayName: string
  phone: string
  email: string
  gender: '' | 'male' | 'female'
  avatarData: string
}
export const authApi = {
  personalProfile: () => request<PersonalProfile>('/auth/profile'),
  saveProfile: (body: PersonalProfile) => request('/auth/profile', { method: 'PUT', body }),
  registrationSettings: () =>
    request<RegistrationSettings>('/auth/registration-settings', { public: true }),
  organizations: (userName: string, password: string) => request<Row[]>('/auth/login-organizations', { public: true, method: 'POST', body: { userName, password, clientType: 'web' } }),
  settings: () => request<FrameworkSettings>('/auth/settings'),
  login: (userName: string, password: string, organizationId: Id) =>
    request<TokenPair>('/auth/login', {
      method: 'POST',
      body: { userName, password, organizationId },
      public: true,
    }),
  profile: () => request<Profile>('/auth/me'),
  logout: () => revokeCurrentSession(),
  password: (currentPassword: string, password: string) =>
    request('/auth/password', { method: 'PUT', body: { currentPassword, password } }),
}

export interface FieldDefinition {
  key: string
  label: string
  type: 'text' | 'date' | 'number' | 'boolean'
  searchable: boolean
  importable: boolean
  dorp?: string
  choices?: { label: string; value: string }[]
}
export interface FieldFilter {
  field: string
  operator: string
  values: string[]
}
export interface FrameworkSettings {
  maxPageSize: number
  maxImportRows: number
  maxExportRows: number
  maxUploadBytes: number
  maxTreeNodes: number
  maxFilterValues: number
  maxFilterLength: number
  importTimeoutSeconds: number
  passwordMinLength: number
  passwordMaxLength: number
  dashboardDays: number
  maxFilterCount: number
}
export interface ImportPreview {
  columns: { column: string; label: string; targetFields: string[] }[]
  fields: FieldDefinition[]
  maxRows: number
}
export interface ImportMapping {
  sourceColumn: string
  targetField: string
}
export interface DashboardClientDay {
  date: string
  requests: number | string
  failures: number | string
  receivedBytes: number | string
  sentBytes: number | string
  successes: number
  loginFailures: number
}
export interface DashboardClient {
  clientType: 'web' | 'mini-program'
  sessions: number
  requests: number | string
  failures: number | string
  receivedBytes: number | string
  sentBytes: number | string
  successes: number
  loginFailures: number
  trend: DashboardClientDay[]
}
export interface DashboardData {
  users: number
  roles: number
  organizations: number
  requests: string
  clients: DashboardClient[]
  unclassifiedRequests: number | string
  unclassifiedLogins: number
}
export interface SystemSnapshot {
  cpuPercent: number | null
  memoryTotalBytes: string | null
  memoryAvailableBytes: string | null
  networkBitsPerSecond: number | null
  networkCapacityBitsPerSecond: string | null
  diskName: string
  diskTotalBytes: string | null
  diskFreeBytes: string | null
  processMemoryBytes: string
  managedHeapBytes?: string
  processThreadCount?: number
  threadPoolThreadCount?: number
  threadPoolMaxThreads?: number
  pendingWorkItems?: string
  processorCount?: number
  uptimeSeconds: string
  startedAt: string
  sampledAt: string
  catalogAvailable: boolean
  tenantAvailable: boolean
  status: 'running' | 'degraded'
}
export const adminApi = {
  system: () => request<SystemSnapshot>('/dashboard/system'),
  systemNetwork: () => request<Pick<SystemSnapshot, 'networkBitsPerSecond' | 'networkCapacityBitsPerSecond'>>('/dashboard/system/network'),
  fields: (resource: string) => request<FieldDefinition[]>(`/${resourceApiPath(resource)}/fields`),
  detailFields: (resource: string) => request<FieldDefinition[]>(`/${resourceApiPath(resource)}/details/fields`),
  detailPage(resource: string, id: Id, query: Query, signal?: AbortSignal) {
    const search = new URLSearchParams({
      page: String(query.page),
      pageSize: String(query.pageSize),
    })
    if (query.filters?.length) search.set('filters', JSON.stringify(query.filters))
    return request<Page>(`/${resourceApiPath(resource)}/${id}/details?${search}`, { signal })
  },
  dashboard: () => request<DashboardData>('/dashboard'),
  options: (resource: string, id: Id, kind: string) =>
    request<Row[]>(`/${resourceApiPath(resource)}/${id}/${kind}/options`),
  preview(resource: string, file: File, timeout: number) {
    const body = new FormData()
    body.append('file', file)
    return request<ImportPreview>(`/${resourceApiPath(resource)}/import-preview`, { method: 'POST', body, timeout })
  },
  page(resource: string, query: Query, signal?: AbortSignal) {
    const search = new URLSearchParams({
      page: String(query.page),
      pageSize: String(query.pageSize),
    })
    if (query.filters?.length) search.set('filters', JSON.stringify(query.filters))
    return request<Page>(`/${resourceApiPath(resource)}?${search}`, { signal })
  },
  get: (resource: string, id: Id) => request<Row>(`/${resourceApiPath(resource)}/${id}`),
  create: (resource: string, body: Record<string, unknown>) =>
    request<Row>(`/${resourceApiPath(resource)}`, { method: 'POST', body }),
  update: (resource: string, id: Id, body: Record<string, unknown>) =>
    request<Row>(`/${resourceApiPath(resource)}/${id}`, { method: 'PUT', body }),
  remove: (resource: string, id: Id) => request(`/${resourceApiPath(resource)}/${id}`, { method: 'DELETE' }),
  resetPassword: (id: Id, password: string) =>
    request(`/users/${id}/password`, { method: 'PUT', body: { password } }),
  relations: (resource: string, id: Id, kind: string) =>
    request<Id[]>(`/${resourceApiPath(resource)}/${id}/${kind}`),
  assign: (resource: string, id: Id, kind: string, ids: Id[]) =>
    request(`/${resourceApiPath(resource)}/${id}/${kind}`, { method: 'PUT', body: { ids } }),
  export: (resource: string, name: string, filters: FieldFilter[] = []) =>
    download(
      `/${resourceApiPath(resource)}/export?${new URLSearchParams({ filters: JSON.stringify(filters) })}`,
      `${t(name)}.xlsx`,
    ),
  template: (resource: string, name: string) =>
    download(`/${resourceApiPath(resource)}/import-template`, t('{0}导入模板.xlsx', [t(name)])),
  import(resource: string, file: File, mapping: ImportMapping[], timeout: number) {
    const body = new FormData()
    body.append('file', file)
    body.append('mapping', JSON.stringify(mapping))
    return request<number>(`/${resourceApiPath(resource)}/import`, { method: 'POST', body, timeout })
  },
}
