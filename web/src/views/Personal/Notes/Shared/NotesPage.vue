<!--
页面路由 /personal/notes/entries
页面路由 /personal/notes/history
页面路由 /personal/notes/notebooks
-->
<!-- 每日便签 卡片列表与独立阅读预览 -->
<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElCarousel, ElCarouselItem, ElMessage, ElMessageBox } from 'element-plus'
import { notesApi, previewKind, fileSize, type Note, type NoteFile, type Notebook, type NotebookResult } from '@/api/Personal/Notes/notes'
import { saveBlob } from '@/components/Common/Files/download'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import { useAuthStore } from '@/stores/auth'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import { personalOwners, canPersonal } from '@/api/Personal/Shared/personal-access'
import { t, language } from '@/i18n'
import NoteCover from '@/views/Personal/Notes/Shared/NoteCover.vue'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import ImportDialog from '@/components/Common/Resource/ImportDialog.vue'
import type { Module } from '@/components/Common/Resource/resource'
import type { FieldDefinition, FieldFilter } from '@/api/Common/admin'
import NoteInlineBody from './NoteInlineBody.vue'
import NoteDates from './NoteDates.vue'
import NotesSharing from './NotesSharing.vue'
import { applyNoteDates } from './noteDates'
import { chosenNoteBook, explicitNoteBook, notebookIcons, storeNoteBook } from './noteBookChoice'
import NoteAttachmentPreview from '@/views/Personal/Notes/Shared/NoteAttachmentPreview.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const props=defineProps<{section:'notebooks'|'entries'}>()
const route=useRoute(),router=useRouter()
const auth=useAuthStore()
const owner=personalOwners.notes
const can=(permission:string)=>canPersonal('notes',permission)
const moveVisible=ref(false),moveTarget=ref<string|null>('0')
const shelf=computed(()=>props.section==='notebooks')
const sharing=computed(()=>shelf.value&&route.query.mode==='sharing')
const notebookId=ref<string|null>('0'),notebooks=ref<Notebook[]>([]),bookCounts=ref<NotebookResult['counts']>([]),booksLoading=ref(false),bookBusy=ref(false)
const shelfBooks=computed<Notebook[]>(()=>[...notebooks.value,...(bookStats('0')?.count||!notebooks.value.length?[{id:'0',name:t('未归类便签'),updatedAt:'',createdAt:''}]:[])])
const user=()=>auth.profile?.user.id||''
const ownBook=(book:Notebook)=>book.createdByUserId===user()
const currentDefault=ref<string|null>(null),fixedDefault=ref<string|null>(null)
function setDefault(book:Notebook){storeNoteBook(user(),'default',book.id);currentDefault.value=book.id;fixedDefault.value=book.id;ElMessage.success(t('已设为默认便签本'))}
const noteCount=computed(()=>bookCounts.value.reduce((sum,item)=>sum+item.count,0))
// 按组织快照加载便签本及数量 避免旧响应覆盖新组织
async function loadBooks(){
  if(!shelf.value||!singleOrganization.value)return
  const organization=selectedOrganizationIds.value.join(',')+':'+owner.value;booksLoading.value=true;error.value=''
  try{const result=await notesApi.notebooks();if(organization!==selectedOrganizationIds.value.join(',')+':'+owner.value||!shelf.value)return;notebooks.value=result.books;bookCounts.value=result.counts;currentDefault.value=chosenNoteBook(result.books,user(),false);fixedDefault.value=explicitNoteBook(result.books,user())}
  catch(cause){if(organization===selectedOrganizationIds.value.join(',')+':'+owner.value)error.value=cause instanceof Error?cause.message:t('便签读取失败')}
  finally{if(organization===selectedOrganizationIds.value.join(',')+':'+owner.value)booksLoading.value=false}
}
// 移动归档只修改便签本 保留正文和附件
async function moveNote(){
  if(!reading.value||bookBusy.value||!moveTarget.value)return
  const organization=selectedOrganizationIds.value.join(',')
  bookBusy.value=true
  try{await notesApi.move(reading.value,moveTarget.value);if(organization!==selectedOrganizationIds.value.join(','))return;moveVisible.value=false;reading.value=null;page.value=1;await Promise.all([load(),loadPinned(),loadBooks(),options()]);ElMessage.success(t('便签已移动'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('保存失败'))}finally{bookBusy.value=false}
}
// 默认本承接历史便签
function bookStats(id:string){return bookCounts.value.find(item=>(item.notebookId||'0')===id)}
// 切换便签本时清理旧筛选
function enterBook(id:string|null){void router.push({name:'notes',query:{notebookId:id??'all'}})}
const bookDialog=ref(false),bookDraft=ref<Notebook>(), bookName=ref(''), bookIcon=ref('book')
function editBook(book?:Notebook){
  bookDraft.value=book
  bookName.value=book?.id==='0'&&!notebooks.value.some(item=>item.name==='旧OA')?'旧OA':book?.name||''
  bookIcon.value=book?.icon||'book'
  bookDialog.value=true
}
async function saveBook(){
  const name=bookName.value.trim()
  if(bookBusy.value||!name)return
  bookBusy.value=true
  try{await notesApi.saveNotebook(name,bookDraft.value,bookIcon.value);bookDialog.value=false;await loadBooks();ElMessage.success(t('保存成功'))}
  catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('保存失败'))}finally{bookBusy.value=false}
}
// 后端再次检查内容及并发版本 仅软删除空本
async function deleteBook(book:Notebook){
  if(bookBusy.value)return
  const organization=selectedOrganizationIds.value.join(',')
  try{await ElMessageBox.confirm(t('确定删除这个空便签本吗？'),t('删除便签本'),{type:'warning',confirmButtonText:t('删除'),cancelButtonText:t('取消')})}catch{return}
  if(organization!==selectedOrganizationIds.value.join(','))return
  bookBusy.value=true
  try{await notesApi.removeNotebook(book);await loadBooks();ElMessage.success(t('已删除'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('删除失败'))}finally{bookBusy.value=false}
}
// 便签默认每页十二条 同时遵守服务端分页上限
const pageSize=ref(Math.min(12,auth.settings?.maxPageSize||12))
const transferBusy=ref(false),importVisible=ref(false)
const importModule:Module={resource:'notes',title:'每日便签',description:'',group:'个人空间',fields:[],columns:[]}
const items=ref<Note[]>([]),total=ref(0),page=ref(1),sort=ref('new')
const appliedFilters=ref<FieldFilter[]>([])
const fromDay=ref(''),toDay=ref('')
const sentinel=ref<HTMLElement>()
let observer:IntersectionObserver|undefined
watch(sentinel,element=>{observer?.disconnect();if(element&&'IntersectionObserver' in window){observer=new IntersectionObserver(([entry])=>{if(entry?.isIntersecting)void loadMore()});observer.observe(element)}})
const tag=computed(()=>appliedFilters.value.find(item=>item.field==='tag')?.values[0]||'')
const queryFields:FieldDefinition[]=[
  {key:'keyword',label:'搜索标题、正文或标签',type:'text',searchable:true,importable:false},
]
const viewerKey=computed(()=>selectedOrganizationIds.value.join(',')+':'+(owner.value||'self'))
const queryKey=computed(()=>viewerKey.value+':'+(notebookId.value??'all'))
const tagNames=ref<Record<string,string>>({})
const tagLabel=(value:string)=>tagNames.value[value]||value
const cover=(note:Note)=>note.attachments.find(item=>previewKind(item.fileName)==='image')
const pinnedNotes=ref<Note[]>([]),pinnedError=ref(''),pinnedLoading=ref(false)
const rotation=ref(!window.matchMedia('(prefers-reduced-motion: reduce)').matches)
const pinnedFocus=ref(false)
let pinnedRequest:AbortController|undefined
const filter=ref('all'),loading=ref(false),error=ref(''),tags=ref<string[]>([])
const reading=ref<Note|null>(null),file=ref<NoteFile|null>(null),opening=ref(false)
const singleOrganization=computed(()=>selectedOrganizationIds.value.length===1)
const filterOptions=[{key:'all',label:'全部便签',icon:'notes'},{key:'today',label:'今天的记录',icon:'calendar'},{key:'pinned',label:'置顶收藏',icon:'check'},{key:'attachments',label:'有附件的便签',icon:'upload'}]
const listTitle=computed(()=>tag.value?'# '+tagLabel(tag.value):t(filterOptions.find(item=>item.key===filter.value)?.label||'全部便签'))
let abort:AbortController|undefined,revision=0
const formatTime=(value:string)=>new Date(value).toLocaleString(language.value,{year:'numeric',month:'short',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false})
const summary=(text:string)=>text.replace(/```[\s\S]*?```/g,t('代码片段')).replace(/!\[[^\]]*\]\([^)]*\)/g,'').replace(/\[([^\]]+)\]\([^)]*\)/g,'$1').replace(/(^|\n)\s{0,3}(?:#{1,6}\s|>\s|[-*+]\s)/g,'$1').replace(/[*_`~]/g,'').trim()
// 读取当前条件可用的选项
async function options(){const organization=selectedOrganizationIds.value.join(',')+':'+owner.value;try{const selected=notebookId.value;const result=await notesApi.options(selected);if(selected!==notebookId.value||shelf.value)return;if(organization!==selectedOrganizationIds.value.join(',')+':'+owner.value)return;tags.value=result.tags;tagNames.value=result.tagNames}catch(cause){if(organization===selectedOrganizationIds.value.join(',')+':'+owner.value)error.value=cause instanceof Error?cause.message:t('便签读取失败')}}
// 构造列表和导出共用的查询参数
function queryParameters(){
  const query=new URLSearchParams({page:String(page.value),pageSize:String(pageSize.value),pinnedOnly:String(filter.value==='pinned'),withAttachments:String(filter.value==='attachments'),oldestFirst:String(sort.value==='old')})
  if(notebookId.value!==null)query.set('notebookId',notebookId.value)
  const fields:FieldFilter[]=[]
  for(const condition of appliedFilters.value){
    if(condition.field==='keyword'){
      query.set('keywordOperator',condition.operator)
      if(condition.operator==='in')for(const value of condition.values)query.append('keywords',value)
      else query.set('keyword',condition.values[0]||'')
    }else if(condition.field==='tag')query.set('tag',condition.values[0]||'')
    else if(condition.field==='createdAt'){if(condition.values[0])query.set('from',condition.values[0]);if(condition.values[1])query.set('until',condition.values[1])}
    else fields.push(condition)
  }
  if(fromDay.value||toDay.value)applyNoteDates(query,fromDay.value,toDay.value)
  query.set('filters',JSON.stringify(fields))
  return query
}
// 读取当前功能数据并更新加载状态
async function load(append=false){
  abort?.abort();const version=++revision
  if(shelf.value||!singleOrganization.value){items.value=[];total.value=0;loading.value=false;return}
  const request=new AbortController();abort=request;loading.value=true;error.value=''
  const query=queryParameters()
  try{const result=await notesApi.list(query,request.signal);if(version!==revision)return;items.value=append?[...items.value,...result.items]:result.items;total.value=result.total}
  catch(cause){if(!request.signal.aborted&&version===revision){if(append)page.value--;error.value=cause instanceof Error?cause.message:t('便签读取失败')}}
  finally{if(version===revision)loading.value=false}
}
async function loadPinned(){
  pinnedRequest?.abort()
  if(shelf.value||!singleOrganization.value||!can('notes:read'))return
  const request=new AbortController()
  pinnedRequest=request
  pinnedLoading.value=true
  pinnedError.value=''
  const selected=notebookId.value
  const read=(book:string|null)=>{
    const query=new URLSearchParams({page:'1',pageSize:String(Math.min(12,auth.settings?.maxPageSize||12)),pinnedOnly:'true'})
    if(book!==null)query.set('notebookId',book)
    return notesApi.list(query,request.signal)
  }
  try{
    let result=await read(selected)
    if(request.signal.aborted)return
    if(!result.items.length&&selected!==null)result=await read(null)
    if(!request.signal.aborted)pinnedNotes.value=result.items
  }catch(cause){
    if(!request.signal.aborted)pinnedError.value=cause instanceof Error?cause.message:t('便签读取失败')
  }finally{
    if(pinnedRequest===request&&!request.signal.aborted)pinnedLoading.value=false
  }
}
function refreshNotes(){page.value=1;void load();void loadPinned()}
async function loadMore(retry=false){
  if(loading.value||!retry&&error.value||items.value.length>=total.value)return
  page.value++
  await load(true)
}
function changeDates(){if(filter.value==='today')filter.value='all';appliedFilters.value=appliedFilters.value.filter(item=>item.field!=='createdAt');resizePage()}
function togglePinned(){filter.value=filter.value==='pinned'?'all':'pinned';resizePage()}
// 调整每页数量后从第一页重新查询
function resizePage(){page.value=1;void load()}
// 接收公共查询条件 列表及导出始终复用已提交的筛选
function search(value:FieldFilter[]){
  appliedFilters.value=value
  if(!value.length&&filter.value==='today')filter.value='all'
  else if(filter.value==='today'&&value.some(item=>item.field==='createdAt'))filter.value='all'
  page.value=1;void load()
}
// 切换侧栏分类并同步公共查询组件中的日期和标签
function selectFilter(value:string){
  filter.value=value
  fromDay.value='';toDay.value=''
  const fields=appliedFilters.value.filter(item=>item.field!=='tag'&&item.field!=='createdAt')
  if(value==='today'){
    const from=new Date();from.setHours(0,0,0,0)
    const until=new Date(from);until.setDate(until.getDate()+1)
    fields.push({field:'createdAt',operator:'range',values:[from.toISOString(),until.toISOString()]})
  }
  appliedFilters.value=fields;page.value=1;void load()
}
// 标签快捷入口同步公共查询中的字典编码
function selectTag(value:string){
  appliedFilters.value=[...appliedFilters.value.filter(item=>item.field!=='tag'),{field:'tag',operator:'eq',values:[value]}]
  filter.value='all';page.value=1;void load()
}
// 初始化空白便签并打开编辑器
function newNote(){if(singleOrganization.value)void router.push({name:'notes-capture',query:notebookId.value?{notebookId:notebookId.value}:{}})}
// 读取所选记录并打开详情
async function open(note:Note){if(opening.value)return;opening.value=true;const version=revision;try{const result=await notesApi.detail(note.id);if(version===revision)reading.value=result}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('便签读取失败'))}finally{opening.value=false}}
// 准备所选记录的编辑状态
function edit(note:Note){reading.value=null;void router.push({name:'notes-capture',query:{id:note.id}})}
function openEntry(note:Note){if(can('notes:update'))edit(note);else void open(note)}
// 保存后刷新列表和关联选项
// 确认删除并刷新当前列表
async function remove(note:Note){
  try{await ElMessageBox.confirm(t('确定删除这条便签吗？'),t('删除便签'),{confirmButtonText:t('删除'),cancelButtonText:t('取消'),type:'warning'})}catch{return}
  try{await notesApi.remove(note);reading.value=null;page.value=1;await Promise.all([load(),loadPinned(),options(),loadBooks()]);ElMessage.success(t('已删除'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('删除失败'))}
}
// 下载便签导入模板
async function downloadTemplate(){
  if(transferBusy.value)return
  transferBusy.value=true
  try{saveBlob(await notesApi.template(),t('{0}导入模板.xlsx',[t('每日便签')]))}
  finally{transferBusy.value=false}
}
// 按当前查询条件导出便签与附件
async function exportQuery(){
  if(transferBusy.value)return
  transferBusy.value=true
  try{saveBlob(await notesApi.exportQuery(queryParameters()),`${t('每日便签')}.xlsx`)}
  catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('导出失败'))}
  finally{transferBusy.value=false}
}
// 导入便签文件并刷新记录和标签
async function importWorkbook(selected:File){
  if(transferBusy.value)return
  const organization=selectedOrganizationIds.value.join(',')
  transferBusy.value=true
  try{
    const result=await notesApi.importWorkbook(selected,notebookId.value||'0')
    ElMessage.success(t('已导入 {0} 条，跳过重复 {1} 条',[result.inserted,result.skipped]))
    if(organization===selectedOrganizationIds.value.join(',')){page.value=1;await Promise.all([load(),loadPinned(),options(),loadBooks()])}
  }finally{transferBusy.value=false}
}
// 将完整便签正文导出为文件
function exportNote(note:Note){saveBlob(new Blob([note.content],{type:'text/markdown;charset=utf-8'}),(note.title||t('未命名便签'))+'.md')}
// 路由切换和组织切换共同清理旧状态 列表页只加载自身业务数据
let scopeRevision=0
watch(()=>[selectedOrganizationIds.value.join(','),props.section,route.query.notebookId,owner.value,route.query.mode],async(value,previous)=>{
  const scopeVersion=++scopeRevision
  const clearNotebook=!!previous&&value[3]!==previous[3]&&!!route.query.notebookId
  revision++;abort?.abort();pinnedRequest?.abort();pinnedNotes.value=[];pinnedError.value='';pinnedLoading.value=!shelf.value&&singleOrganization.value&&can('notes:read');loading.value=false;opening.value=false;moveVisible.value=false;importVisible.value=false;notebookId.value=typeof route.query.notebookId==='string'&&/^\d+$/.test(route.query.notebookId)?route.query.notebookId:null
  notebooks.value=[];bookCounts.value=[];booksLoading.value=false;reading.value=null;file.value=null;tags.value=[];tagNames.value={};items.value=[];error.value='';page.value=1
  appliedFilters.value=[];filter.value='all';sort.value='new';fromDay.value='';toDay.value=''
  if(clearNotebook){void router.replace({name:route.name!,query:{}});return}
  if(!singleOrganization.value)return
  if(shelf.value){if(!sharing.value)void loadBooks();return}
  if(can('notebooks:read')){
    try{
      const result=await notesApi.notebooks()
      if(scopeVersion!==scopeRevision)return
      notebooks.value=result.books
      if(!route.query.notebookId&&!owner.value)notebookId.value=chosenNoteBook(result.books,user())||result.books[0]?.id||null
    }catch{if(scopeVersion!==scopeRevision)return}
  }
  refreshNotes();void options()
},{immediate:true})
onBeforeUnmount(()=>{scopeRevision++;revision++;abort?.abort();pinnedRequest?.abort();observer?.disconnect()})
</script>
<template>
  <section class="daily-notes">
    <NotesSharing v-if="sharing" />

    <el-alert v-if="!singleOrganization" :title="t('请先选择一个组织再执行此操作')" type="info" :closable="false" show-icon />
    <section v-if="shelf&&!sharing" class="notebook-shelf" v-loading="booksLoading">
      <div class="shelf-toolbar"><div><h2>{{t('我的便签本')}}</h2></div><div class="shelf-actions"><RefreshButton class="action-refresh" :disabled="!singleOrganization" :aria-label="t('刷新列表')" @click="loadBooks" /><PersonalViewer resource="notes" /><el-button class="action-create" v-if="can('notebooks:create')" type="success" :disabled="!singleOrganization||bookBusy" @click="editBook()"><AppIcon name="plus" :size="15" />{{t('新增便签本')}}</el-button></div></div>
      <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
      <div v-if="singleOrganization" class="notebook-grid">
        <button v-if="!owner" class="notebook-share-card" @click="router.push({name:'notebooks',query:{mode:'sharing'}})"><AppIcon name="permissions" :size="22" />{{t('共同便签')}}</button>
        <article v-for="(book,index) in shelfBooks" :key="book.id" class="notebook-card" :class="'notebook-tone-'+index%4">
          <button :disabled="!can('notes:read')" class="notebook-open" @click="enterBook(book.id)"><div class="notebook-cover"><span class="notebook-spine" /><AppIcon :name="notebookIcons.find(item=>item.id===book.icon)?.icon||'notes'" :size="25" /><span class="notebook-cover-title">{{book.name}}</span><span class="notebook-cover-line" /><span class="notebook-cover-caption">{{t('留住每一个值得记录的瞬间')}}</span><span class="notebook-bookmark" /></div><div class="notebook-caption"><h3>{{book.name}}</h3><span>{{t('共 {0} 条',[bookStats(book.id)?.count||0])}}</span></div><p class="notebook-time">{{bookStats(book.id)?.latest?t('最近记录')+' · '+formatTime(bookStats(book.id)!.latest):t('从第一条记录开始')}}</p></button>
          <div class="notebook-actions">
            <el-button v-if="book.id==='0'&&can('notebooks:create')&&can('notebooks:update')&&can('notes:move')" link type="primary" @click="editBook(book)"><AppIcon name="edit" :size="16"/>{{t('转为便签本')}}</el-button>
            <template v-if="book.id!=='0'">
              <el-tag v-if="book.id===currentDefault" size="small">{{t('默认便签本')}}</el-tag>
              <el-button v-if="!owner&&book.id!==fixedDefault" link type="success" @click="setDefault(book)"><AppIcon name="check" :size="16"/>{{t('设为默认')}}</el-button>
              <el-button v-if="ownBook(book)&&can('notebooks:update')" link type="primary" @click="editBook(book)"><AppIcon name="edit" :size="16"/>{{t('编辑')}}</el-button>
              <el-button v-if="ownBook(book)&&!book.isShared&&can('notebooks:delete')" link type="danger" :disabled="!!bookStats(book.id)?.count||bookBusy" @click="deleteBook(book)"><AppIcon name="delete" :size="16"/>{{t('删除')}}</el-button>
            </template>
          </div>
        </article>
        <button v-if="can('notes:read')" class="notebook-all" @click="enterBook(null)"><AppIcon name="notes" :size="28" /><h3>{{t('全部便签')}}</h3><p>{{t('共 {0} 条',[noteCount])}}</p><span>{{t('跨便签本查找所有记录')}} →</span></button>
      </div>
    </section>
    <template v-else-if="!shelf">
    <header class="note-workspace-heading"><h1>{{t('我的便签')}}</h1><el-button v-if="can('notes:create')" type="success" class="action-create" @click="newNote"><AppIcon name="plus" :size="16" />{{t('记一笔')}}</el-button><el-button v-if="!owner&&can('notebooks:read')" plain @click="router.push({name:'notebooks',query:{mode:'sharing'}})"><AppIcon name="permissions" :size="16"/>{{t('共同便签')}}</el-button></header>
    <div class="notes-layout"><aside class="notes-sidebar"><div class="notes-nav-label">{{t('我的记录')}}</div><button v-for="item in filterOptions" :key="item.key" :class="{active:filter===item.key&&!tag}" @click="selectFilter(item.key)"><AppIcon :name="item.icon" :size="15" /><span>{{t(item.label)}}</span></button><div class="notes-nav-label tag-label">{{t('按标签浏览')}}</div><button v-for="value in tags" :key="value" :class="{active:tag===value}" @click="selectTag(value)"><span class="tag-hash">#</span><span>{{tagLabel(value)}}</span></button><p v-if="!tags.length" class="notes-no-tags">{{t('写下第一条带标签的便签')}}</p><div class="notes-private"><AppIcon name="permissions" :size="13" />{{t('按便签本权限访问')}}</div></aside>
      <div class="notes-main">
        <FieldQuery v-if="singleOrganization" :key="viewerKey" :refresh-key="queryKey" :fields="queryFields" :initial-filters="appliedFilters" :default-count="1" preference-key="personal-notes" consumer="notes" action="read" @search="search" @reset="owner=null;fromDay='';toDay='';filter='all';sort='new'">
          <template #conditions><PersonalViewer resource="notes" /><div class="query-field"><span class="query-field-label">{{t('所属便签本')}}</span><el-select :model-value="notebookId??''" class="notebook-switch" :aria-label="t('所属便签本')" @change="enterBook($event||null)"><el-option value="" :label="t('全部便签')"/><el-option v-for="book in notebooks" :key="book.id" :value="book.id" :label="book.name"/></el-select></div></template>
          <template #actions><RefreshButton class="action-refresh" :loading="loading" :disabled="!singleOrganization"  :aria-label="t('刷新列表')" @click="refreshNotes" /><el-button class="action-import" v-if="can('notes:import')" type="warning" :disabled="!singleOrganization||transferBusy" @click="importVisible=true"><AppIcon name="upload" :size="16" />{{t('导入')}}</el-button><el-button class="action-export" v-if="can('notes:export')" type="success" :disabled="!singleOrganization||transferBusy" @click="exportQuery"><AppIcon name="download" :size="16" />{{t('导出')}}</el-button></template>
        </FieldQuery>
        <div class="note-list-filters"><NoteDates v-model:start="fromDay" v-model:end="toDay" @change="changeDates" /><el-button :type="filter==='pinned'?'warning':'default'" plain @click="togglePinned"><AppIcon name="check" :size="16"/>{{t('只看置顶')}}</el-button></div>
        <section v-if="singleOrganization&&can('notes:read')" class="pinned-notes" :aria-busy="pinnedLoading" :aria-label="t('置顶便签')" @focusin="pinnedFocus=true" @focusout="pinnedFocus=false">
          <header>
            <span><AppIcon name="notes" :size="16" />{{t('置顶便签')}}</span>
            <el-button v-if="pinnedNotes.length>1" text size="small" @click="rotation=!rotation">
              <AppIcon :name="rotation?'pause':'play'" :size="14" />{{t(rotation?'暂停轮播':'播放轮播')}}
            </el-button>
          </header>
          <div class="pinned-notes-body">
          <ElCarousel v-if="pinnedNotes.length&&!pinnedError" height="128px" :autoplay="rotation&&!pinnedFocus&&pinnedNotes.length>1" :interval="4000" :arrow="pinnedNotes.length>1?'hover':'never'" :indicator-position="pinnedNotes.length>1?undefined:'none'">
            <ElCarouselItem v-for="note in pinnedNotes" :key="note.id">
              <button type="button" class="pinned-note-content" @click="open(note)">
                <strong>{{note.title||t('未命名便签')}}</strong>
                <span>{{summary(note.content)||(note.attachments.length?t('有附件的便签'):t('暂无正文'))}}</span>
              </button>
            </ElCarouselItem>
          </ElCarousel>
          <div v-else class="pinned-notes-status" role="status">{{pinnedError||(pinnedLoading?t('正在加载…'):t('暂无置顶便签'))}}</div>
          </div>
        </section>
        <div class="notes-list-toolbar"><h2>{{listTitle}}</h2><el-select v-model="sort" class="notes-sort" :aria-label="t('排序方式')" @change="resizePage"><el-option value="new" :label="t('最新记录')" /><el-option value="old" :label="t('最早记录')" /></el-select></div>
      <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
      <div class="content-card notes-cards-panel">
        <div v-loading="loading||opening" class="notes-results">
          <div v-if="items.length" class="notes-grid"><article v-for="note in items" :key="note.id" class="personal-note-card" :class="{pinned:note.isPinned}">
            <div class="personal-note-meta"><span>{{formatTime(note.createdAt)}}</span><span v-if="note.isPinned" class="note-pin">{{t('置顶')}}</span></div>
            <button class="personal-note-open" @click="openEntry(note)"><h3>{{note.title||t('未命名便签')}}</h3><p>{{summary(note.content)||t('一份值得留存的附件')}}</p><NoteCover v-if="cover(note)" :file="cover(note)!" /></button>
            <button v-if="note.attachments.length" class="personal-note-attachment" @click="open(note)"><AppIcon name="upload" :size="14" /><span>{{note.attachments[0]?.fileName}}</span><small v-if="note.attachments.length>1">+{{note.attachments.length-1}}</small></button>
            <div class="personal-note-bottom"><button v-for="value in note.tags" :key="value" class="note-tag" @click="selectTag(value)"># {{tagLabel(value)}}</button><el-button class="action-view" link type="primary" @click="open(note)"><AppIcon name="arrow" :size="16" />{{t('展开阅读')}}</el-button></div>
          </article></div><el-empty v-else-if="!loading" :description="t(error?'数据暂不可用':'暂无数据，试试新增或调整查询条件')" :image-size="75" />
       </div>
        <div v-if="items.length<total" class="table-footer"><button ref="sentinel" class="notes-more" :disabled="loading" @click="loadMore(true)">{{t(loading?'正在加载':'加载更多')}}</button></div>
      </div>
      </div>
    </div>
    </template>
    <el-dialog v-model="bookDialog" :title="t(bookDraft?'编辑便签本':'新增便签本')" width="440px" append-to-body>
      <el-form label-position="top"><el-form-item :label="t('便签本名称')"><el-input v-model="bookName" maxlength="80" :placeholder="t('请填写便签本名称')"/></el-form-item><el-form-item :label="t('图标')"><el-select v-model="bookIcon"><el-option v-for="icon in notebookIcons" :key="icon.id" :value="icon.id" :label="t(icon.label)"><AppIcon :name="icon.icon" :size="16"/> {{t(icon.label)}}</el-option></el-select></el-form-item></el-form>
      <p v-if="bookDraft?.id==='0'">{{t('现有未归类便签会一起移入新便签本。')}}</p>
      <template #footer><el-button @click="bookDialog=false"><AppIcon name="close" :size="16"/>{{t('取消')}}</el-button><el-button type="primary" :loading="bookBusy" :disabled="!bookName.trim()" @click="saveBook"><AppIcon name="check" :size="16"/>{{t('保存')}}</el-button></template>
    </el-dialog>
    <el-dialog :model-value="!!reading" :title="t('便签预览')" width="900px" append-to-body @update:model-value="!$event&&(reading=null)"><template v-if="reading"><div class="note-reading-header"><div class="notes-eyebrow">{{formatTime(reading.createdAt)}}</div><h1>{{reading.title||t('未命名便签')}}</h1><div class="note-reading-tags"><span v-for="value in reading.tags" :key="value" class="note-tag"># {{tagLabel(value)}}</span></div></div><NoteInlineBody :content="reading.content" :files="reading.attachments" /><div class="note-reading-files"><button v-for="attachment in reading.attachments" :key="attachment.id" @click="file=attachment"><AppIcon name="upload" :size="17" /><span>{{attachment.fileName}}<small>{{fileSize(attachment.length)}} · {{t(previewKind(attachment.fileName)==='download'?'下载文件':'点击预览')}}</small></span><AppIcon name="arrow" :size="14" /></button></div></template><template #footer><div v-if="reading" class="note-reading-footer"><el-button class="action-delete" v-if="can('notes:delete')" type="danger" plain @click="remove(reading)"><AppIcon name="delete" :size="16" />{{t('删除')}}</el-button><span /><el-button v-if="can('notes:move')&&!notebooks.some(book=>book.id===reading?.notebookId&&book.isShared)" class="action-edit" @click="moveTarget=reading.notebookId;moveVisible=true"><AppIcon name="arrow" :size="16" />{{t('移动到便签本')}}</el-button><el-button class="action-export" v-if="can('notes:export')" @click="exportNote(reading)"><AppIcon name="download" :size="16" />{{t('导出 Markdown')}}</el-button><el-button class="action-edit" v-if="can('notes:update')" type="primary" @click="edit(reading)"><AppIcon name="edit" :size="16" />{{t('编辑便签')}}</el-button></div></template></el-dialog>
    <el-dialog v-model="moveVisible" :title="t('移动到便签本')" width="420px" append-to-body :close-on-click-modal="false"><DorpSelect v-if="moveVisible" v-model="moveTarget" resource="note-notebooks" consumer="notes" action="move" style="width:100%" /><template #footer><el-button class="action-close" :disabled="bookBusy" @click="moveVisible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="bookBusy" :disabled="!moveTarget||moveTarget===reading?.notebookId" @click="moveNote"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template></el-dialog>
    <ImportDialog v-if="can('notes:import')" :key="queryKey" v-model="importVisible" :module="importModule" :download-template="downloadTemplate" :import-file="importWorkbook" hint="" />
    <NoteAttachmentPreview v-model="file" />
  </section>
