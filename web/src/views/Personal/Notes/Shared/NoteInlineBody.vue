<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { notesApi, previewKind, previewMime, type NoteFile } from '@/api/Personal/Notes/notes'
import NoteBody from '@/components/Common/Content/RichTextBody.vue'
import { noteImagePattern } from './noteImage'
const props=defineProps<{content:string;files?:NoteFile[];draftImages?:Record<string,string>}>()
const segments=computed(()=>{
  const rows:{text?:string;reference?:string;alt?:string}[]=[]
  let offset=0
  for(const match of props.content.matchAll(noteImagePattern)){
    rows.push({text:props.content.slice(offset,match.index)})
    rows.push({reference:match[2],alt:match[1]})
    offset=match.index+match[0].length
  }
  rows.push({text:props.content.slice(offset)})
  return rows
})
const sources=ref<Record<string,string>>({})
let request:AbortController|undefined
function reset(){
  request?.abort()
  for(const src of Object.values(sources.value))URL.revokeObjectURL(src)
  sources.value={}
}
watch(()=>JSON.stringify([...new Set(segments.value.map(row=>row.reference).filter(Boolean))]),async()=>{
  reset()
  const current=new AbortController()
  request=current
  const refs=new Set(segments.value.map(row=>row.reference))
  await Promise.all((props.files||[]).filter(file=>refs.has('attachment://'+file.id)&&previewKind(file.fileName)==='image').map(async file=>{
    try{
      const blob=await notesApi.file(file,current.signal)
      if(!current.signal.aborted)sources.value['attachment://'+file.id]=URL.createObjectURL(new Blob([blob],{type:previewMime(file.fileName)}))
    }catch{ /* 图片失效时保留替代文本 */ }
  }))
},{immediate:true})
onBeforeUnmount(reset)
</script>
<template>
  <template v-for="(row,index) in segments" :key="index">
    <img v-if="row.reference&&(sources[row.reference]||draftImages?.[row.reference])" class="note-inline-image" :src="sources[row.reference]||draftImages?.[row.reference]" :alt="row.alt||'图片'" />
    <span v-else-if="row.reference">{{row.alt||'图片'}}</span>
    <NoteBody v-else-if="row.text" :content="row.text" />
  </template>
</template>
<style scoped>.note-inline-image{display:block;max-width:100%;max-height:480px;object-fit:contain;margin:10px 0;border-radius:10px}</style>
