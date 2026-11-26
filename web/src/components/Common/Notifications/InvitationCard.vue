<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import SurfaceCard from '@/components/Common/Ui/SurfaceCard.vue'
import { t } from '@/i18n'
defineProps<{ title: string; icon: string; actionable: boolean }>()
defineEmits<{ reply: [accept: boolean] }>()
</script>

<template>
  <SurfaceCard as="article" class="invitation-card">
    <div class="invitation-icon"><AppIcon :name="icon" :size="19"/></div>
    <div class="invitation-body">
      <div class="invitation-title">{{ title }}</div>
      <p><slot /></p>
      <slot name="detail" />
      <div v-if="actionable" class="invitation-actions">
        <el-button class="action-save" size="small" @click="$emit('reply', true)"><AppIcon name="check" :size="15"/>{{t('同意')}}</el-button>
        <el-button class="action-delete" size="small" @click="$emit('reply', false)"><AppIcon name="delete" :size="15"/>{{t('拒绝')}}</el-button>
      </div>
    </div>
  </SurfaceCard>
</template>

<style scoped>
.invitation-card{display:flex;gap:12px;padding:16px}
.invitation-icon{display:flex;flex:none;align-items:center;justify-content:center;width:38px;height:38px;border-radius:10px;background:var(--el-color-primary-light-9);color:var(--el-color-primary)}
.invitation-body{min-width:0;flex:1}.invitation-title{font-weight:600;color:var(--el-text-color-primary)}
.invitation-body p{margin:7px 0 0;line-height:1.6;color:var(--el-text-color-regular);overflow-wrap:anywhere}
.invitation-body :deep(small){display:block;margin-top:6px;color:var(--el-text-color-secondary)}
.invitation-actions{display:flex;gap:8px;margin-top:12px}.invitation-actions :deep(.el-button+.el-button){margin-left:0}.invitation-actions :deep(.el-button){border-radius:7px}
</style>
