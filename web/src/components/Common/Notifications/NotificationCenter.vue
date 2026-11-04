<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { ElBadge, ElDrawer, ElMessage, ElNotification } from 'element-plus'
import {useRouter} from 'vue-router'
import {contactRequestTotal,contactRequests,chatActor} from '@/api/Personal/Chat/Shared/realtime'
import { dictionaryTypes } from '@/api/Common/admin'
import { request, notificationAccessToken, notificationHubUrl } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { language, t } from '@/i18n'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import { getRuntimeResources } from '@/stores/appearance'
import { optionsApi } from '@/api/Common/options'

interface Notice { id: string; title: string; content: string; createdAt: string; readAt: string | null; category: string; categoryName?: string }
interface Recipient { id: string; name: string; userName: string }
const auth = useAuthStore(),router=useRouter()
const hasOrganization=computed(()=>!!auth.profile?.organizationId)
const preferencesLoaded=ref(false)
// 收件箱始终使用登录组织 不跟随管理页面的组织筛选
const canSend = computed(() => hasOrganization.value && (!!auth.profile?.isAdministrator || !!auth.profile?.permissions.includes('notifications:send')))
const visible = ref(false), compose = ref(false), busy = ref(false), sending = ref(false)
const rows = ref<Notice[]>([]), unread = ref(0), more = ref(false), error = ref('')
const connected = ref(false), recipients = ref<Recipient[]>([]), searching = ref(false)
const userId = ref(''), title = ref(''), content = ref('')
const category = ref('system'), composeKey = ref(0), onlyUnread = ref(false)
const categoryNames = ref<Record<string, string>>({ system: '系统消息', business: '业务提醒', todo: '待办提醒' })
const displayed = computed(() => rows.value.filter(row => !onlyUnread.value || !row.readAt))
const popupEnabled = ref(true)
const pendingContacts=computed(()=>auth.can('chat-contacts:read')&&chatActor.value===String(auth.profile?.user.id||'')?contactRequestTotal.value:0)
const bellUnread=computed(()=>unread.value+pendingContacts.value)
let announcedActor='',announcedContacts=new Set<string>()
function openContactRequests(){visible.value=false;void router.push({path:'/personal/chat/contacts',query:{tab:'requests'}})}
watch([()=>auth.profile?.user.id,()=>contactRequests.value.map(item=>item.id+':'+item.version).join('|'),preferencesLoaded],([actor])=>{
  if(announcedActor!==String(actor||'')){announcedActor=String(actor||'');announcedContacts.clear()}
  if(!preferencesLoaded.value||!auth.can('chat-contacts:read')||chatActor.value!==String(actor||''))return
  const fresh=contactRequests.value.filter(item=>!announcedContacts.has(item.id+':'+item.version))
  for(const item of contactRequests.value)announcedContacts.add(item.id+':'+item.version)
  if(announcedContacts.size>200)announcedContacts=new Set(contactRequests.value.map(item=>item.id+':'+item.version))
  if(!fresh.length||!popupEnabled.value)return
  ElNotification({title:t('联系人申请'),message:fresh.length===1?t('{0} 申请添加你为联系人',[fresh[0]!.name||fresh[0]!.userName]):t('有 {0} 条待处理联系人申请',[contactRequestTotal.value]),type:'info',duration:6000,onClick:openContactRequests})
})

let disposed = false, retry: ReturnType<typeof setTimeout> | undefined, searchVersion = 0
let syncing: Promise<void> | undefined
let syncAgain = false
let inboxInitialized = false
const hub = new HubConnectionBuilder().withUrl(notificationHubUrl, { accessTokenFactory: notificationAccessToken })
  .withAutomaticReconnect([0, 2000, 5000, 10000, 30000]).configureLogging(LogLevel.Error).build()
