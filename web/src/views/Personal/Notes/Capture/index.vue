<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { onBeforeRouteLeave, onBeforeRouteUpdate, useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { canPersonal, personalOwners } from '@/api/Personal/Shared/personal-access'
import { personalScopeIds } from '@/api/Personal/Shared/scope'
import { notesApi, type Note, type Notebook, type NoteOptions } from '@/api/Personal/Notes/notes'
import NoteEditor from '../Shared/NoteEditor.vue'
import { chosenNoteBook, storeNoteBook } from '../Shared/noteBookChoice'
import { t } from '@/i18n'

const route=useRoute(), router=useRouter(), auth=useAuthStore()
const initial=ref<Note|null>(null), books=ref<Notebook[]>([]), options=ref<NoteOptions>()
const visible=ref(false), loading=ref(false), error=ref(''), notebookId=ref('0')
const editor=ref<InstanceType<typeof NoteEditor>>()
const scope=computed(()=>JSON.stringify([personalScopeIds.value,personalOwners.notes.value,auth.profile?.user.id]))
const id=computed(()=>typeof route.query.id==='string'&&/^[1-9]\d*$/.test(route.query.id)?route.query.id:'')
const user=()=>auth.profile?.user.id||''
let revision=0, leaving=false
watch(()=>[id.value,route.query.notebookId,scope.value],async()=>{
  const version=++revision
  visible.value=false
  options.value=undefined
  error.value=''
  if(leaving||!canPersonal('notes',id.value?'notes:update':'notes:create')){
    error.value=t('没有该操作的权限')
    return
  }
  loading.value=true
  try{
    const [note, result, settings]=await Promise.all([
      id.value?notesApi.detail(id.value):Promise.resolve(null),
      canPersonal('notes','notebooks:read')?notesApi.notebooks():Promise.resolve({books:[] as Notebook[]}),
      canPersonal('notes','notes:read')?notesApi.options():Promise.resolve({notebookName:'',tags:[],tagNames:{},maxUploadBytes:'0'}),
    ])
    if(version!==revision)return
    books.value=result.books
    initial.value=note
    const requested=typeof route.query.notebookId==='string'?route.query.notebookId:''
    notebookId.value=note?.notebookId||(books.value.some(book=>book.id===requested)?requested:chosenNoteBook(books.value,user())||books.value[0]?.id||'0')
    options.value=settings
    visible.value=true
  }catch(cause){if(version===revision)error.value=cause instanceof Error?cause.message:t('便签读取失败')}
  finally{if(version===revision)loading.value=false}
},{immediate:true})
async function back(book=notebookId.value){
  leaving=true
  await router.push({name:'notes',query:book&&book!=='0'?{notebookId:book}:{}})
  leaving=false
}
async function saved(note:Note){storeNoteBook(user(),'recent',note.notebookId);await back(note.notebookId)}
async function confirmLeave(){
  if(leaving||!visible.value)return true
  return await editor.value?.close() ?? true
}
onBeforeRouteLeave(confirmLeave)
onBeforeRouteUpdate(confirmLeave)
</script>
<template>
  <div v-loading="loading" class="capture-page">
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-button v-if="error" @click="back()">{{t('返回')}}</el-button>
    <NoteEditor v-if="options" ref="editor" :model-value="visible" :initial="initial" :books="books" :notebook-id="notebookId" :max-upload-bytes="String(options.maxUploadBytes)" :tag-names="options.tagNames"
      @update:model-value="visible=$event" @saved="saved" @removed="back()" @cancel="back()" />
  </div>
</template>
<style scoped>.capture-page{min-height:200px}</style>
