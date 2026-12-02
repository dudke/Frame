<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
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
  [() => auth.profile?.user.id,()=>auth.can('chat-messages:read'),()=>auth.can('chat-contacts:read')],
  ([id, messages, contacts]) => {
    if (id && (messages || contacts))
      void startChat(
        String(id),
        () => window.dispatchEvent(new Event('frame:session-expired')),
        () => {
          void auth.loadProfile(true).catch(() => {})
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
    v-if="auth.can('chat-messages:read') || auth.can('chat-contacts:read')"
    :value="chatUnread"
    :hidden="!chatUnread"
    :max="99"
    ><el-tooltip :content="t(chatConnected?'聊天':'聊天连接中断，自动重连中')" placement="bottom"><el-button class="icon-button"
      text
      :aria-label="t('聊天')"
      @click="router.push(auth.can('chat-messages:read') ? '/personal/chat/messages' : '/personal/chat/contacts')"
      ><AppIcon name="chat-group" :size="20" /></el-button></el-tooltip></el-badge
  >
</template>
