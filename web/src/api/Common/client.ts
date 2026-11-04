import { saveBlob } from '@/components/Common/Files/download'
// HTTP 请求 会话令牌 错误处理及文件下载
import { language, t } from '@/i18n'
import { managementContext, selectedOrganizationIds, organizationOptions, rowOrganizations } from '@/api/Common/management-context'
export interface ApiResponse<T> {
  code: number
  message: string
  data: T
  traceId: string
  messageKey?: string | null
  messageParameters?: unknown[]
}

export interface TokenPair {
  accessToken: string
  refreshToken: string
  expiresAt: string
}

export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly traceId = '',
    public readonly fields?: Record<string, string[]>,
    public readonly messageKey?: string | null,
    public readonly messageParameters: unknown[] = [],
  ) {
    super(message)
    this.name = 'ApiError'
  }
}

const baseUrl = (import.meta.env.VITE_API_BASE_URL || '/api').replace(/\/$/, '')
// 个人及共享空间接口按平台账号或空间授权，不参与组织聚合。
function isPlatformPersonal(path: string) {
  const pathname = new URL(path, 'http://frame.local').pathname
  return pathname === '/personal' || pathname.startsWith('/personal/') || pathname === '/games' || pathname.startsWith('/games/')
}
const sessionKey = 'frame.session'
const runtimeVersions = new Map<string, string>()
let policyVersion = ''
// 检测组织运行资源版本是否变化
function observeRuntimeVersion(response: Response) {
  const scope = response.headers.get('X-Runtime-Organization')
  const revision = response.headers.get('X-Runtime-Version')
  const policy = response.headers.get('X-Security-Policy-Version')
  let changed = false
  if (scope && revision) {
    const previous = runtimeVersions.get(scope)
    changed = previous !== undefined && previous !== revision
    runtimeVersions.set(scope, revision)
  }
  const policyChanged = !!policy && policyVersion !== '' && policyVersion !== policy
  if (policy) { changed ||= policyChanged; policyVersion = policy }
  if (changed) window.dispatchEvent(new CustomEvent('frame:runtime-resources-changed', {detail:{organizationId:policyChanged ? '' : scope || ''}}))
}
let tokens: TokenPair | null = readSession()
let sessionVersion = 0
let refreshing: Promise<void> | null = null

// 每个标签页保存独立会话 避免多个标签页同时消费同一个延长登录有效期
function readSession(): TokenPair | null {
  try {
    const value = JSON.parse(sessionStorage.getItem(sessionKey) || 'null') as TokenPair | null
    return value?.accessToken && value.refreshToken && Number.isFinite(Date.parse(value.expiresAt))
      ? value
      : null
  } catch {
    return null
  }
}

// 捕获当前设备凭据后独立撤销 不刷新令牌也不恢复本机登录状态
export async function revokeCurrentSession(): Promise<void> {
  const credential = tokens?.refreshToken
  if (!credential) return
  const response = await fetch(`${baseUrl}/auth/logout`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Accept-Language': language.value },
    body: JSON.stringify({ refreshToken: credential }),
    signal: AbortSignal.timeout(5000),
  })
  if (!response.ok) throw await responseError(response)
}
// 判断当前是否存在有效的登录凭据
export function hasSession() {
  return tokens !== null
}

// SignalR 每次连接时使用当前令牌 并复用 HTTP 的单次刷新机制
export async function notificationAccessToken() {
  if (!tokens) throw new ApiError(t('请先登录'), 401)
  if (Date.parse(tokens.expiresAt) - Date.now() < 30000) await refreshSession()
  return tokens!.accessToken
}
export const notificationHubUrl = baseUrl.replace(/\/api$/, '') + '/hubs/notifications'

// 更新当前会话并同步持久化
export function setSession(value: TokenPair | null) {
  if (!value) { runtimeVersions.clear(); policyVersion = '' }
  sessionVersion++
  refreshing = null
  persistSession(value)
}

