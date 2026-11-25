<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import { ref, computed, watch, onMounted, onBeforeUnmount, nextTick } from 'vue'
import { useRoute } from 'vue-router'
import { language, t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { messagesApi } from '@/api/Personal/Chat/Messages'
import { chatConnected, onChatChanged, syncChat } from '@/api/Personal/Chat/Shared/realtime'
import type { Conversation, ChatMessage, ChatAttachment, ChatUser } from '@/api/Personal/Chat/Shared/types'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { queryField } from '@/components/Common/Resource/resource'
import { authenticatedBlob, download } from '@/api/Common/client'
import type { FieldFilter } from '@/api/Common/admin'
const { auth, busy, error, run } = useAccountWork(),
  route = useRoute(),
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
  fileAccept = ref(''),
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
function selectFile(images = false) {
  fileAccept.value = images ? 'image/png,image/jpeg,image/gif,image/webp' : ''
  void nextTick(() => fileInput.value?.click())
}
async function fileSelected(event: Event) {
  const input = event.target as HTMLInputElement,
    file = input.files?.[0]
  input.value = ''
  if (!file || !active.value) return
  const item: Pending = {
    key: createUuid(),
    body: file.name,
    conversation: active.value,
    state: 'sending',
    file,
  }
  pending.value.push(item)
  await send(item)
}
async function viewFile(message: ChatMessage) {
  const file = message.attachment
  if (!file) return
  const path = '/personal/chat/messages/' + message.conversationId + '/attachments/' + file.id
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
  if (busy.value) return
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
async function send(item?: Pending) {
  if (sending.value) return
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
  draft.state = 'sending'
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
    draft.state = 'failed'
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
function visibility() {
  if (document.visibilityState === 'visible') void sync()
}
const stop = onChatChanged(() => {
  void sync()
})
document.addEventListener('visibilitychange', visibility)
onMounted(async () => {
  await load()
  const id = String(route.query.conversation || '')
  if (id) await choose(id)
})
onBeforeUnmount(() => {
  listAbort?.abort()
  listVersion++
  clearTimeout(searchTimer)
  disposed = true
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
}
</script>
<template>
  <section class="chat-workspace" :class="{ 'has-active': !!active }">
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
        <header class="list-heading">
          <div>
            <h2>{{ t('我的消息') }}</h2>
            <span>{{ t('最近会话') }} · {{ total }}</span>
          </div>
          <div class="list-tools">
            <el-button
              class="new-chat"
              type="primary"
              text
              :aria-label="t('联系人')"
              :title="t('联系人')"
              @click="$router.push('/personal/chat/contacts')"
              ><AppIcon name="users" :size="19" /></el-button
            >
          </div>
        </header>
        <div class="conversation-search">
          <el-input
            v-model="conversationKeyword"
            clearable
            maxlength="100"
            :placeholder="t('搜索昵称、备注或账号')"
            @keyup.enter="searchConversations"
            ><template #prefix><AppIcon name="search" :size="16" /></template
          ></el-input>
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
            <el-button class="mobile-back" text :aria-label="t('返回')" @click="closeConversation"
              ><AppIcon name="arrow" :size="18" /></el-button
            ><el-avatar :size="42" :src="currentConversation?.user?.avatarData || undefined">{{
              contactName(currentConversation?.user).slice(0, 1)
            }}</el-avatar>
            <div>
              <h3>{{ contactName(currentConversation?.user) }}</h3>
              <small>{{ currentConversation?.user?.userName }}</small>
            </div>
          </div>
          <el-button type="info" plain class="history-toggle action-history" @click="openHistory"
            ><AppIcon name="logs" :size="16" />{{ t('历史记录') }}</el-button
          >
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
          <div
            v-for="message in messages"
            :key="message.id"
            class="message-row"
            :class="{ mine: isMine(message) }"
          >
            <el-avatar
              :size="34"
              :src="
                isMine(message) ? undefined : currentConversation?.user?.avatarData || undefined
              "
              >{{
                isMine(message)
                  ? auth.profile?.user.displayName?.slice(0, 1)
                  : contactName(currentConversation?.user).slice(0, 1)
              }}</el-avatar
            >
            <div class="message-content">
              <div class="message-meta">
                <span>{{ isMine(message) ? t('我') : contactName(currentConversation?.user) }}</span
                ><time>{{
                  new Date(message.createdAt).toLocaleString(language, { hour12: false })
                }}</time>
              </div>
              <button
                v-if="message.attachment"
                type="button"
                class="file-bubble"
                @click="viewFile(message)"
              >
                <span class="file-symbol"
                  ><AppIcon
                    :name="
                      message.attachment.contentType.startsWith('image/') ? 'camera' : 'attachment'
                    "
                    :size="25" /></span
                ><span
                  ><strong>{{ message.attachment.fileName }}</strong
                  ><small
                    >{{ (Number(message.attachment.length) / 1024).toFixed(1) }} KB ·
                    {{
                      t(
                        message.attachment.contentType.startsWith('image/')
                          ? '查看图片'
                          : '下载文件',
                      )
                    }}</small
                  ></span
                ><AppIcon name="arrow" :size="15" />
              </button>
              <div v-else class="message-bubble">{{ message.body }}</div>
            </div>
          </div>
          <div
            v-for="item in pending.filter((x) => x.conversation === active)"
            :key="item.key"
            class="message-row mine"
          >
            <el-avatar :size="34">{{ auth.profile?.user.displayName?.slice(0, 1) }}</el-avatar>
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
          <div class="composer-tools">
            <input
              ref="fileInput"
              type="file"
              :accept="fileAccept"
              hidden
              @change="fileSelected"
            /><el-button text type="primary" :disabled="sending" @click="selectFile(true)"
              ><AppIcon name="camera" :size="19" />{{ t('图片') }}</el-button
            ><el-button text type="success" :disabled="sending" @click="selectFile(false)"
              ><AppIcon name="attachment" :size="19" />{{ t('文件') }}</el-button
            >
          </div>
          <el-input
            v-model="text"
            type="textarea"
            :rows="3"
            maxlength="4000"
            resize="none"
            :placeholder="t('输入消息…')"
            @keydown.ctrl.enter.prevent="send()"
          />
          <div class="composer-footer">
            <span
              >Ctrl + Enter {{ t('发送') }}<small>{{ text.length }} / 4000</small></span
            ><el-button class="action-send" type="primary" :loading="sending" :disabled="!text.trim()" @click="send()"
              >{{ t('发送') }}<AppIcon name="mail" :size="16"
            /></el-button>
          </div>
        </div>
      </main>
      <div v-else class="empty-chat">
        <div class="empty-symbol"><AppIcon name="mail" :size="50" /></div>
        <h3>{{ t('选择会话，开始聊天') }}</h3>
        <p>{{ t('与联系人分享消息、图片和文件') }}</p>
        <el-button type="primary" plain @click="$router.push('/personal/chat/contacts')"><AppIcon name="arrow" :size="16" />{{
          t('前往联系人')
        }}</el-button>
      </div>
    </div>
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
            >{{ isMine(message) ? t('我') : contactName(currentConversation?.user) }} ·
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
.conversation-search {
  padding: 0 18px 16px;
}
.conversation-search :deep(.el-input__wrapper) {
  border-radius: 9px;
  background: var(--el-bg-color);
}

.chat-workspace {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.columns {
  display: grid;
  grid-template-columns: 310px minmax(0, 1fr);
  flex: 1;
  min-height: 450px;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 16px;
  overflow: hidden;
  background: var(--el-bg-color);
  box-shadow: 0 10px 32px #23395808;
}
.conversation-list {
  display: flex;
  flex-direction: column;
  min-height: 0;
  background: var(--el-fill-color-extra-light);
  border-right: 1px solid var(--el-border-color-lighter);
}
.list-heading {
  padding: 22px 18px 18px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}
.list-heading h2 {
  font-size: 19px;
  margin: 0 0 5px;
}
.list-heading span {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.list-tools {
  display: flex;
  gap: 6px;
  align-items: center;
}
.list-tools .el-button + .el-button {
  margin-left: 0;
}
.conversation-items {
  flex: 1;
  min-height: 0;
  overflow: auto;
  padding: 0 10px;
}
.conversation-item {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 15px 12px;
  border-radius: 11px;
  margin-bottom: 5px;
  cursor: pointer;
  outline-offset: -2px;
}
.conversation-item:hover {
  background: var(--el-fill-color);
}
.conversation-item.selected {
  background: var(--el-color-primary-light-9);
}
.conversation-item > .el-avatar,
.conversation-person > .el-avatar {
  flex-shrink: 0;
  background: var(--el-color-primary-light-8);
  color: var(--el-color-primary);
  font-weight: 600;
}
.conversation-summary {
  flex: 1;
  min-width: 0;
}
.conversation-title,
.conversation-snippet {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
}
.conversation-title strong {
  font-size: 14px;
  font-weight: 600;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.conversation-title time {
  font-size: 11px;
  color: var(--el-text-color-placeholder);
  flex-shrink: 0;
}
.conversation-snippet p {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  white-space: nowrap;
  text-overflow: ellipsis;
  overflow: hidden;
  margin: 8px 0 0;
  line-height: 1.4;
}
.conversation-menu {
  position: absolute;
  right: 5px;
  bottom: 4px;
  opacity: 0;
}
.conversation-item:hover .conversation-menu,
.conversation-menu:focus-within {
  opacity: 1;
}
.conversation-menu .el-button {
  padding: 2px;
  height: 20px;
}
.conversation-pagination {
  padding: 14px 10px;
  border-top: 1px solid var(--el-border-color-lighter);
  display: flex;
  justify-content: center;
}
.conversation-panel {
  display: flex;
  flex-direction: column;
  min-height: 0;
  min-width: 0;
}
.conversation-heading {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 18px 24px;
  border-bottom: 1px solid var(--el-border-color-lighter);
  flex-shrink: 0;
}
.conversation-person {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}
.conversation-person h3 {
  font-size: 16px;
  margin: 0 0 5px;
}
.conversation-person small {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.history-toggle {
  gap: 6px;
  border-radius: 8px;
}
.flow {
  flex: 1;
  min-height: 0;
  overflow: auto;
  background: var(--el-fill-color-extra-light);
  padding: 16px 26px 24px;
  scrollbar-gutter: stable;
}
.history-divider {
  text-align: center;
  font-size: 11px;
  color: var(--el-text-color-placeholder);
  padding: 0 0 12px;
}
.message-row {
  display: flex;
  align-items: flex-start;
  gap: 10px;
  margin: 18px 0;
}
.message-row.mine {
  flex-direction: row-reverse;
}
.message-content {
  max-width: 74%;
  min-width: 0;
}
.message-row > .el-avatar {
  flex-shrink: 0;
  background: var(--el-color-primary-light-8);
  color: var(--el-color-primary);
}
.message-meta {
  display: flex;
  gap: 10px;
  margin: 0 0 6px;
  line-height: 1.4;
  color: var(--el-text-color-placeholder);
  font-size: 11px;
}
.mine .message-meta {
  justify-content: flex-end;
}
.message-meta span {
  color: var(--el-text-color-secondary);
}
.message-bubble {
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  line-height: 1.7;
  font-size: 14px;
  padding: 11px 15px;
  background: var(--el-bg-color);
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 3px 13px 13px 13px;
  color: var(--el-text-color-primary);
  width: fit-content;
  max-width: 100%;
  box-shadow: 0 2px 5px #23395804;
}
.mine .message-bubble {
  margin-left: auto;
  background: var(--el-color-primary);
  color: #fff;
  border-color: var(--el-color-primary);
  border-radius: 13px 3px 13px 13px;
}
.file-bubble {
  display: flex;
  align-items: center;
  gap: 12px;
  border: 1px solid var(--el-border-color-lighter);
  background: var(--el-bg-color);
  padding: 15px;
  border-radius: 12px;
  color: var(--el-text-color-primary);
  cursor: pointer;
  text-align: left;
  max-width: 100%;
}
.file-bubble strong {
  display: block;
  font-size: 13px;
  font-weight: 500;
  overflow-wrap: anywhere;
}
.file-bubble small {
  display: block;
  margin-top: 7px;
  font-size: 11px;
  color: var(--el-text-color-secondary);
}
.file-symbol {
  display: grid;
  place-items: center;
  width: 42px;
  height: 46px;
  flex-shrink: 0;
  background: var(--el-color-primary-light-9);
  color: var(--el-color-primary);
  border-radius: 9px;
}
.pending-status {
  display: flex;
  justify-content: flex-end;
  align-items: center;
  gap: 8px;
  margin-top: 6px;
  color: var(--el-text-color-secondary);
}
.composer {
  padding: 8px 20px 16px;
  border-top: 1px solid var(--el-border-color-lighter);
  flex-shrink: 0;
  background: var(--el-bg-color);
}
.composer-tools {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-bottom: 4px;
}
.composer-tools .el-button {
  gap: 5px;
  margin-left: 0;
}
.composer :deep(.el-textarea__inner) {
  box-shadow: none;
  padding: 8px 2px;
  background: transparent;
  font-size: 14px;
  line-height: 1.7;
}
.composer-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 8px;
}
.composer-footer > span {
  display: flex;
  gap: 18px;
  font-size: 11px;
  color: var(--el-text-color-placeholder);
}
.composer-footer small {
  font-size: 11px;
}
.composer-footer > .el-button {
  min-width: 90px;
  gap: 10px;
  border-radius: 8px;
}
.empty-chat {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  background: var(--el-fill-color-extra-light);
  padding: 32px;
  text-align: center;
}
.empty-symbol {
  display: grid;
  place-items: center;
  width: 108px;
  height: 108px;
  border-radius: 32px;
  background: var(--el-color-primary-light-9);
  color: var(--el-color-primary);
  margin-bottom: 22px;
}
.empty-chat h3 {
  font-size: 18px;
  margin: 0 0 10px;
}
.empty-chat p {
  font-size: 13px;
  color: var(--el-text-color-secondary);
  margin: 0 0 24px;
}
.history-flow {
  height: 50vh;
  overflow: auto;
}
.history-message {
  padding: 15px 12px;
  border-bottom: 1px solid var(--el-border-color-lighter);
}
.history-message small {
  display: block;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 8px;
}
.history-message p {
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  line-height: 1.7;
  margin: 0;
}
.image-preview {
  display: block;
  max-width: 100%;
  max-height: 70vh;
  margin: auto;
  object-fit: contain;
}
.mobile-back {
  display: none;
}
@media (max-width: 1000px) {
  .columns {
    grid-template-columns: 270px minmax(0, 1fr);
  }
  .message-content {
    max-width: 86%;
  }
  .flow {
    padding: 14px;
  }
}
@media (max-width: 720px) {
  .columns {
    grid-template-columns: 1fr;
  }
  .has-active .conversation-list {
    display: none;
  }
  .chat-workspace:not(.has-active) .empty-chat {
    display: none;
  }
  .mobile-back {
    display: inline-flex;
    transform: rotate(180deg);
  }
  .conversation-heading {
    padding: 14px;
  }
  .composer {
    padding: 8px 12px 12px;
  }
  .message-meta time {
    font-size: 10px;
  }
}
</style>