hub.keepAliveIntervalInMilliseconds = 15000
hub.serverTimeoutInMilliseconds = 30000
let presenceTimer: ReturnType<typeof setInterval> | undefined
const miniProgram = ref<{ online: boolean; loginAt: string | null }>({ online: false, loginAt: null })
const miniAvailable = ref(false)
const miniTooltip = computed(() => connected.value && miniAvailable.value && miniProgram.value.online
  ? t('小程序在线') + ' · ' + t('登录时间') + ' ' + new Date(miniProgram.value.loginAt!).toLocaleString(language.value)
  : t('小程序不在线'))
let miniInitialized = false
let miniSync: Promise<void> | undefined
// 初次进入网页和小程序从离线变为在线时提示 重连和重复心跳不重复通知
async function syncMiniProgram() {
  if (disposed || !connected.value) return
  if (miniSync) return
  miniSync = (async () => {
    const state = await hub.invoke<{ online: boolean; loginAt: string | null }>('MiniProgramPresence')
    if (disposed) return
    if (state.online && (!miniInitialized || !miniProgram.value.online || state.loginAt !== miniProgram.value.loginAt))
      ElNotification({ title: t('系统消息'), message: t('小程序上线了'), type: 'success', duration: 6000 })
    miniAvailable.value = true
    miniProgram.value = state
    miniInitialized = true
  })()
  try { await miniSync } catch { miniAvailable.value = false }
  finally { miniSync = undefined }
}
hub.on('miniProgramPresenceChanged', () => { void syncMiniProgram() })
let sendingHeartbeat = false
// 维持通知连接并更新在线状态
async function heartbeat() {
  if (disposed || !connected.value || sendingHeartbeat) return
  sendingHeartbeat = true
  try { await syncMiniProgram() } catch { /* 连接恢复交给 SignalR 不伪造离线记录 */ }
  finally { sendingHeartbeat = false }
}
const api = <T,>(path: string, method = 'GET', body?: unknown) => request<T>('/notifications' + path, { method, body, loginOrganization: true })
const message = (cause: unknown) => cause instanceof Error ? cause.message : t('请求失败')
// 合并通知记录并避免重复显示
function merge(items: Notice[]) {
  const merged = new Map(rows.value.map(row => [row.id, row]))
  for (const row of items) merged.set(row.id, row)
  rows.value = [...merged.values()].sort((a, b) => b.id.length - a.id.length || b.id.localeCompare(a.id))
}
// 同步通知未读数量和最新消息
async function synchronize() {
  if(!hasOrganization.value)return
  if (syncing) { syncAgain = true; return syncing }
  syncing = (async () => {
    busy.value = true
    try {
      // 收件箱关闭时只同步角标；首次打开仍从完整最新页开始，不能把实时推送当作历史基线。
      if (visible.value) {
        const known = new Set(inboxInitialized ? rows.value.map(row => row.id) : [])
        let before = '', first = true
        do {
          const page = await api<Notice[]>(before ? '?before=' + before : '')
          if (disposed) return
          merge(page)
          if (first && !known.size) more.value = page.length === 100
          first = false
          if (!known.size || page.some(row => known.has(row.id)) || page.length < 100) break
          before = page[page.length - 1]!.id
        } while (!disposed && visible.value)
        inboxInitialized = true
      }
      const count = await api<number>('/unread-count')
      if (!disposed) { unread.value = count; error.value = '' }
    } catch (cause) { if (!disposed) error.value = message(cause) }
    finally {
      busy.value = false; syncing = undefined
      if (syncAgain && !disposed) { syncAgain = false; queueMicrotask(() => void synchronize()) }
    }
  })()
  return syncing
}
// 继续读取下一页记录
async function loadMore() {
  if (busy.value || !rows.value.length) return
  busy.value = true
  try {
    const page = await api<Notice[]>('?before=' + rows.value[rows.value.length - 1]!.id)
    if (!disposed) { merge(page); more.value = page.length === 100 }
  } catch (cause) { error.value = message(cause) }
  finally { busy.value = false }
}
// 标记当前通知为已读
async function read(row: Notice) {
  if (row.readAt) return
  try {
    await api('/' + row.id + '/read', 'PUT')
    const current = rows.value.find(item => item.id === row.id)
    if (current) current.readAt = new Date().toISOString()
    unread.value = await api<number>('/unread-count')
  } catch (cause) { ElMessage.error(message(cause)) }
}
// 标记当前范围内的通知为已读
async function readAll() {
  const ids = new Set(rows.value.map(row => row.id))
  busy.value = true
  try {
    await api('/read-all', 'PUT')
    for (const row of rows.value) if (ids.has(row.id) && !row.readAt) row.readAt = new Date().toISOString()
    await synchronize()
  } catch (cause) { ElMessage.error(message(cause)) }
  finally { busy.value = false }
}
// 读取通知类别字典选项
async function loadCategories() {
  try {
    const options = await optionsApi.get('dictionary:' + dictionaryTypes.notificationCategory, {}, true)
    categoryNames.value = { ...categoryNames.value, ...Object.fromEntries(options.map(item => [item.code, item.name])) }
  } catch (cause) { error.value = message(cause) }
}
// 初始化通知发送表单
function openCompose() { compose.value = true; composeKey.value++; void search(); void loadCategories() }
// 应用查询条件并加载匹配数据
async function search(keyword = '') {
  const version = ++searchVersion
  searching.value = true
  try {
    const result = await api<Recipient[]>('/recipients?keyword=' + encodeURIComponent(keyword))
    if (version === searchVersion && !disposed) recipients.value = result
  } catch (cause) { ElMessage.error(message(cause)) }
  finally { if (version === searchVersion) searching.value = false }
}
// 发送接口请求并在必要时刷新会话
async function send() {
  if (!userId.value || !category.value || !title.value.trim() || !content.value.trim()) { ElMessage.warning(t('请填写收件人、类别、标题和正文')); return }
  sending.value = true
  try {
    await api('', 'POST', { userId: userId.value, title: title.value.trim(), content: content.value.trim(), category: category.value })
    compose.value = false; title.value = ''; content.value = ''; userId.value = ''
    ElMessage.success(t('通知已发送'))
  } catch (cause) { ElMessage.error(message(cause)) }
  finally { sending.value = false }
}
// 建立通知实时连接并注册状态监听
async function start() {
  if (disposed || !hasOrganization.value || hub.state!=='Disconnected') return
  try {
    await hub.start()
    if (disposed) { await hub.stop(); return }
    connected.value = true
    void heartbeat()
    await synchronize()
  } catch { if (!disposed) retry = setTimeout(() => void start(), 10000) }
}
hub.on('sessionRevoked', () => { if (!disposed) window.dispatchEvent(new Event('frame:session-expired')) })
hub.on('notification', (notice: Notice) => {
  if (disposed || !hasOrganization.value) return
  const exists = rows.value.some(row => row.id === notice.id)
  if (!exists) {
    merge([{ ...notice, readAt: null }]); unread.value++
    if (popupEnabled.value) ElNotification({ title: notice.title, message: notice.content, type: 'info', duration: 6000,
      onClick: () => { visible.value = true; void read(rows.value.find(row => row.id === notice.id)!) } })
  }
  void synchronize()
})
hub.onreconnecting(() => { connected.value = false; miniAvailable.value = false })
hub.onreconnected(() => { connected.value = true; void heartbeat(); void synchronize(); void loadPreferences() })
hub.onclose(() => { connected.value = false; miniProgram.value = { online: false, loginAt: null }; if (!disposed) retry = setTimeout(() => void start(), 10000) })
// 恢复当前账号的界面偏好
async function loadPreferences() {
  if(!hasOrganization.value){preferencesLoaded.value=true;return}
  try {
    const { appearance: settings } = await getRuntimeResources()
    if (!disposed) popupEnabled.value = settings.notificationPopupEnabled
  } catch (cause) { if (!disposed) error.value = message(cause) }
  finally { if(!disposed)preferencesLoaded.value=true }
}
watch(hasOrganization,value=>{if(value)void loadPreferences().then(start);else{connected.value=false;unread.value=0;rows.value=[];preferencesLoaded.value=true;void hub.stop()}})
// 在配置更新后刷新运行资源
function settingsSaved(event: Event) {
  if ((event as CustomEvent<{organizationId: string}>).detail?.organizationId === auth.profile?.organizationId) void loadPreferences()
}
// 恢复页面焦点时检查连接和资源状态
function focus() { void heartbeat(); void synchronize(); void loadPreferences() }
let sessionProbe: ReturnType<typeof setInterval> | undefined
let probingSession = false
// 检查会话有效性并处理失效状态
async function checkSession() {
  if (disposed || !hasOrganization.value || probingSession || document.hidden || connected.value) return
  probingSession = true
  try { await request('/auth/settings', {loginOrganization:true}) } catch { /* 统一客户端处理会话失效 网络故障不误退出 */ }
  finally { probingSession = false }
}
onMounted(() => { presenceTimer = setInterval(() => void heartbeat(), 15000); sessionProbe = setInterval(() => void checkSession(), 15000); void loadPreferences().then(() => start()); window.addEventListener('focus', focus); window.addEventListener('frame:settings-saved', settingsSaved) })
onBeforeUnmount(() => { disposed = true; clearTimeout(retry); clearInterval(sessionProbe); clearInterval(presenceTimer); window.removeEventListener('focus', focus); window.removeEventListener('frame:settings-saved', settingsSaved); void hub.stop() })
</script>

