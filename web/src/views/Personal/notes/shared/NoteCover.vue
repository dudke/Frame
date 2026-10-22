<script setup lang="ts">
import { ref, watch, onMounted, onBeforeUnmount } from 'vue'
import { notesApi, previewMime, type NoteFile } from '@/api/personal/notes/notes'
const props=defineProps<{file:NoteFile}>()
const element=ref<HTMLElement>(),url=ref(''),failed=ref(false)
let observer:IntersectionObserver|undefined,controller:AbortController|undefined
// 取消旧请求并释放预览资源
function clear(){controller?.abort();if(url.value)URL.revokeObjectURL(url.value);url.value=''}
// 读取当前功能数据并更新加载状态
async function load(){
  clear();failed.value=false
  const request=new AbortController();controller=request
  try{const blob=await notesApi.file(props.file,request.signal);if(!request.signal.aborted)url.value=URL.createObjectURL(new Blob([blob],{type:previewMime(props.file.fileName)}))}
  catch{if(!request.signal.aborted)failed.value=true}
}
onMounted(()=>{observer=new IntersectionObserver(entries=>{if(entries.some(entry=>entry.isIntersecting)){observer?.disconnect();void load()}});if(element.value)observer.observe(element.value)})
watch(()=>props.file.id,()=>void load())
onBeforeUnmount(()=>{clear();observer?.disconnect()})
</script>
<template><div ref="element" class="note-cover"><img v-if="url" :src="url" :alt="file.fileName" loading="lazy" /><span v-else>{{ failed ? file.fileName : '…' }}</span></div></template>
<style scoped>.note-cover{height:150px;border-radius:9px;background:var(--el-fill-color-light);margin-top:16px;overflow:hidden;display:grid;place-items:center;color:var(--el-text-color-placeholder);font-size:12px}.note-cover img{width:100%;height:100%;object-fit:cover}</style>
