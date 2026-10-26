<script setup lang="ts">
import { watch, onBeforeUnmount } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import {
  chatUnread,
  chatConnected,
  startChat,
  stopChat,
  syncChat,
} from '@/api/Personal/Chat/Shared/realtime'
import { t } from '@/i18n'
const auth = useAuthStore(),
  router = useRouter()
watch(
  () => [auth.profile?.user.id, auth.can('chat-messages:read')] as const,
  ([id, allowed]) => {
    if (id && allowed)
      void startChat(
        String(id),
        () => window.dispatchEvent(new Event('frame:session-expired')),
        () => {
          void auth.loadProfile().catch(() => {})
        },
      )
    else void stopChat()
  },
  { immediate: true },
)
function focus() {
  void syncChat().catch(() => {})
}
window.addEventListener('focus', focus)
onBeforeUnmount(() => {
  window.removeEventListener('focus', focus)
  void stopChat()
})
</script>
<template>
  <el-badge
    v-if="auth.can('chat-messages:read')"
    :value="chatUnread"
    :hidden="!chatUnread"
    :max="99"
    ><el-button
      text
      :title="t(chatConnected ? '在线聊天' : '聊天连接中断，自动重连中')"
      @click="router.push('/personal/chat/messages')"
      >{{ t('我的消息') }}</el-button
    ></el-badge
  >
</template>