<template>
  <el-badge :value="bellUnread" :max="99" :hidden="bellUnread === 0">
    <el-tooltip :content="t('通知中心')" placement="bottom"><el-button class="icon-button" :aria-label="t('通知中心')" :title="t('通知中心')" @click="visible = true; synchronize()">
      <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4"/></svg>
    </el-button></el-tooltip>
  </el-badge>
  <el-tooltip v-if="hasOrganization" :content="miniTooltip" placement="bottom"><span class="mini-program-status" :class="{ online: connected && miniAvailable && miniProgram.online }" tabindex="0" role="img" :aria-label="miniTooltip">
    <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="12" cy="12" r="10"/><path d="M14 7c4-1 5 4 1 5l-6 2c-4 1-3 6 1 5M10 17c-4 1-5-4-1-5l6-2c4-1 3-6-1-5"/></svg>
  </span></el-tooltip>
  <el-drawer v-model="visible" :title="t('通知中心')" size="min(480px, 100vw)">
    <section v-if="pendingContacts" class="contact-notices"><div class="notice-heading"><strong>{{t('联系人申请')}} · {{pendingContacts}}</strong><el-button class="action-view" link @click="openContactRequests"><AppIcon name="chat-contacts" :size="16"/>{{t('查看申请')}}</el-button></div><p class="notice-hint">{{t('账号通知，不随组织切换；同意或拒绝后自动移除提醒。')}}</p><article v-for="item in contactRequests" :key="item.id+':'+item.version" class="notice-item"><strong>{{item.name||item.userName}}</strong><p>{{t('申请添加你为联系人')}}</p><small>{{new Date(item.createdAt).toLocaleString()}}</small></article></section>
    <template v-if="hasOrganization">
    <div class="notice-toolbar">
      <el-tag :type="connected ? 'success' : 'warning'">{{ t(connected ? '实时通知已连接' : '实时通知连接中') }}</el-tag>
      <RefreshButton class="action-refresh" :loading="busy" @click="synchronize()" label="刷新" />
      <el-button class="action-send" v-if="canSend" type="primary" @click="openCompose"><AppIcon name="mail" :size="16" />{{ t('发送通知') }}</el-button>
    </div>
    <p class="notice-hint">{{ t('当前登录组织的通知') }} · {{ t('未读') }} {{ unread }}</p>
    <p class="notice-hint">{{ t('消息已保存，离线和重启后仍可查看；阅读状态也会保留。') }}</p>
    <div class="notice-toolbar"><el-checkbox v-model="onlyUnread">{{ t('仅看未读') }}</el-checkbox><el-button link type="primary" :disabled="busy || unread === 0" @click="readAll"><AppIcon name="arrow" :size="16" />{{ t('全部标为已读') }}</el-button></div>
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
    <el-empty v-if="!rows.length && !pendingContacts && !busy && !error" :description="t('暂无通知')" />
    <el-empty v-if="onlyUnread && rows.length && !displayed.length" :description="t('当前已加载的通知没有未读消息')" />
    <article v-for="row in displayed" :key="row.id" class="notice-item" :class="{ unread: !row.readAt }">
      <div class="notice-heading"><strong>{{ row.title }}</strong><el-tag v-if="!row.readAt" size="small">{{ t('未读') }}</el-tag></div>
      <small>{{ t(row.categoryName || categoryNames[row.category] || row.category || '系统消息') }}</small>
      <p class="notice-content">{{ row.content }}</p>
      <div class="notice-heading"><time>{{ new Date(row.createdAt).toLocaleString() }}</time><el-button v-if="!row.readAt" link type="primary" @click="read(row)"><AppIcon name="arrow" :size="16" />{{ t('标为已读') }}</el-button></div>
    </article>
    <el-button class="action-reset" v-if="more" :loading="busy" @click="loadMore()"><AppIcon name="refresh" :size="16" />{{ t('加载更多') }}</el-button>
    </template><el-empty v-else-if="!pendingContacts" :description="t('暂无通知')"/>
  </el-drawer>
  <el-dialog v-if="hasOrganization" v-model="compose" :title="t('发送通知')" width="min(520px, 94vw)" :close-on-click-modal="false">
    <el-form label-position="top" @submit.prevent="send">
      <el-form-item :label="t('收件人')" required><el-select v-model="userId" filterable remote :remote-method="search" :loading="searching" :placeholder="t('搜索姓名或账号')" style="width:100%"><el-option v-for="person in recipients" :key="person.id" :value="person.id" :label="`${person.name || person.userName} (${person.userName})`" /></el-select></el-form-item>
      <el-form-item :label="t('通知类别')" required><DictionarySelect v-model="category" :type="dictionaryTypes.notificationCategory" login-organization :refresh-key="composeKey" /><small>{{ t('选项由业务字典中的通知类别维护') }}</small></el-form-item>
      <el-form-item :label="t('标题')" required><el-input v-model="title" maxlength="200" show-word-limit /></el-form-item>
      <el-form-item :label="t('正文')" required><el-input v-model="content" type="textarea" :rows="6" maxlength="16000" show-word-limit /></el-form-item>
    </el-form>
    <template #footer><el-button class="action-close" @click="compose = false"><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button><el-button class="action-send" type="primary" :loading="sending" @click="send"><AppIcon name="mail" :size="16" />{{ t('发送') }}</el-button></template>
  </el-dialog>
</template>

<style scoped>
.mini-program-status{display:inline-flex;align-items:center;justify-content:center;width:32px;height:32px;color:var(--el-text-color-placeholder);cursor:help}.mini-program-status.online{color:#07c160}
.notice-toolbar,.notice-heading{display:flex;align-items:center;gap:10px;justify-content:space-between}
.notice-hint,time{font-size:12px;color:var(--el-text-color-secondary)}
.notice-item{padding:0px 0px;border-bottom:1px solid var(--el-border-color-lighter)}
.notice-item.unread{background:var(--el-color-primary-light-9)}
.notice-heading strong{overflow-wrap:anywhere}.notice-content{white-space:pre-wrap;overflow-wrap:anywhere;line-height:1.65}
</style>
