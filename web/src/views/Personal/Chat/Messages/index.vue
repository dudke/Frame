<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import { ref, computed, watch, onMounted, onBeforeUnmount, nextTick } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { language, t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { callsApi, messagesApi, type IncomingCall } from '@/api/Personal/Chat/Messages'
import { contactsApi } from '@/api/Personal/Chat/Contacts'
import { chatConnected, onChatChanged, syncChat } from '@/api/Personal/Chat/Shared/realtime'
import type { Conversation, ChatMessage, ChatAttachment, ChatUser } from '@/api/Personal/Chat/Shared/types'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { queryField } from '@/components/Common/Resource/resource'
import { authenticatedBlob, download } from '@/api/Common/client'
import { authApi } from '@/api/Common/admin'
import type { FieldFilter } from '@/api/Common/admin'
import ProfileDialog from '@/views/Personal/Profile/Shared/ProfileDialog.vue'
import { chatVoiceFile } from '../Shared/voice'
const { auth, busy, error, run } = useAccountWork(),
  route = useRoute(),
  router = useRouter(),
  conversations = ref<Conversation[]>([]),
  conversationKeyword = ref(''),
  conversationsLoading = ref(false),
  selectedConversation = ref<Conversation>(),
  total = ref(0),
  page = ref(1),
  active = ref(''),
  messages = ref<ChatMessage[]>([]),
  text = ref(''),
  more = ref(false),
  flow = ref<HTMLElement>(),
  sending = ref(false)
interface Pending {
  key: string
  body: string
  conversation: string
  state: 'sending' | 'failed'
  file?: File
  attachment?: ChatAttachment
}
const pending = ref<Pending[]>([])
const fileInput = ref<HTMLInputElement>(),
  photoInput = ref<HTMLInputElement>(),
  mineAvatar = ref(''),
  profileOpen = ref(false),
  recording = ref(false),
  recordingBusy = ref(false),
  batchBusy = ref(false),
  cameraOpen = ref(false),
  cameraVideo = ref<HTMLVideoElement>(),
  cameraReady = ref(false),
  playingVoice = ref(''),
  historyOpen = ref(false),
  historyRows = ref<ChatMessage[]>([]),
  historyMore = ref(false),
  historyBusy = ref(false),
  olderBusy = ref(false),
  preview = ref(''),
  previewVisible = ref(false)
const currentConversation = computed(
  () =>
    conversations.value.find((row) => row.id === active.value) ||
    (selectedConversation.value?.id === active.value ? selectedConversation.value : undefined),
)
const contactId = computed(() => {
  const linkedContact = String(route.query.conversation || '') === active.value ? String(route.query.contact || '') : ''
  const id = currentConversation.value?.contactId || linkedContact
  return /^\d+$/.test(id) && id !== '0' && auth.can('chat-contacts:read') ? id : ''
})
const linkedPeer = ref<ChatUser>()
const peer = computed(() => currentConversation.value?.user ?? linkedPeer.value)
watch(contactId, async (id, _, onCleanup) => {
  linkedPeer.value = undefined
  if (!id || currentConversation.value?.user) return
  let current = true
  onCleanup(() => { current = false })
  try {
    const person = await contactsApi.detail(id)
    if (current) linkedPeer.value = person
  } catch { /* 保留会话界面 */ }
})
const canRecord = window.isSecureContext && !!navigator.mediaDevices?.getUserMedia && typeof MediaRecorder !== 'undefined'
const canUseCamera = window.isSecureContext && !!navigator.mediaDevices?.getUserMedia
function openContact() {
  if (contactId.value) void router.push({
    path: '/personal/chat/contacts',
    query: { detail: contactId.value, conversation: active.value },
  })
}
function contactName(user?: ChatUser | null) {
  return user?.remark || user?.name || user?.userName || t('账号不可用')
}
const historyFields = [queryField('body', '消息内容'), queryField('createdAt', '发送时间', 'date')]
let historyFilters: FieldFilter[] = []
let historyVersion = 0
async function searchHistory(filters: FieldFilter[] = []) {
  historyFilters = filters
  historyRows.value = []
  historyMore.value = false
  await loadHistory(false)
}
async function loadHistory(older = false) {
  if (historyBusy.value) return
  const version = ++historyVersion,
    id = active.value
  historyBusy.value = true
  try {
    const result = await messagesApi.history(id, {
      ...(older && historyRows.value.length ? { before: historyRows.value[0]!.sequence } : {}),
      filters: JSON.stringify(historyFilters),
    })
    if (id !== active.value || version !== historyVersion) return
    historyRows.value = older ? [...result.items, ...historyRows.value] : result.items
    historyMore.value = result.hasMore
  } catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  } finally {
    historyBusy.value = false
  }
}
async function openHistory() {
  historyOpen.value = true
  await searchHistory()
}
function isVoice(name: string) {
  return /^聊天语音-\d+\.(mp3|wav)$/i.test(name)
}
function filePath(message: ChatMessage, file: ChatAttachment) {
  return '/personal/chat/messages/' + message.conversationId + '/attachments/' + file.id
}
async function fileSelected(event: Event) {
  const input = event.target as HTMLInputElement
  const files = Array.from(input.files || [])
  input.value = ''
  if (files.length > 9) { error.value = t('每次最多选择 9 张图片'); return }
  await sendAttachments(files, active.value)
}
async function sendAttachments(files: File[], conversation: string) {
  if (!files.length || !conversation || sending.value || batchBusy.value || disposed) return
  batchBusy.value = true
  try {
    for (const file of files) {
      if (disposed) return
      const item: Pending = { key: createUuid(), body: file.name, conversation, state: 'sending', file }
      pending.value.push(item)
      await send(item)
    }
  } finally { batchBusy.value = false }
}
let voice: HTMLAudioElement | undefined, voiceUrl = '', voiceVersion = 0
function stopVoice() {
  voiceVersion++
  if (voice) { voice.pause(); voice.removeAttribute('src'); voice = undefined }
  if (voiceUrl) { URL.revokeObjectURL(voiceUrl); voiceUrl = '' }
  playingVoice.value = ''
}
async function playVoice(message: ChatMessage, file: ChatAttachment) {
  const wasPlaying = playingVoice.value === message.id
  stopVoice()
  if (wasPlaying) return
  const version = voiceVersion
  playingVoice.value = message.id
  try {
    const blob = await authenticatedBlob(filePath(message, file))
    if (disposed || version !== voiceVersion) return
    voiceUrl = URL.createObjectURL(blob.slice(0, blob.size, /\.wav$/i.test(file.fileName) ? 'audio/wav' : 'audio/mpeg'))
    voice = new Audio(voiceUrl)
    voice.onended = () => { if (version === voiceVersion) stopVoice() }
    voice.onerror = () => {
      if (version !== voiceVersion) return
      stopVoice()
      error.value = t('语音播放失败')
    }
    await voice.play()
  } catch {
    if (version !== voiceVersion) return
    stopVoice()
    error.value = t('语音播放失败')
  }
}
let recorder: MediaRecorder | undefined, mic: MediaStream | undefined
let recordTimer: ReturnType<typeof setTimeout> | undefined, discardVoice = false
function stopRecorder(discard = false) {
  clearTimeout(recordTimer)
  discardVoice ||= discard
  if (recorder?.state === 'recording') recorder.stop()
  if (discard) mic?.getTracks().forEach(track => track.stop())
}
async function toggleRecording() {
  if (recording.value) { stopRecorder(); return }
  if (!canRecord || !active.value || recordingBusy.value || sending.value || batchBusy.value) return
  recordingBusy.value = true
  const conversation = active.value
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true })
    if (disposed || active.value !== conversation) { stream.getTracks().forEach(track => track.stop()); return }
    mic = stream
    discardVoice = false
    stopVoice()
    const current = new MediaRecorder(stream)
    recorder = current
    const chunks: Blob[] = []
    current.ondataavailable = event => { if (event.data.size) chunks.push(event.data) }
    current.onerror = () => { stopRecorder(true); error.value = t('录音失败') }
    current.onstop = async () => {
      clearTimeout(recordTimer)
      stream.getTracks().forEach(track => track.stop())
      mic = recorder = undefined
      recording.value = false
      recordingBusy.value = true
      try {
        if (disposed || discardVoice || active.value !== conversation || !chunks.length) return
        const file = await chatVoiceFile(chunks, current.mimeType)
        if (disposed || active.value !== conversation) return
        if (file) await sendAttachments([file], conversation)
        else error.value = t('录音太短，请重录')
      } catch { error.value = t('录音处理失败，请重试') }
      finally { recordingBusy.value = false }
    }
    current.start()
    recording.value = true
    recordTimer = setTimeout(() => stopRecorder(), 60000)
  } catch {
    mic?.getTracks().forEach(track => track.stop())
    mic = recorder = undefined
    error.value = t('无法开始录音，请检查麦克风权限')
  } finally { recordingBusy.value = false }
}
let camera: MediaStream | undefined, cameraVersion = 0
function stopCamera() {
  cameraVersion++
  camera?.getTracks().forEach(track => track.stop())
  camera = undefined
  cameraReady.value = false
  if (cameraVideo.value) cameraVideo.value.srcObject = null
}
async function openCamera() {
  if (!canUseCamera || cameraOpen.value || !active.value) return
  cameraOpen.value = true
  const version = ++cameraVersion
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' } } })
    const player = cameraVideo.value
    if (disposed || version !== cameraVersion || !cameraOpen.value || !player) {
      stream.getTracks().forEach(track => track.stop())
      return
    }
    camera = stream
    player.srcObject = stream
  } catch {
    if (version !== cameraVersion) return
    cameraOpen.value = false
    error.value = t('无法打开摄像头，请检查摄像头权限')
  }
}
async function takePhoto() {
  const player = cameraVideo.value
  if (!player?.videoWidth || !player.videoHeight || !active.value) return
  const conversation = active.value
  const canvas = document.createElement('canvas')
  canvas.width = Math.min(player.videoWidth, 1600)
  canvas.height = Math.max(1, Math.round(player.videoHeight * canvas.width / player.videoWidth))
  const context = canvas.getContext('2d')
  if (!context) return
  context.drawImage(player, 0, 0, canvas.width, canvas.height)
  cameraOpen.value = false
  const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85))
  if (blob) await sendAttachments([new File([blob], `照片-${Date.now()}-0.jpg`, { type: 'image/jpeg' })], conversation)
}
async function viewFile(message: ChatMessage) {
  const file = message.attachment
  if (!file) return
  if (isVoice(file.fileName)) return playVoice(message, file)
  const path = filePath(message, file)
  await run(async () => {
    if (file.contentType.startsWith('image/')) {
      const blob = await authenticatedBlob(path)
      if (preview.value) URL.revokeObjectURL(preview.value)
      preview.value = URL.createObjectURL(blob)
      previewVisible.value = true
    } else await download(path, file.fileName)
  })
}
watch(
  () => route.query.conversation,
  (id) => {
    if (id && String(id) !== active.value) void choose(String(id))
  },
)