// 保存会话凭据并处理存储不可用情况
function persistSession(value: TokenPair | null) {
  tokens = value
  if (value) sessionStorage.setItem(sessionKey, JSON.stringify(value))
  else sessionStorage.removeItem(sessionKey)
}

// 清理失效会话并通知页面更新
function expireSession() {
  setSession(null)
  window.dispatchEvent(new Event('frame:session-expired'))
}

// 将失败响应转换为统一接口错误
async function responseError(response: Response): Promise<ApiError> {
  const body = (await response.json().catch(() => null)) as ApiResponse<
    Record<string, string[]>
  > | null
  const fallback =
    response.status === 401 ? t('登录已失效，请重新登录') : t('请求失败（{0}）', [response.status])
  const fields = body?.data && typeof body.data === 'object' ? body.data : undefined
  const messages = fields
    ? Object.values(fields)
        .flat()
        .filter((value) => typeof value === 'string')
    : []
  return new ApiError(
    messages.length
      ? messages.join('; ')
      : body?.message || fallback,
    response.status,
    body?.traceId,
    fields,
    body?.messageKey,
    body?.messageParameters,
  )
}

// 刷新只允许一个在途请求 后续请求共享结果 退出后旧刷新结果不能恢复会话
async function refreshSession() {
  if (!refreshing) {
    const version = sessionVersion
    const refreshToken = tokens?.refreshToken
    const operation = (async () => {
      if (!refreshToken) throw new ApiError(t('请先登录'), 401)
      const response = await fetch(`${baseUrl}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'Accept-Language': language.value },
        body: JSON.stringify({ refreshToken }),
        signal: AbortSignal.timeout(30000),
      })
      observeRuntimeVersion(response)
      if (!response.ok) throw await responseError(response)
      const body = (await response.json()) as ApiResponse<TokenPair>
      if (sessionVersion !== version) throw new ApiError(t('登录状态已改变，请重新登录后再试'), 401)
      persistSession(body.data)
    })().catch((error) => {
      if (sessionVersion === version) expireSession()
      throw error
    })
    const pending = operation.finally(() => {
      if (refreshing === pending) refreshing = null
    })
    refreshing = pending
  }
  return refreshing
}

type RequestOptions = Omit<RequestInit, 'body'> & {
  loginOrganization?: boolean
  body?: unknown
  public?: boolean
  timeout?: number
}

// 发送接口请求并在必要时刷新会话
async function send(path: string, options: RequestOptions = {}, retry = true): Promise<Response> {
  const target = managementContext.value
  const headersForTarget = new Headers(options.headers)
  const resource = path.split('/')[1]?.split('?')[0] || ''
  const scoped = resource !== 'auth' && !isPlatformPersonal(path) && path !== '/dashboard/system' && !options.public && !options.loginOrganization
  if (scoped && target?.organizationId && !headersForTarget.has('X-Organization-Id')) {
    const id = path.split('/').find(segment=>/^\d+$/.test(segment))
    const fileOrganization = new URL(path,'http://frame.local').searchParams.get('key')?.split('/')[0]
    const owner = id ? rowOrganizations.get(id) : fileOrganization && selectedOrganizationIds.value.includes(fileOrganization) ? fileOrganization : undefined
    if (selectedOrganizationIds.value.length > 1 && (options.method || 'GET') !== 'GET' && !owner)
      throw new ApiError(t('请先选择一个组织再执行此操作'), 400)
    headersForTarget.set('X-Organization-Id',owner || target.organizationId)
    options = {...options,headers:headersForTarget}
  }
  const version = sessionVersion
  if (!options.public && !tokens) throw new ApiError(t('请先登录'), 401)
  if (!options.public && tokens && Date.parse(tokens.expiresAt) - Date.now() < 5000)
    await refreshSession()
  if (!options.public && version !== sessionVersion)
    throw new ApiError(t('登录状态已改变，请重新登录后再试'), 401)
  const accessToken = tokens?.accessToken
  const headers = new Headers(options.headers)
  headers.set('Accept-Language', language.value)
  if (!options.public && accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  const isForm = options.body instanceof FormData
  if (options.body !== undefined && !isForm) headers.set('Content-Type', 'application/json')
  const timeout = AbortSignal.timeout(options.timeout || 30000)
  const signal = options.signal ? AbortSignal.any([options.signal, timeout]) : timeout
  let response: Response
  try {
    response = await fetch(`${baseUrl}${path}`, {
      method: options.method || 'GET',
      headers,
      signal,
      body:
        options.body === undefined
          ? undefined
          : isForm
            ? (options.body as FormData)
            : JSON.stringify(options.body),
    })
  } catch (error) {
    if (options.signal?.aborted) throw error
    throw new ApiError(
      signal.aborted ? t('请求超时，请稍后重试') : t('网络连接失败，请检查服务是否启动'),
      0,
    )
  }
  if (!options.public && version !== sessionVersion)
    throw new ApiError(t('登录状态已改变，请重新登录后再试'), 401)
  observeRuntimeVersion(response)
  if (response.status === 401 && !options.public) {
    if (retry) {
      // 多个旧令牌请求同时返回 401 时 已经更新的令牌直接重试
      if (tokens?.accessToken === accessToken) await refreshSession()
      if (version !== sessionVersion) throw new ApiError(t('登录状态已改变，请重新登录后再试'), 401)
      return send(path, options, false)
    }
    expireSession()
  }
  if (!response.ok) throw await responseError(response)
  return response
}

// 读取接口响应并解包业务数据
async function readData<T>(path:string, options:RequestOptions):Promise<T> {
  const response=await send(path,options)
  return ((await response.json()) as ApiResponse<T>).data
}
// 统一处理接口认证去重和错误信息
export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const selected=[...selectedOrganizationIds.value]
  const url=new URL(path,'http://frame.local')
  if(selected.length>1 && ['/mail/config','/redis/config'].includes(url.pathname))throw new ApiError(t('配置维护请选择单个组织'),400)
  if(selected.length>1 && !url.pathname.startsWith('/personal/accounting') && !options.loginOrganization && !new Headers(options.headers).has('X-Organization-Id') && ['/dashboard','/dashboard/infrastructure'].includes(url.pathname)){
    const results:Record<string,unknown>[]=[]
    for(let offset=0;offset<selected.length;offset+=4) results.push(...await Promise.all(selected.slice(offset,offset+4).map(id=>{
      const headers=new Headers(options.headers);headers.set('X-Organization-Id',id);return readData<Record<string,unknown>>(path,{...options,headers})
    })))
    const combine=(values:unknown[], key=''):unknown=>{
      const valid=values.filter(value=>value!==null && value!==undefined)
      if(!valid.length)return null
      if(valid.every(value=>typeof value==='number'))return (valid as number[]).reduce((a,b)=>a+b,0)
      if(['requests','failures','successes','users','roles','organizations','sessions','receivedBytes','sentBytes','loginFailures','unclassifiedRequests','unclassifiedLogins'].includes(key) && valid.every(value=>typeof value==='string' && /^\d+$/.test(value)))return valid.reduce<number>((sum,value)=>sum+Number(value),0)
      if(valid.every(value=>typeof value==='boolean'))return valid.every(Boolean)
      if(Array.isArray(valid[0])){
        const rows=valid.flat() as Record<string,unknown>[]
        const dates=new Map<string,Record<string,unknown>[]>()
        for(const row of rows){const date=String(key === 'clients' ? row.clientType : row.date);const bucket=dates.get(date)||[];bucket.push(row);dates.set(date,bucket)}
        return [...dates.values()].map(bucket=>combine(bucket))
      }
      if(typeof valid[0]==='object')return Object.fromEntries([...new Set(valid.flatMap(value=>Object.keys(value as object)))].map(key=>[key,combine(valid.map(value=>(value as Record<string,unknown>)[key]),key)]))
      return valid.every(value=>value===valid[0])?valid[0]:'—'
    }
    const combined=combine(results) as Record<string,unknown>
    if(url.pathname==='/dashboard/infrastructure'){
      combined.updatedAt=new Date().toISOString()
      // 应用缓存是同一个连接，不能按组织累加数据库编号和延迟。
      combined.redis=results.find(result=>result.redis)?.redis??null
    }
    return combined as T
  }
  if (selected.length>1 && !isPlatformPersonal(path) && !options.loginOrganization && (options.method || 'GET')==='GET' && url.searchParams.has('page') && !new Headers(options.headers).has('X-Organization-Id')) {
    const page=Number(url.searchParams.get('page') || 1), size=Number(url.searchParams.get('pageSize') || 20), needed=page*size
    if(!Number.isSafeInteger(page) || !Number.isSafeInteger(size) || !Number.isSafeInteger(needed) || page<1 || size<1)throw new ApiError(t('分页参数无效'),400)
    const merged:Record<string,unknown>[]=[]
    let total=0
    for(let offset=0;offset<selected.length;offset+=4) await Promise.all(selected.slice(offset,offset+4).map(async organizationId=>{
      let loaded=0, localPage=1, localTotal=0
      do {
        const query=new URLSearchParams(url.searchParams)
        query.set('page',String(localPage++));query.set('pageSize',String(Math.min(size,100)))
        const headers=new Headers(options.headers);headers.set('X-Organization-Id',organizationId)
        const result=await readData<{items:Record<string,unknown>[];total:number;pageSize:number}>(url.pathname+'?'+query,{...options,headers})
        localTotal=Number(result.total)
        if(loaded===0)total+=localTotal
        for(const row of result.items){
          const id=String(row.id);rowOrganizations.set(id,organizationId)
          if(row.messageId)rowOrganizations.set(String(row.messageId),organizationId)
          if(row.jobId)rowOrganizations.set(String(row.jobId),organizationId)
          merged.push({...row,__rowKey:organizationId+':'+id,queryOrganizationId:organizationId,organizationName:organizationOptions.value.find(item=>item.id===organizationId)?.name || organizationId})
        }
        loaded+=result.items.length
        if(!result.items.length)break
      } while(loaded<Math.min(needed,localTotal))
    }))
    const descendingId=['mail','job-maintenance','redis'].includes(url.pathname.split('/')[1] || '')
    merged.sort((a,b)=>String(b.createdAt || '').localeCompare(String(a.createdAt || '')) || (descendingId?-1:1)*String(a.id).localeCompare(String(b.id)))
    return {items:merged.slice((page-1)*size,needed),total,page,pageSize:size} as T
  }
  const result=await readData<T>(path,options)
  const items=(result as {items?:Record<string,unknown>[]}|null)?.items
  if(items)for(const row of items){row.__rowKey=(isPlatformPersonal(path) ? 'personal' : selected[0] || '')+':'+String(row.id);if(selected[0] && !isPlatformPersonal(path)){rowOrganizations.set(String(row.id),selected[0]);if(row.messageId)rowOrganizations.set(String(row.messageId),selected[0]);if(row.jobId)rowOrganizations.set(String(row.jobId),selected[0])}}
  return result
}
// 下载保留后端文件名 统一处理认证和 JSON 错误响应
export async function authenticatedBlob(path: string, options: RequestOptions = {}) {
  const response = await send(path, { ...options, timeout: options.timeout || 60000 })
  return response.blob()
}

// 下载保留后端文件名 统一处理认证和 JSON 错误响应
export async function download(path: string, fallbackName: string) {
  if(selectedOrganizationIds.value.length>1 && !isPlatformPersonal(path) && path.split('?')[0]?.endsWith('/export'))throw new ApiError(t('请先选择一个组织再执行此操作'),400)
  const response = await send(path, { timeout: 60000 })
  const disposition = response.headers.get('Content-Disposition') || ''
  const encoded = disposition.match(/filename\*=UTF-8''([^;]+)/i)?.[1]
  const plain = disposition.match(/filename="?([^";]+)"?/i)?.[1]
  let filename = plain || fallbackName
  try {
    if (encoded) filename = decodeURIComponent(encoded)
  } catch {
    /* 使用默认文件名 */
  }
  saveBlob(await response.blob(), filename)
}
