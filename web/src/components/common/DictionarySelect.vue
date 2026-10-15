<script setup lang="ts">
import { ref, watch } from 'vue'
import { request } from '@/api/client'
import { t } from '@/i18n'
const props = defineProps<{ type: string; loginOrganization?: boolean; refreshKey?: number; disabled?: boolean }>()
const value = defineModel<string>({ default: '' })
const options = ref<{ code: string; name: string }[]>([]), loading = ref(false), error = ref('')
let version = 0
watch(() => [props.type, props.refreshKey, props.loginOrganization], async () => {
  const current = ++version
  loading.value = true; error.value = ''
  try {
    const result = await request<{ code: string; name: string }[]>('/system/dictionary-options/' + encodeURIComponent(props.type), { loginOrganization: props.loginOrganization })
    if (current !== version) return
    options.value = result
    if (value.value && !result.some(item => item.code === value.value)) value.value = ''
  } catch (cause) { if (current === version) error.value = cause instanceof Error ? cause.message : t('字典读取失败') }
  finally { if (current === version) loading.value = false }
}, { immediate: true })
</script>
<template>
  <div style="width:100%">
    <el-select v-model="value" clearable :disabled="disabled" :loading="loading" :placeholder="t('请选择选项')" style="width:100%"><el-option v-for="item in options" :key="item.code" :label="item.name" :value="item.code" /></el-select>
    <small v-if="error" style="color:var(--el-color-danger)">{{ error }}</small>
    <small v-else-if="!loading && !options.length">{{ t('该类型暂无启用选项') }}</small>
  </div>
</template>
