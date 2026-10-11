import { t } from '@/i18n'
export interface ApiResponse<T> {
  code: number
  message: string
  data: T
  traceId: string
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
  ) {
    super(message)
    this.name = 'ApiError'
  }
}

const baseUrl = (import.meta.env.VITE_API_BASE_URL || '/api').replace(/\/$/, '')
const sessionKey = 'frame.session'
let tokens: TokenPair | null = readSession()
let sessionVersion = 0
let refreshing: Promise<void> | null = null

/** 每个标签页保存独立会话，避免多个标签页同时消费同一个刷新令牌。 */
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

export function hasSession() {
  return tokens !== null
}

export function setSession(value: TokenPair | null) {
  sessionVersion++
  refreshing = null
  persistSession(value)
}

function persistSession(value: TokenPair | null) {
  tokens = value
  if (value) sessionStorage.setItem(sessionKey, JSON.stringify(value))
  else sessionStorage.removeItem(sessionKey)
}

function expireSession() {
  setSession(null)
  window.dispatchEvent(new Event('frame:session-expired'))
}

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
      ? messages.map((message) => t(message)).join('; ')
      : t(body?.message || fallback),
    response.status,
    body?.traceId,
    fields,
  )
}

/** 刷新只允许一个在途请求，后续请求共享结果；退出后旧刷新结果不能恢复会话。 */
async function refreshSession() {
  if (!refreshing) {
    const version = sessionVersion
    const refreshToken = tokens?.refreshToken
    const operation = (async () => {
      if (!refreshToken) throw new ApiError(t('请先登录'), 401)
      const response = await fetch(`${baseUrl}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
        signal: AbortSignal.timeout(30000),
      })
      if (!response.ok) throw await responseError(response)
      const body = (await response.json()) as ApiResponse<TokenPair>
      if (sessionVersion !== version) throw new ApiError(t('会话已变化，请重新操作'), 401)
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
  body?: unknown
  public?: boolean
  timeout?: number
}

async function send(path: string, options: RequestOptions = {}, retry = true): Promise<Response> {
  const version = sessionVersion
  if (!options.public && !tokens) throw new ApiError(t('请先登录'), 401)
  if (!options.public && tokens && Date.parse(tokens.expiresAt) - Date.now() < 5000)
    await refreshSession()
  if (!options.public && version !== sessionVersion)
    throw new ApiError(t('会话已变化，请重新操作'), 401)
  const accessToken = tokens?.accessToken
  const headers = new Headers(options.headers)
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
    throw new ApiError(t('会话已变化，请重新操作'), 401)
  if (response.status === 401 && !options.public) {
    if (retry) {
      // 多个旧令牌请求同时返回 401 时，已经更新的令牌直接重试。
      if (tokens?.accessToken === accessToken) await refreshSession()
      if (version !== sessionVersion) throw new ApiError(t('会话已变化，请重新操作'), 401)
      return send(path, options, false)
    }
    expireSession()
  }
  if (!response.ok) throw await responseError(response)
  return response
}

export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options)
  const body = (await response.json()) as ApiResponse<T>
  return body.data
}

/** 下载保留后端文件名，统一处理认证和 JSON 错误响应。 */
export async function download(path: string, fallbackName: string) {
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
  const url = URL.createObjectURL(await response.blob())
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename.replace(/[\\/]/g, '_')
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
