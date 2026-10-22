<script setup lang="ts">
import { t } from '@/i18n'

const props = defineProps<{ modelValue: string | number; accounts: { id: string; name: string }[]; disabled?: boolean }>()
const emit = defineEmits<{ "update:modelValue": [id: string]; change: [id: string] }>()

// 保留账户标识和原有记忆逻辑 仅替换选择方式
function choose(id: string) {
  if (String(props.modelValue) === id) return
  emit('update:modelValue', id)
  emit('change', id)
}
</script>

<template>
  <div class="account-picker" role="group" :aria-label="t('账本')">
    <button v-for="account in accounts" :key="account.id" type="button"
      class="account-option" :class="{ selected: String(modelValue) === account.id }"
      :aria-pressed="String(modelValue) === account.id" :disabled="disabled"
      :title="account.name" @click="choose(account.id)">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" aria-hidden="true">
        <path d="M7 3h12v18H7a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3Z M7 3v18 M11 8h4 M11 12h4" />
      </svg>
      <span>{{ account.name }}</span>
      <span class="account-indicator" aria-hidden="true">{{ String(modelValue) === account.id ? '✓' : '' }}</span>
    </button>
  </div>
</template>

<style scoped>
.account-picker{display:flex;flex-wrap:wrap;gap:8px;min-width:0;max-height:128px;overflow:auto;padding:3px}
.account-option{display:flex;align-items:center;gap:9px;min-height:38px;max-width:240px;padding:8px 12px;border:1px solid var(--el-border-color-lighter);border-radius:10px;background:var(--el-bg-color);color:var(--el-text-color-regular);font:inherit;font-size:12px;cursor:pointer;transition:background .18s,border-color .18s,color .18s}
.account-option svg{width:18px;height:18px;flex-shrink:0;color:var(--el-text-color-placeholder)}
.account-option>span:first-of-type{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.account-indicator{display:grid;place-items:center;width:15px;height:15px;flex-shrink:0;border:1px solid var(--el-border-color);border-radius:50%;font-size:10px}
.account-option:hover:not(:disabled),.account-option.selected{border-color:var(--el-color-primary-light-5);background:var(--el-color-primary-light-9);color:var(--el-color-primary)}
.account-option.selected{font-weight:600}.selected svg{color:var(--el-color-primary)}
.selected .account-indicator{background:var(--el-color-primary);border-color:var(--el-color-primary);color:var(--el-color-white)}
.account-option:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:1px}
.account-option:disabled{opacity:.6;cursor:default}
</style>
