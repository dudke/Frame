<script setup lang="ts">
import { ref, watch, onBeforeUnmount } from 'vue'
import { accountingApi } from '@/api/Personal/Accounting/accounting'
import { previewMime } from '@/components/Common/Files/media'
import { t } from '@/i18n'
const props=defineProps<{file:{id:string;fileName:string}}>()
const url=ref(''),failed=ref(false);let abort:AbortController|undefined
// 私有照片通过业务接口获取并在卸载时释放
function clear(){abort?.abort();if(url.value)URL.revokeObjectURL(url.value);url.value=''}
watch(()=>props.file.id,async()=>{clear();failed.value=false;const request=new AbortController();abort=request;try{const blob=await accountingApi.file(props.file,request.signal);if(!request.signal.aborted)url.value=URL.createObjectURL(new Blob([blob],{type:previewMime(props.file.fileName)}))}catch{if(!request.signal.aborted)failed.value=true}},{immediate:true})
onBeforeUnmount(clear)
</script>
<template><img v-if="url" :src="url" :alt="file.fileName"/><span v-else class="photo-placeholder">{{t(failed?'图片读取失败':'加载中')}}</span></template>
<style scoped>.photo-placeholder{display:flex;align-items:center;justify-content:center;min-height:80px;background:var(--el-fill-color-light);color:var(--el-text-color-secondary);font-size:11px}</style>