let disposed = false,
  selection = 0,
  syncing = false,
  again = false
function merge(rows: ChatMessage[]) {
  const map = new Map(messages.value.map((x) => [x.id, x]))
  for (const row of rows) map.set(row.id, row)
  messages.value = [...map.values()].sort((a, b) =>
    BigInt(a.sequence) < BigInt(b.sequence) ? -1 : 1,
  )
  const keys = new Set(messages.value.map((x) => x.clientRequestId.replaceAll('-', '')))
  pending.value = pending.value.filter((x) => !keys.has(x.key.replaceAll('-', '')))
}
async function read() {
  const last = messages.value.at(-1)
  if (last && document.visibilityState === 'visible' && auth.can('chat-messages:read-state'))
    await messagesApi.read(active.value, last.id)
}
let listVersion = 0,
  listAbort: AbortController | undefined,
  searchTimer: ReturnType<typeof setTimeout> | undefined
async function fetchConversations() {
  listAbort?.abort()
  const controller = new AbortController()
  listAbort = controller
  const version = ++listVersion
  conversationsLoading.value = true
  try {
    const data = await messagesApi.list(
      page.value,
      conversationKeyword.value.trim(),
      controller.signal,
    )
    if (disposed || version !== listVersion) return
    conversations.value = data.items
    total.value = data.total
    const selected = data.items.find((row) => row.id === active.value)
    if (selected) selectedConversation.value = selected
  } catch (cause) {
    if (!controller.signal.aborted) throw cause
  } finally {
    if (version === listVersion) conversationsLoading.value = false
  }
}
async function load() {
  try {
    await fetchConversations()
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : String(cause)
  }
}
function searchConversations() {
  clearTimeout(searchTimer)
  page.value = 1
  void load()
}
watch(conversationKeyword, () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(searchConversations, 300)
})
async function choose(id: string) {
  if (busy.value || active.value === id) return
  historyVersion++
  historyOpen.value = false
  historyRows.value = []
  const version = ++selection
  selectedConversation.value =
    conversations.value.find((row) => row.id === id) || selectedConversation.value
  active.value = id
  messages.value = []
  more.value = false
  await run(
    () => messagesApi.history(id),
    (data) => {
      if (version !== selection) return
      merge(data.items)
      more.value = data.hasMore
      void read().catch(() => {})
      void nextTick(() => flow.value?.scrollTo(0, flow.value.scrollHeight))
    },
  )
}
async function older() {
  const first = messages.value[0]
  if (!first || olderBusy.value) return
  olderBusy.value = true
  const id = active.value,
    version = selection
  const height = flow.value?.scrollHeight || 0
  try {
    await run(
      () => messagesApi.history(id, { before: first.sequence }),
      (data) => {
        if (version !== selection) return
        merge(data.items)
        more.value = data.hasMore
        void nextTick(() => {
          if (flow.value) flow.value.scrollTop = flow.value.scrollHeight - height
        })
      },
    )
  } finally {
    olderBusy.value = false
  }
}
async function sync() {
  if (disposed) return
  if (syncing) {
    again = true
    return
  }
  syncing = true
  const id = active.value,
    version = selection
  try {
    error.value = ''
    await fetchConversations()
    if (!id) return
    let cursor = messages.value.at(-1)?.sequence
    if (!cursor) {
      const data = await messagesApi.history(id)
      if (version === selection) {
        merge(data.items)
        more.value = data.hasMore
      }
    } else {
      let hasMore = true
      while (hasMore && !disposed && version === selection) {
        const data = await messagesApi.history(id, { after: cursor })
        if (version !== selection) break
        merge(data.items)
        cursor = messages.value.at(-1)?.sequence || cursor
        hasMore = data.hasMore && data.items.length > 0
      }
    }
    if (version === selection) await read()
  } catch (cause) {
    if (!disposed && version === selection)
      error.value = cause instanceof Error ? cause.message : String(cause)
  } finally {
    syncing = false
    if (again) {
      again = false
      void sync()
    }
  }
}
function onComposerKeydown(event: KeyboardEvent) {
  // 输入法确认候选词不发送；Shift+Enter 保留文本框原生换行。
  if (event.key !== 'Enter' || event.isComposing || event.keyCode === 229 || event.shiftKey) return
  event.preventDefault()
  if (event.repeat) return
  void send()
}
async function send(item?: Pending) {
  if (sending.value || (!item && (batchBusy.value || recording.value || recordingBusy.value))) return
  const draft: Pending = item || {
    key: createUuid(),
    body: text.value.trim(),
    conversation: active.value,
    state: 'sending' as const,
  }
  if (!draft.body || !draft.conversation) return
  if (!item) {
    pending.value.push(draft)
    text.value = ''
  }
  const tracked = pending.value.find(row => row.key === draft.key) ?? draft
  tracked.state = 'sending'
  sending.value = true
  error.value = ''
  try {
    if (draft.file && !draft.attachment)
      draft.attachment = await messagesApi.upload(draft.conversation, draft.file, draft.key)
    const result = await messagesApi.send(
      draft.conversation,
      draft.body,
      draft.key,
      draft.attachment?.id,
    )
    if (disposed) return
    if (active.value === draft.conversation) merge([result])
    pending.value = pending.value.filter((x) => x.key !== draft.key)
    // 持久化成功后，未读/列表刷新失败不能把这条消息标记为发送失败。
    await syncChat(true).catch(() => {})
    await nextTick()
    flow.value?.scrollTo(0, flow.value.scrollHeight)
  } catch (cause) {
    tracked.state = 'failed'
    error.value = cause instanceof Error ? cause.message : String(cause)
  } finally {
    sending.value = false
  }
}
async function preferences(row: Conversation, hidden = false) {
  await run(async () => {
    await messagesApi.preferences(row, hidden ? row.member.pinned : !row.member.pinned, hidden)
    await fetchConversations()
    if (hidden && active.value === row.id) {
      active.value = ''
      messages.value = []
      selection++
    }
  })
}
const callsEnabled = ref(false)
const incomingCall = ref<IncomingCall | null>(null)
const callBusy = ref(false)
let callTimer: ReturnType<typeof setTimeout> | undefined
let readingCalls = false
async function refreshCalls() {
  clearTimeout(callTimer)
  if (disposed || readingCalls || document.visibilityState !== 'visible') return
  readingCalls = true
  try {
    const result = await callsApi.incoming()
    if (!disposed) {
      callsEnabled.value = result.enabled
      incomingCall.value = result.incoming
    }
  } catch {
    callsEnabled.value = false
    incomingCall.value = null
  } finally {
    readingCalls = false
    if (!disposed && document.visibilityState === 'visible')
      callTimer = setTimeout(refreshCalls, callsEnabled.value ? 5000 : 30000)
  }
}
async function openCall(kind: 'voice' | 'video' | 'join') {
  if (callBusy.value) return
  const invitation = incomingCall.value
  if (kind === 'join' ? !invitation : !active.value || !auth.can('chat-messages:send')) return
  const callWindow = window.open('about:blank', '_blank')
  if (callWindow) callWindow.opener = null
  callBusy.value = true
  try {
    const result = kind === 'join' && invitation
      ? await callsApi.join(invitation.id)
      : await callsApi.start(active.value, kind === 'video' ? 'video' : 'voice')
    const url = new URL(result.url)
    if (url.protocol !== 'https:' || !/^#[a-f0-9]{64}$/i.test(url.hash)) throw new Error(t('通话链接配置无效'))
    const target = callWindow || window
    target.location.assign(url.href)
  } catch (cause) {
    callWindow?.close()
    error.value = cause instanceof Error ? cause.message : t('无法打开通话')
  } finally { callBusy.value = false }
}
function visibility() {
  if (document.visibilityState === 'visible') {
    void sync()
    void refreshCalls()
  } else clearTimeout(callTimer)
}
const stop = onChatChanged(() => {
  void sync()
})
document.addEventListener('visibilitychange', visibility)
onMounted(async () => {
  void refreshCalls()
  void authApi.personalProfile().then(profile => {
    if (!disposed) mineAvatar.value = profile.avatarData || ''
  }).catch(() => {})
  await load()
  const id = String(route.query.conversation || '')
  if (id) await choose(id)
})
onBeforeUnmount(() => {
  clearTimeout(callTimer)
  listAbort?.abort()
  listVersion++
  clearTimeout(searchTimer)
  disposed = true
  stopVoice()
  stopRecorder(true)
  stopCamera()
  selection++
  if (preview.value) URL.revokeObjectURL(preview.value)
  historyVersion++
  pending.value = []
  messages.value = []
  stop()
  document.removeEventListener('visibilitychange', visibility)
})
function isMine(message: ChatMessage) {
  return message.ownerUserId === String(auth.profile?.user.id)
}
function conversationTime(value?: string) {
  return value
    ? new Date(value).toLocaleTimeString(language.value, {
        hour: '2-digit',
        minute: '2-digit',
        hour12: false,
      })
    : ''
}
function closeConversation() {
  active.value = ''
  messages.value = []
  selection++
  historyOpen.value = false
  if (route.query.conversation) void router.replace({ path: route.path })
}

const previews = ref<Record<string, string>>({})
const fetchingImages = new Set<string>()
let imageGeneration = 0
function clearInlineImages() {
  imageGeneration++
  fetchingImages.clear()
  Object.values(previews.value).forEach(url => URL.revokeObjectURL(url))
  previews.value = {}
}
watch(active, () => {
  clearInlineImages()
  stopVoice()
  stopRecorder(true)
  cameraOpen.value = false
}, { flush: 'sync' })
onBeforeUnmount(clearInlineImages)
watch(messages, async rows => {
  const generation = imageGeneration
  const recent = rows.filter(message => message.attachment?.contentType.startsWith('image/') &&
    Number(message.attachment.length) <= 2 * 1024 * 1024).slice(-4)
  for (const message of recent) {
    const file = message.attachment
    if (!file || disposed || generation !== imageGeneration) return
    if (previews.value[file.id] || fetchingImages.has(file.id)) continue
    fetchingImages.add(file.id)
    try {
      const blob = await authenticatedBlob(filePath(message, file))
      if (!disposed && generation === imageGeneration) {
        previews.value[file.id] = URL.createObjectURL(blob)
        const keys = Object.keys(previews.value)
        if (keys.length > 16) {
          const oldest = keys[0]!
          URL.revokeObjectURL(previews.value[oldest]!)
          delete previews.value[oldest]
        }
      }
    } catch { /* 图片仍可通过点击重新打开 */ }
    finally { if (generation === imageGeneration) fetchingImages.delete(file.id) }
  }
})
</script>
<template>
  <section class="chat-workspace" :class="{ 'has-active': !!active }">
    <el-alert v-if="incomingCall" type="success" :closable="false" show-icon>
      <template #title>
        {{ incomingCall.callerName }} · {{ t(incomingCall.kind === 'video' ? '视频通话邀请' : '语音通话邀请') }}
        <el-button link type="primary" :loading="callBusy" @click="openCall('join')">↗ {{ t('查看通话') }}</el-button>
      </template>
    </el-alert>
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    <el-alert
      v-if="!chatConnected"
      :title="t('聊天连接中断，自动重连中')"
      type="warning"
      show-icon
      :closable="false"
    />
    <div class="columns">
      <aside class="conversation-list" v-loading="conversationsLoading">
        <header class="list-heading"><h2>{{ t('聊天') }}</h2></header>
        <div class="conversation-search">
          <el-input v-model="conversationKeyword" clearable maxlength="100"
            :placeholder="t('搜索昵称、备注或账号')" @keyup.enter="searchConversations">
            <template #prefix><AppIcon name="search" :size="16" /></template>
          </el-input>
          <el-button v-if="auth.can('chat-contacts:read')" class="contacts-button" type="primary" plain
            @click="router.push('/personal/chat/contacts')">
            <AppIcon name="users" :size="16" />{{ t('联系人') }}
          </el-button>
        </div>
        <div class="conversation-items">
          <el-empty
            v-if="!conversations.length"
            :description="
              t(conversationKeyword ? '没有匹配的联系人' : '暂无会话，请从联系人开始聊天')
            "
            :image-size="70"
          />
          <article
            v-for="row in conversations"
            :key="row.id"
            class="conversation-item"
            :class="{ selected: row.id === active }"
            role="button"
            tabindex="0"
            @click="choose(row.id)"
            @keydown.enter.prevent="choose(row.id)"
          >
            <el-avatar :size="46" :src="row.user?.avatarData || undefined">{{
              contactName(row.user).slice(0, 1)
            }}</el-avatar>
            <div class="conversation-summary">
              <div class="conversation-title">
                <strong
                  >{{ row.member.pinned ? '★ ' : ''
                  }}{{ contactName(row.user) }}</strong
                ><time>{{ conversationTime(row.last?.createdAt) }}</time>
              </div>
              <div class="conversation-snippet">
                <p>{{ row.last?.body || t('开始聊天') }}</p>
                <el-badge :value="row.unread" :hidden="!row.unread" :max="99" />
              </div>
            </div>
            <el-dropdown
              v-if="auth.can('chat-messages:preferences')"
              trigger="click"
              class="conversation-menu"
              @click.stop
              ><el-button text :aria-label="t('会话设置')" @click.stop
                ><AppIcon name="chevron" :size="14" /></el-button
              ><template #dropdown
                ><el-dropdown-menu
                  ><el-dropdown-item @click="preferences(row)">{{
                    t(row.member.pinned ? '取消置顶' : '置顶')
                  }}</el-dropdown-item
                  ><el-dropdown-item @click="preferences(row, true)">{{
                    t('隐藏')
                  }}</el-dropdown-item></el-dropdown-menu
                ></template
              ></el-dropdown
            >
          </article>
        </div>
        <footer class="conversation-pagination">
          <el-pagination
            v-model:current-page="page"
            :page-size="20"
            :total="total"
            layout="prev,pager,next"
            small
            @current-change="load"
          />
        </footer>
      </aside>
      <main v-if="active" class="conversation-panel">
        <header class="conversation-heading">
          <div class="conversation-person">
            <el-button class="chat-back" text :aria-label="t('返回聊天')" @click="closeConversation">
              <AppIcon name="arrow" :size="18" />
            </el-button>
            <button v-if="contactId" type="button" class="peer-button" @click="openContact">
              <el-avatar :size="40" :src="peer?.avatarData || undefined">
                {{ contactName(peer).slice(0, 1) }}
              </el-avatar>
              <span>{{ contactName(peer) }}</span>
            </button>
            <strong v-else class="peer-label">{{ peer ? contactName(peer) : t('会话') }}</strong>
          </div>
          <el-button type="info" plain class="history-toggle action-history" @click="openHistory">
            <AppIcon name="logs" :size="16" />{{ t('历史记录') }}
          </el-button>
        </header>
        <div
          ref="flow"
          class="flow"
          @scroll="
            (event: Event) => {
              if ((event.target as HTMLElement).scrollTop < 10 && more && !busy && !olderBusy)
                void older()
            }
          "
        >
          <div class="history-divider">
            <el-button class="action-view" v-if="more" text type="info" :loading="olderBusy" @click="older"><AppIcon name="mail" :size="16" />{{
              t('加载更早消息')
            }}</el-button
            ><span v-else>{{ t('会话开始') }}</span>
          </div>
          <template v-for="message in messages" :key="message.id">
            <div v-if="message.isSystem" class="system-message">{{ message.body }}</div>
            <div v-else class="message">
              <time class="message-time">{{ new Date(message.createdAt).toLocaleString(language, { hour12: false }) }}</time>
              <div class="message-row" :class="{ mine: isMine(message) }">
                <button v-if="isMine(message) || contactId" type="button" class="avatar-button"
                  :aria-label="t(isMine(message) ? '个人资料' : '联系人详情')"
                  @click="isMine(message) ? profileOpen = true : openContact()">
                  <el-avatar :size="38" :src="(isMine(message) ? mineAvatar : peer?.avatarData) || undefined">
                    {{ isMine(message) ? auth.profile?.user.displayName?.slice(0, 1) : contactName(peer).slice(0, 1) }}
                  </el-avatar>
                </button>
                <el-avatar v-else :size="38" :src="peer?.avatarData || undefined">
                  {{ contactName(peer).slice(0, 1) }}
                </el-avatar>
                <div class="message-content">
                  <button v-if="message.attachment && previews[message.attachment.id]" type="button"
                    class="image-bubble" :aria-label="t('查看图片')" @click="viewFile(message)">
                    <img :src="previews[message.attachment.id]" :alt="t('聊天图片')" />
                  </button>
                  <button v-else-if="message.attachment" type="button" class="message-bubble media-bubble" @click="viewFile(message)">
                    <template v-if="isVoice(message.attachment.fileName)">
                      <AppIcon :name="playingVoice === message.id ? 'close' : 'play'" :size="16" />
                      {{ t(playingVoice === message.id ? '停止播放' : '语音消息') }}
                    </template>
                    <template v-else-if="message.attachment.contentType.startsWith('image/')">
                      <AppIcon name="image" :size="16" />{{ t('查看图片') }}
                    </template>
                    <template v-else>
                      <AppIcon name="attachment" :size="16" />{{ message.attachment.fileName }}
                    </template>
                  </button>
                  <div v-else class="message-bubble">{{ message.body }}</div>
                </div>
              </div>
            </div>
          </template>
          <div
            v-for="item in pending.filter((x) => x.conversation === active)"
            :key="item.key"
            class="message-row mine"
          >
            <button class="avatar-button" type="button" :aria-label="t('个人资料')" @click="profileOpen = true">
              <el-avatar :size="38" :src="mineAvatar || undefined">{{ auth.profile?.user.displayName?.slice(0, 1) }}</el-avatar>
            </button>
            <div class="message-content">
              <div class="message-bubble">{{ item.body }}</div>
              <div class="pending-status">
                <small>{{ t(item.state === 'sending' ? '发送中' : '发送失败') }}</small
                ><el-button class="action-reset"
                  v-if="item.state === 'failed'"
                  type="danger"
                  link
                  :disabled="sending"
                  @click="send(item)"
                  ><AppIcon name="refresh" :size="16" />{{ t('重试') }}</el-button
                >
              </div>
            </div>
          </div>
          <el-empty
            v-if="!messages.length && !busy && !pending.some((x) => x.conversation === active)"
            :description="t('发送第一条消息，开启聊天')"
            :image-size="75"
          />
        </div>
        <div v-if="auth.can('chat-messages:send')" class="composer">
          <div class="compose-row">
            <div v-if="recording" class="recording-note" role="status">{{ t('正在录音，点麦克风发送') }}</div>
            <el-input v-else v-model="text" type="textarea" :autosize="{ minRows: 1, maxRows: 4 }"
              maxlength="4000" resize="none" :placeholder="t('发消息，Enter 发送，Shift+Enter 换行')"
              @keydown="onComposerKeydown" />
            <el-button class="action-send compact-send" type="primary"
              :loading="sending" :disabled="recording || recordingBusy || batchBusy || !text.trim()" @click="send()">
              {{ t('发送') }}
            </el-button>
          </div>
          <div class="composer-tools">
            <input ref="photoInput" type="file" accept="image/png,image/jpeg,image/gif,image/webp" multiple hidden @change="fileSelected" />
            <input ref="fileInput" type="file" hidden @change="fileSelected" />
            <el-button text :class="{ 'is-recording': recording }"
              :disabled="!canRecord || recordingBusy || sending || batchBusy"
              :aria-label="t(recording ? '结束录音并发送' : '开始录音')"
              :title="t(!canRecord ? '当前浏览器需要 HTTPS 和麦克风权限' : recording ? '结束录音并发送' : '开始录音')"
              @click="toggleRecording"><AppIcon name="microphone" :size="19" /></el-button>
            <el-button text :disabled="recording || recordingBusy || sending || batchBusy"
              :aria-label="t('选择图片')" :title="t('选择图片')" @click="photoInput?.click()">
              <AppIcon name="image" :size="19" />
            </el-button>
            <el-button text :disabled="!canUseCamera || recording || recordingBusy || sending || batchBusy"
              :aria-label="t('拍照')" :title="t('拍照')" @click="openCamera">
              <AppIcon name="camera" :size="19" />
            </el-button>
            <template v-if="callsEnabled">
              <el-button text :disabled="callBusy || recording" :aria-label="t('语音通话')" :title="t('语音通话')" @click="openCall('voice')">
                <AppIcon name="phone" :size="19" />
              </el-button>
              <el-button text :disabled="callBusy || recording" :aria-label="t('视频通话')" :title="t('视频通话')" @click="openCall('video')">
                <AppIcon name="video-call" :size="19" />
              </el-button>
            </template>
            <el-button text :disabled="recording || recordingBusy || sending || batchBusy"
              :aria-label="t('发送文件')" :title="t('发送文件')" @click="fileInput?.click()">
              <AppIcon name="attachment" :size="19" />
            </el-button>
          </div>
        </div>
      </main>
      <div v-else class="empty-chat">
        <div class="empty-symbol"><AppIcon name="chat-group" :size="50" /></div>
        <h3>{{ t('选择会话，开始聊天') }}</h3>
        <p>{{ t('与联系人分享消息、图片和文件') }}</p>
        <el-button v-if="auth.can('chat-contacts:read')" type="primary" plain @click="router.push('/personal/chat/contacts')"><AppIcon name="arrow" :size="16" />{{
          t('前往联系人')
        }}</el-button>
      </div>
    </div>
    <ProfileDialog v-model="profileOpen" @saved="profile => mineAvatar = profile.avatarData || ''" />
    <el-dialog v-model="cameraOpen" :title="t('拍照')" width="min(560px,95vw)" append-to-body @close="stopCamera">
      <video ref="cameraVideo" class="camera-preview" autoplay muted playsinline @loadedmetadata="cameraReady = true" />
      <template #footer>
        <el-button type="primary" :disabled="!cameraReady" @click="takePhoto">
          <AppIcon name="camera" :size="16" />{{ t('拍照并发送') }}
        </el-button>
      </template>
    </el-dialog>
    <el-dialog
      v-model="historyOpen"
      :title="t('历史记录')"
      width="min(850px,95vw)"
      append-to-body
      destroy-on-close
      ><FieldQuery :fields="historyFields" @search="searchHistory" @reset="searchHistory([])" />
      <div class="history-flow" v-loading="historyBusy">
        <el-button class="action-view"
          v-if="historyMore"
          type="info"
          text
          :loading="historyBusy"
          @click="loadHistory(true)"
          ><AppIcon name="mail" :size="16" />{{ t('加载更早消息') }}</el-button
        ><el-empty v-if="!historyRows.length && !historyBusy" :description="t('暂无消息')" />
        <article v-for="message in historyRows" :key="message.id" class="history-message">
          <small
            >{{ isMine(message) ? t('我') : contactName(peer) }} ·
            {{ new Date(message.createdAt).toLocaleString(language, { hour12: false }) }}</small
          ><el-button v-if="message.attachment" link type="primary" @click="viewFile(message)"><AppIcon name="arrow" :size="16" />{{
            message.attachment.fileName
          }}</el-button>
          <p v-else>{{ message.body }}</p>
        </article>
      </div></el-dialog
    >
    <el-dialog
      v-model="previewVisible"
      :title="t('查看图片')"
      width="min(900px,95vw)"
      append-to-body
      ><img v-if="previewVisible" :src="preview" class="image-preview"
    /></el-dialog>
  </section>
</template>
<style scoped>
.chat-workspace {
  --chat-green: #26745d;
  --chat-tint: color-mix(in srgb, var(--chat-green) 10%, var(--el-bg-color));
  --chat-sent: color-mix(in srgb, var(--chat-green) 21%, var(--el-bg-color));
  --chat-surface: color-mix(in srgb, var(--chat-green) 5%, var(--el-bg-color));
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.columns {
  display: grid;
  grid-template-columns: 330px minmax(0, 1fr);
  flex: 1;
  min-height: 440px;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 16px;
  overflow: hidden;
  background: var(--el-bg-color);
}
.conversation-list {
  display: flex;
  flex-direction: column;
  min-height: 0;
  border-right: 1px solid var(--el-border-color-lighter);
}
.list-heading { padding: 20px 18px 14px; }
.list-heading h2 { margin: 0; font-size: 21px; }
.conversation-search { display: flex; align-items: center; gap: 8px; padding: 0 14px 12px; }
.conversation-search .el-input { min-width: 0; }
.conversation-search :deep(.el-input__wrapper) { border-radius: 10px; background: var(--chat-surface); }
.contacts-button { flex: none; padding: 8px; }
.conversation-items { flex: 1; min-height: 0; overflow: auto; padding: 0 8px; }
.conversation-item {
  position: relative;
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 12px 28px 12px 10px;
  border-radius: 11px;
  margin-bottom: 3px;
  cursor: pointer;
  outline-offset: -2px;
}
.conversation-item:hover, .conversation-item.selected { background: var(--chat-tint); }
.conversation-item .el-avatar, .conversation-person .el-avatar, .message-row .el-avatar {
  flex: none;
  background: var(--chat-tint);
  color: var(--el-text-color-primary);
  font-weight: 600;
  border-radius: 12px;
}
.conversation-summary { flex: 1; min-width: 0; }
.conversation-title, .conversation-snippet { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
.conversation-title strong, .conversation-snippet p { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.conversation-title strong { font-size: 14px; font-weight: 600; }
.conversation-title time, .conversation-snippet p { font-size: 12px; color: var(--el-text-color-secondary); }
.conversation-title time { flex: none; }
.conversation-snippet p { margin: 5px 0 0; }
.conversation-menu { position: absolute; right: 4px; bottom: 5px; }
.conversation-menu .el-button { padding: 2px; height: 20px; }
.conversation-pagination {
  padding: 10px;
  border-top: 1px solid var(--el-border-color-lighter);
  display: flex;
  justify-content: center;
}
.conversation-panel { display: flex; flex-direction: column; min-height: 0; min-width: 0; }
.conversation-heading {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  padding: 12px 18px;
  border-bottom: 1px solid var(--el-border-color-lighter);
  flex: none;
}
.conversation-person { display: flex; align-items: center; gap: 8px; min-width: 0; }
.chat-back { padding: 7px; transform: rotate(180deg); }
.peer-button, .avatar-button, .image-bubble {
  margin: 0;
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
  font: inherit;
  cursor: pointer;
}
.peer-button { display: flex; align-items: center; gap: 10px; min-width: 0; font-weight: 650; }
.peer-button > span:last-child, .peer-label { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.avatar-button { display: flex; flex: none; border-radius: 12px; }
.history-toggle { flex: none; }
.flow {
  flex: 1;
  min-height: 0;
  overflow: auto;
  background: var(--chat-surface);
  padding: 16px 24px 20px;
  scrollbar-gutter: stable;
}
.history-divider, .system-message, .message-time {
  color: var(--el-text-color-secondary);
  text-align: center;
  font-size: 12px;
}
.system-message { padding: 12px 0; }
.message { margin: 12px 0 16px; }
.message-time { display: block; margin-bottom: 8px; }
.message-row { display: flex; align-items: flex-start; gap: 10px; }
.message-row.mine { flex-direction: row-reverse; }
.message-content { max-width: min(76%, 640px); min-width: 0; }
.message-bubble {
  width: fit-content;
  max-width: 100%;
  color: var(--el-text-color-primary);
  background: var(--el-bg-color);
  border: 0;
  border-radius: 5px 16px 16px 16px;
  padding: 9px 13px;
  font: inherit;
  line-height: 1.55;
  text-align: start;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}
.mine .message-bubble { margin-left: auto; background: var(--chat-sent); border-radius: 16px 5px 16px 16px; }
.media-bubble { display: flex; align-items: center; gap: 6px; cursor: pointer; }
.media-bubble :deep(svg) { flex: none; }
.image-bubble { display: block; overflow: hidden; border-radius: 13px; }
.image-bubble img { display: block; width: auto; max-width: min(100%, 240px); max-height: 240px; object-fit: contain; }
.pending-status {
  display: flex;
  justify-content: flex-end;
  align-items: center;
  gap: 8px;
  margin-top: 6px;
  color: var(--el-text-color-secondary);
}
.pending-status + .message-row { margin-top: 9px; }
.composer {
  padding: 10px 15px 8px;
  border-top: 1px solid var(--el-border-color-lighter);
  flex: none;
  background: var(--el-bg-color);
}
.compose-row { display: flex; align-items: flex-end; gap: 8px; }
.compose-row .el-input, .compose-row .el-textarea, .recording-note { flex: 1; min-width: 0; }
.composer :deep(.el-textarea__inner), .recording-note {
  border-radius: 12px;
  background: var(--chat-surface);
  box-shadow: none;
  padding: 8px 12px;
  min-height: 36px;
  line-height: 20px;
}
.recording-note { color: var(--el-color-danger); }
.composer .compact-send, .composer-tools .el-button { width: 40px; height: 36px; padding: 0; margin: 0; }
.composer .compact-send { flex: none; }
.composer-tools { display: flex; align-items: center; gap: 4px; padding-top: 4px; }
.composer-tools .el-button { border-radius: 9px; color: var(--chat-green); }
.composer-tools .is-disabled { opacity: .48; }
.composer-tools .is-recording { color: var(--el-color-danger); background: var(--el-color-danger-light-9); }
.empty-chat {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  background: var(--chat-surface);
  padding: 24px;
  text-align: center;
}
.empty-symbol { color: var(--chat-green); }
.empty-chat h3 { font-size: 16px; margin: 10px 0 8px; }
.empty-chat p { color: var(--el-text-color-secondary); margin: 0 0 18px; }
.history-flow { max-height: 50vh; overflow: auto; }
.history-message { padding: 12px; border-bottom: 1px solid var(--el-border-color-lighter); }
.history-message small { display: block; color: var(--el-text-color-secondary); margin-bottom: 7px; }
.history-message p { white-space: pre-wrap; overflow-wrap: anywhere; margin: 0; }
.image-preview, .camera-preview { display: block; width: 100%; max-height: 70vh; object-fit: contain; }
@media (max-width: 1000px) {
  .columns { grid-template-columns: 280px minmax(0, 1fr); }
  .flow { padding: 14px; }
}
@media (max-width: 720px) {
  .columns { grid-template-columns: 1fr; }
  .has-active .conversation-list, .chat-workspace:not(.has-active) .empty-chat { display: none; }
  .conversation-heading { padding: 9px; }
  .composer { padding: 8px 9px; }
  .message-content { max-width: 80%; }
}
</style>
