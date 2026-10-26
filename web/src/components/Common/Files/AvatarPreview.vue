<script setup lang="ts">
import { ref, watch } from 'vue'
import { t } from '@/i18n'
const props=withDefaults(defineProps<{src?:string|null;name?:string;size?:number}>(),{size:56})
const visible=ref(false),broken=ref(false)
watch(()=>props.src,()=>{broken.value=false;visible.value=false})
</script>
<template>
  <button type="button" class="avatar-preview-button" :style="{width:size+'px',height:size+'px'}" :aria-label="t('放大预览头像')" :disabled="!src||broken" @click.stop="visible=true">
    <img v-if="src&&!broken" :src="src" :alt="name||t('头像')" @error="broken=true" @load="broken=false"/><span v-else>{{name?.slice(0,1)||'?'}}</span>
  </button>
  <el-image-viewer v-if="visible&&src" :url-list="[src]" teleported @close="visible=false"/>
</template>
<style scoped>
.avatar-preview-button{padding:0;border:2px solid var(--el-bg-color);border-radius:50%;flex:none;overflow:hidden;display:inline-grid;place-items:center;background:var(--el-color-primary-light-9);color:var(--el-color-primary);font:inherit;font-size:22px;cursor:zoom-in;box-shadow:0 3px 12px #243c3412}.avatar-preview-button:disabled{cursor:default;opacity:1}.avatar-preview-button img{width:100%;height:100%;object-fit:cover}.avatar-preview-button:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:3px}
</style>