</template>
<style scoped>
.notes-record-actions{display:flex;align-items:center;gap:12px;flex-wrap:wrap;margin-left:0}.notes-record-actions>.el-button{margin:0}.notes-record-actions .notebook-switch{width:190px}.notes-record-actions :deep(.el-select__wrapper){border-radius:8px}

.notebook-switch{width:210px;max-width:100%}.notebook-open:disabled{cursor:default}.note-reading-footer{flex-wrap:wrap}.shelf-toolbar{display:flex;justify-content:space-between;align-items:center;gap:16px;margin:8px 0 26px}.shelf-toolbar h2{font-size:19px;font-weight:550;margin:0 0 8px}.shelf-toolbar p{font-size:12px;color:var(--el-text-color-secondary);margin:0}.shelf-actions{display:flex;align-items:center;gap:16px}.shelf-actions .el-button{margin:0}.notebook-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(245px,1fr));gap:26px;margin-top:20px}.notebook-card{--book-color:#527665;--book-tint:#e5eee7;padding:16px 16px 0;border:1px solid var(--el-border-color-lighter);border-radius:16px;background:var(--el-bg-color);min-width:0;transition:transform .2s,box-shadow .2s}.notebook-card:hover{transform:translateY(-4px);box-shadow:0 12px 30px #2545340d}.notebook-tone-1{--book-color:#8d7558;--book-tint:#f1e9dd}.notebook-tone-2{--book-color:#657e96;--book-tint:#e5edf4}.notebook-tone-3{--book-color:#8c7087;--book-tint:#efe6ed}.notebook-open{display:block;width:100%;padding:0;border:0;background:transparent;color:inherit;cursor:pointer;text-align:left}.notebook-cover{height:210px;box-sizing:border-box;position:relative;overflow:hidden;padding:28px 28px 24px 34px;border-radius:5px 12px 12px 5px;background:linear-gradient(115deg,var(--book-tint),color-mix(in srgb,var(--book-tint) 60%,var(--el-bg-color)));color:var(--book-color);box-shadow:inset -5px 0 0 #ffffff50,0 5px 10px #263c2d06}.notebook-spine{position:absolute;left:10px;top:0;bottom:0;border-left:1px solid #ffffff80;border-right:1px solid #00000008;width:3px}.notebook-number{display:block;font-size:10px;letter-spacing:3px;opacity:.65}.notebook-cover-title{display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;font-size:24px;line-height:1.5;font-weight:550;margin-top:22px;padding-right:10px;overflow-wrap:anywhere}.notebook-cover-line{display:block;width:30px;border-top:2px solid currentColor;margin:15px 0 11px;opacity:.45}.notebook-cover-caption{font-size:10px;opacity:.75}.notebook-bookmark{position:absolute;right:24px;top:0;width:13px;height:39px;background:var(--book-color);opacity:.55;clip-path:polygon(0 0,100% 0,100% 100%,50% 80%,0 100%)}.notebook-caption{display:flex;justify-content:space-between;align-items:baseline;gap:12px;margin:20px 2px 9px}.notebook-caption h3{font-size:15px;font-weight:550;margin:0;overflow-wrap:anywhere}.notebook-caption>span{font-size:11px;color:var(--el-text-color-secondary);flex-shrink:0}.notebook-time{font-size:10px;color:var(--el-text-color-placeholder);margin:0 2px 15px;line-height:1.7}.notebook-actions{min-height:40px;display:flex;align-items:center;justify-content:flex-end;gap:12px;border-top:1px solid var(--el-border-color-extra-light)}.notebook-actions>span{margin-right:auto;color:var(--el-text-color-placeholder);font-size:10px}.notebook-all{border:1px dashed var(--el-border-color);border-radius:16px;background:var(--el-fill-color-extra-light);color:var(--note-green);min-height:330px;display:flex;flex-direction:column;justify-content:center;align-items:center;cursor:pointer;padding:25px}.notebook-all:hover{border-color:var(--note-green)}.notebook-all h3{font-size:17px;font-weight:500;margin:20px 0 0}.notebook-all p{font-size:12px;color:var(--el-text-color-secondary)}.notebook-all span{font-size:11px;margin-top:12px}.notebook-open:focus-visible,.notebook-all:focus-visible{outline:2px solid var(--note-green);outline-offset:5px}@media(prefers-reduced-motion:reduce){.notebook-card{transition:none}.notebook-card:hover{transform:none}}

.daily-notes{--note-green:#416d55;max-width:1680px;margin:0 auto;padding:8px 0 30px}.notes-welcome{display:flex;align-items:center;justify-content:space-between;gap:25px;margin:0 0 28px}.notes-eyebrow{font-size:10px;color:#8a9c7d;letter-spacing:2px}.notes-welcome h1{font-weight:550;letter-spacing:1px;font-size:31px;margin:12px 0;color:var(--el-text-color-primary)}.notes-welcome p{font-size:12px;color:var(--el-text-color-secondary);line-height:1.9;margin:0}.notes-date{display:flex;gap:14px;align-items:center;border-left:1px solid var(--el-border-color);padding-left:24px}.notes-date strong{font-size:44px;font-weight:400;letter-spacing:-2px;color:#617951}.notes-date>div{font-size:12px}.notes-date small{display:block;font-size:10px;margin-top:9px;color:var(--el-text-color-secondary)}.notes-layout{display:grid;grid-template-columns:170px minmax(0,1fr);gap:28px}.notes-sidebar{padding:6px 0;min-width:0}.notes-nav-label{color:var(--el-text-color-placeholder);font-size:10px;letter-spacing:1px;padding:0 12px 12px}.notes-sidebar>button{display:flex;gap:10px;align-items:center;width:100%;padding:12px 13px;border:0;background:transparent;border-radius:8px;margin-bottom:5px;text-align:left;font-size:12px;color:var(--el-text-color-secondary);cursor:pointer;overflow-wrap:anywhere}.notes-sidebar>button:hover,.notes-sidebar>button.active{color:#486d3c;background:#eaf0e5}.tag-label{margin-top:25px}.tag-hash{font-size:16px;color:#9cb18e}.notes-no-tags{font-size:10px;color:var(--el-text-color-placeholder);padding:0 12px;line-height:1.8}.notes-private{border-top:1px solid var(--el-border-color-lighter);margin:25px 8px 0;padding-top:18px;font-size:9px;line-height:1.7;color:#9ca58f;display:flex;gap:6px;align-items:center}.notes-main{min-width:0}.notes-list-toolbar{display:flex;justify-content:space-between;gap:14px;align-items:center;margin-bottom:21px;flex-wrap:wrap}.notes-list-toolbar h2{font-size:16px;font-weight:550;margin:0;white-space:nowrap}.notes-list-toolbar h2 small{font-size:10px;font-weight:400;color:var(--el-text-color-placeholder);margin-left:9px}.notes-results{min-height:270px}.note-tag{background:#edf3e6;color:#8a9e76;font-size:9px;border:0;padding:4px 7px;border-radius:4px;cursor:pointer;overflow-wrap:anywhere}.notes-endline{text-align:center;color:var(--el-text-color-placeholder);font-size:11px;letter-spacing:1px;margin-top:35px}.note-reading-header{margin-bottom:26px}.note-reading-header h1{font-size:28px;font-weight:550;margin:16px 0;overflow-wrap:anywhere}.note-reading-tags{display:flex;gap:7px}.note-reading-files{display:flex;flex-direction:column;gap:10px;margin-top:26px}.note-reading-files button{display:flex;gap:13px;align-items:center;border:1px solid var(--el-border-color-lighter);border-radius:9px;padding:14px;background:var(--el-fill-color-extra-light);cursor:pointer;text-align:left;color:var(--el-text-color-regular)}.note-reading-files button>span{flex:1;overflow-wrap:anywhere;font-size:13px}.note-reading-files small{display:block;font-size:10px;color:var(--el-text-color-secondary);margin-top:5px}.note-reading-footer{display:flex;gap:8px}.note-reading-footer>span{flex:1}.note-reading-footer .el-button+.el-button{margin-left:0}@media(max-width:1450px){.notes-layout{gap:22px;grid-template-columns:155px minmax(0,1fr)}}
.notes-table-card{padding:0;background:transparent;border:0;box-shadow:none}.notes-table-card .table-footer{padding:16px 0;gap:12px;flex-wrap:wrap}.notes-table-card .el-pagination{max-width:100%;overflow-x:auto}.notes-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px;align-items:start}.personal-note-card{border:1px solid var(--el-border-color-lighter);border-radius:12px;padding:20px;background:var(--el-bg-color);min-width:0;transition:box-shadow .2s,border-color .2s}.personal-note-card:hover{border-color:#bdcfb2;box-shadow:0 6px 24px #2c4e2908}.personal-note-card.pinned{background:color-mix(in srgb,#dce8b6 14%,var(--el-bg-color));border-color:#dfe7cd}.personal-note-meta{display:flex;justify-content:space-between;gap:8px;font-size:11px;color:var(--el-text-color-secondary);margin-bottom:16px}.note-pin{color:var(--note-green)}.personal-note-open{display:block;width:100%;border:0;background:transparent;padding:0;text-align:left;cursor:pointer;color:inherit}.personal-note-open h3{font-size:17px;font-weight:550;margin:0 0 12px;overflow-wrap:anywhere}.personal-note-open p{font-size:12px;line-height:1.9;color:var(--el-text-color-secondary);display:-webkit-box;-webkit-line-clamp:5;-webkit-box-orient:vertical;overflow:hidden;white-space:pre-wrap;overflow-wrap:anywhere;min-height:68px;margin:0}.personal-note-attachment{display:flex;align-items:center;gap:8px;width:100%;border:1px solid var(--el-border-color-lighter);border-radius:7px;background:var(--el-fill-color-extra-light);padding:10px;margin-top:14px;font-size:11px;color:var(--el-text-color-secondary);cursor:pointer}.personal-note-attachment span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1;text-align:left}.personal-note-bottom{display:flex;align-items:center;gap:6px;flex-wrap:wrap;border-top:1px solid var(--el-border-color-extra-light);padding-top:12px;margin-top:18px}.personal-note-bottom>.el-button{margin-left:auto}.personal-note-bottom .note-tag{font-size:11px}.notes-main .field-query{background:var(--el-bg-color);border-color:var(--el-border-color-lighter)}@media(max-width:1450px){.notes-grid{grid-template-columns:repeat(2,minmax(0,1fr))}}
.notes-sort{width:140px}

.pinned-notes{margin:0 0 14px;border:1px solid var(--el-color-warning-light-7);border-radius:14px;background:var(--el-color-warning-light-9);padding:12px 16px 0;min-width:0}
.pinned-notes>header,.pinned-notes>header>span{display:flex;align-items:center;gap:8px}
.pinned-notes>header{justify-content:space-between;height:30px;color:var(--el-text-color-regular);font-weight:600}
.pinned-notes-body{height:128px;overflow:hidden}
.pinned-notes-status{height:100%;box-sizing:border-box;display:grid;align-content:center;padding:12px 36px;color:var(--el-text-color-regular);overflow:auto;overflow-wrap:anywhere}
.pinned-note-content{display:flex;flex-direction:column;justify-content:center;gap:8px;text-align:left;cursor:pointer;width:100%;height:100%;padding:10px 36px 24px;box-sizing:border-box;border:0;background:none;color:var(--el-text-color-primary)}
.pinned-note-content strong,.pinned-note-content span{display:-webkit-box;-webkit-box-orient:vertical;overflow:hidden;overflow-wrap:anywhere}
.pinned-note-content strong{-webkit-line-clamp:1;font-size:16px}
.pinned-note-content span{-webkit-line-clamp:3;line-height:1.6;color:var(--el-text-color-regular)}
.pinned-note-content:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:-2px;border-radius:8px}

.note-workspace-heading,.note-list-filters{display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap;margin-bottom:16px}
.note-workspace-heading h1{margin:0;font-size:26px}.notes-more,.notebook-share-card{cursor:pointer;border:1px solid var(--el-border-color-light);background:var(--el-fill-color-light);border-radius:10px;padding:10px 16px;color:var(--el-text-color-primary)}
.notebook-share-card{display:flex;align-items:center;gap:12px;justify-content:center;min-height:120px;font-weight:600}.notebook-actions{flex-wrap:wrap}
@media(max-width:800px){.notes-layout{grid-template-columns:1fr}.notes-sidebar{display:none}.notes-grid{grid-template-columns:1fr}}
</style>
