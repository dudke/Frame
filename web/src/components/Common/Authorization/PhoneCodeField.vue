<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, watch, onBeforeUnmount } from 'vue'
import { request } from '@/api/Common/client'
import { t } from '@/i18n'
const props = defineProps<{ phone: string; purpose: string; disabled?: boolean; public?: boolean }>()
const proof = defineModel<{ challengeId: string; code: string }>({ default: () => ({ challengeId: '', code: '' }) })
const busy = ref(false), remaining = ref(0), error = ref(''), sent = ref(false)
let timer: ReturnType<typeof setInterval> | undefined
watch(() => [props.phone, props.purpose], () => { proof.value = { challengeId: '', code: '' }; sent.value = false; error.value = ''; remaining.value = 0; clearInterval(timer) })
async function send() {
  if (busy.value || remaining.value || props.disabled) return
  const phone = props.phone, purpose = props.purpose
  busy.value = true; error.value = ''
  try {
    const result = await request<{ challengeId: string; retryAfterSeconds: number; simulated: boolean }>('/auth/phone-code', { method: 'POST', body: { phone, purpose }, public: props.public })
    if (props.phone !== phone || props.purpose !== purpose) return
    proof.value = { challengeId: result.challengeId, code: '' }; remaining.value = result.retryAfterSeconds; sent.value = true
    clearInterval(timer); timer = setInterval(() => { remaining.value = Math.max(0, remaining.value - 1); if (!remaining.value) clearInterval(timer) }, 1000)
  } catch (cause) { error.value = cause instanceof Error ? cause.message : t('验证码发送失败') }
  finally { busy.value = false }
}
onBeforeUnmount(() => clearInterval(timer))
</script>
<template><div class="phone-code"><div class="phone-code-row"><el-input :model-value="proof.code" @update:model-value="proof = { ...proof, code: String($event) }" :placeholder="t('手机验证码')" maxlength="10" autocomplete="one-time-code" :disabled="disabled" /><el-button class="action-import" :loading="busy" :disabled="disabled || !phone || remaining > 0" @click="send"><AppIcon name="activity" :size="16" />{{ remaining ? remaining + 's' : t('发送验证码') }}</el-button></div><small v-if="error" class="code-error">{{ error }}</small><small v-else-if="sent">{{ t('验证码请求已受理，当前短信模式以系统配置为准') }}</small></div></template>
<style scoped>.phone-code{width:100%}.phone-code-row{display:flex;gap:8px}.phone-code small{display:block;margin-top:5px;color:var(--el-text-color-secondary)}.phone-code .code-error{color:var(--el-color-danger)}</style>
