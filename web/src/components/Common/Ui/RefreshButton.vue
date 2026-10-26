<script setup lang="ts">
import { t } from '@/i18n'
import AppIcon from './AppIcon.vue'
defineOptions({ inheritAttrs: false })
withDefaults(defineProps<{ label?: string }>(), { label: '刷新' })
</script>
<template>
  <el-button
    class="icon-button action-refresh"
    type="info"
    :aria-label="t(label)"
    :title="t(label)"
    v-bind="$attrs"
    ><AppIcon name="refresh" :size="17"
  /></el-button>
</template>
