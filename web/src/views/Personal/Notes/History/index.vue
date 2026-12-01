<!-- 页面路由 /personal/notes/history
后端目录 api/Domains/Personal/Notes/History
共用业务目录 api/Domains/Personal/Notes/Shared 前端共用组件 web/src/views/Personal/Notes/Shared
数据表 personal_note_history
实体 PersonalNoteHistory
DTO 文件 NotesDto
-->
<!-- 个人便签历史使用公共查询列表及只读版本详情 -->
<script setup lang="ts">
import { computed, h, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElButton } from 'element-plus'
import { notesApi, fileSize, type NoteHistory, type NoteHistoryDetail, type NoteOperation, type Notebook } from '@/api/Personal/Notes/notes'
import type { FieldDefinition, Row } from '@/api/Common/admin'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import { language, t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import NoteBody from '@/components/Common/Content/RichTextBody.vue'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import { personalOwners, canPersonal } from '@/api/Personal/Shared/personal-access'
import NoteDates from '../Shared/NoteDates.vue'
import { applyNoteDates } from '../Shared/noteDates'
import { chosenNoteBook } from '../Shared/noteBookChoice'
import { useAuthStore } from '@/stores/auth'

const route=useRoute(),router=useRouter()
const single=computed(()=>selectedOrganizationIds.value.length===1)
const noteId=computed(()=>typeof route.query.noteId==='string'&&/^[1-9]\d*$/.test(route.query.noteId)?route.query.noteId:null)
const labels:Record<NoteOperation,string>={create:'新增',update:'修改',move:'移动',delete:'删除',import:'导入',baseline:'原有版本'}
const auth=useAuthStore()
const books=ref<Notebook[]>([]), notebookId=ref(''), fromDay=ref(''),toDay=ref('')
let booksVersion=0
const fields:FieldDefinition[]=[
  {key:'keyword',label:'搜索标题、正文或标签',type:'text',searchable:true,importable:false},
  {key:'title',label:'便签标题',type:'text',searchable:true,importable:false},
  {key:'notebookName',label:'便签本名称',type:'text',searchable:true,importable:false},
  {key:'operation',label:'操作类型',type:'text',searchable:true,importable:false},
  {key:'createdAt',label:'记录时间',type:'date',searchable:true,importable:false},
]
const module:Module={resource:'note-history',title:'历史记录',description:'',group:'个人空间',readonly:true,
  queryFields:[{key:'keyword'}],
  fields:[{key:'operation',label:'操作类型',type:'dorp',dorp:'dictionary:personal_note_operation'}],
  columns:[{key:'title',label:'便签标题',width:260},{key:'notebookName',label:'便签本名称',width:180},
    {key:'operation',label:'操作类型',width:120},{key:'createdAt',label:'记录时间',format:'date',width:190},
    {key:'versionAt',label:'内容版本时间',format:'date',width:190}]}
const queryKey=computed(()=>selectedOrganizationIds.value.join(',')+':'+personalOwners.notes.value+':'+(noteId.value||'all'))
let detailAbort:AbortController|undefined
// 时间展示复用当前语言与本地时区
function time(value:string){return new Date(value).toLocaleString(language.value,{year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',second:'2-digit',hour12:false})}
// 自定义名称保留原值 默认便签本按当前语言显示
function bookName(row:NoteHistory){return row.notebookId==='0'?t('默认便签本'):row.notebookName}
// 单条便签入口仅通过路由约束查询对象
function allHistory(){void router.push({name:'note-history'})}
// 从列表记录进入同一便签的全部历史版本
function noteHistory(row:Row){void router.push({name:'note-history',query:{noteId:String(row.noteId)}})}
const state:ReturnType<typeof useResourceList>=useResourceList(module,{
  organizationScope:false,
  appendPages:true,
  maxPageSize:12,
  detailFromServer:true,
  can:action=>single.value&&action==='read'&&canPersonal('notes','note-history:read'),
  requests:{
    fields:async()=>fields,
    page:async(query,signal)=>{
      if(!single.value)return{items:[],total:0,page:query.page,pageSize:query.pageSize}
      const filters=query.filters||[]
      const parameters=new URLSearchParams({page:String(query.page),pageSize:String(query.pageSize),filters:JSON.stringify(filters.filter(field=>field.field!=='keyword'))})
      const keyword=filters.find(field=>field.field==='keyword')?.values[0]
      if(keyword)parameters.set('keyword',keyword)
      if(notebookId.value)parameters.set('notebookId',notebookId.value)
      applyNoteDates(parameters,fromDay.value,toDay.value)
      if(noteId.value)parameters.set('noteId',noteId.value)
      const result=await notesApi.history(parameters,signal)
      return{...result,items:result.items.map(row=>({...row,__rowKey:row.id,title:row.title||t('未命名便签'),notebookName:bookName(row)})) as unknown as Row[]}
    },
    get:async id=>{detailAbort?.abort();detailAbort=new AbortController();return await notesApi.historyDetail(id,detailAbort.signal) as unknown as Row},
  },
  format:(value,column)=>column.key==='operation'?t(labels[String(value) as NoteOperation]):undefined,
  actions:row=>!noteId.value?[h(ElButton,{class:'action-view',link:true,type:'primary',onClick:()=>noteHistory(row)},()=>[h(AppIcon,{name:'settings',size:15}),t('全部版本')])]:[],
  actionWidth:110,
})
const reading=computed(()=>state.detailRecord.value as unknown as NoteHistoryDetail|null)
// 单条便签入口不跨查看对象沿用 避免用本人的便签标识查询其他成员
watch(personalOwners.notes,()=>{if(noteId.value)void router.replace({name:'note-history'})})
// 切换组织或查看对象时由公共列表撤销旧查询并重置分页
watch(queryKey,()=>{detailAbort?.abort();state.detailVisible.value=false;state.detailRecord.value=null;void state.reset()})
watch(queryKey,async()=>{
  const revision=++booksVersion
  books.value=[];notebookId.value='';fromDay.value='';toDay.value=''
  if(!single.value||!canPersonal('notes','notebooks:read'))return
  try{
    const result=await notesApi.notebooks()
    if(revision!==booksVersion)return
    books.value=result.books
    if(!noteId.value&&!personalOwners.notes.value){
      notebookId.value=chosenNoteBook(result.books,auth.profile?.user.id||'')||''
      if(notebookId.value)state.search()
    }
  }catch{/* 历史读取权限可独立于便签本权限 */}
},{immediate:true})
onBeforeUnmount(()=>{booksVersion++;detailAbort?.abort()})
</script>
<template>
  <ResourceList class="note-history-list" :state="state" fixed-query-fields append-pages @reset="personalOwners.notes.value=null;notebookId='';fromDay='';toDay=''">
    <template #query-conditions><PersonalViewer resource="notes" /><el-select v-model="notebookId" :aria-label="t('所属便签本')" @change="state.search()"><el-option value="" :label="t('全部便签本')"/><el-option v-for="book in books" :key="book.id" :value="book.id" :label="book.name"/></el-select></template>
    <template #context>
      <el-alert v-if="!single" :title="t('请先选择一个组织再执行此操作')" type="info" :closable="false" show-icon />
      <div class="history-context"><NoteDates v-model:start="fromDay" v-model:end="toDay" @change="state.search()" /></div>
      <div v-if="noteId" class="history-context"><span>{{t('正在查看单条便签的历史')}}</span><el-button class="action-history" link type="primary" @click="allHistory"><AppIcon name="logs" :size="16" />{{t('查看全部历史')}}</el-button></div>
    </template>
    <template #detail-dialog>
      <el-dialog v-model="state.detailVisible.value" :title="t('改动详情')" width="900px" append-to-body destroy-on-close>
      <template v-if="reading">
        <div class="history-version-meta"><el-tag effect="plain">{{t(labels[reading.operation])}}</el-tag><span>{{time(reading.createdAt)}}</span><span>{{bookName(reading)}}</span></div>
        <h2 class="history-version-title">{{reading.title||t('未命名便签')}}</h2>
        <p v-if="reading.operation==='move'" class="history-move-line">{{reading.previousNotebookName||t('默认便签本')}} <span>→</span> {{bookName(reading)}}</p>
        <div class="history-tags"><el-tag v-if="reading.isPinned" type="warning" size="small">{{t('置顶')}}</el-tag><el-tag v-for="tag in reading.tags" :key="tag" size="small" type="info"># {{tag}}</el-tag></div>
        <p class="history-version-time">{{t('内容版本时间')}} · {{time(reading.versionAt)}}</p>
        <div v-if="reading.changes?.length" class="history-changes">
          <section v-for="change in reading.changes" :key="change.field">
            <h3>{{t(change.field)}}</h3>
            <div class="history-change-values"><div><small>{{t('修改前')}}</small><p>{{change.before||t('空')}}</p></div><div><small>{{t('修改后')}}</small><p>{{change.after||t('空')}}</p></div></div>
          </section>
        </div>
        <p v-else-if="reading.changes">{{t('这一版本没有内容变化')}}</p>
        <template v-else><p v-if="['update','move','delete'].includes(reading.operation)">{{t('上一版本不可用，以下为当时保存的内容。')}}</p><NoteBody :content="reading.content||''" /></template>
        <div v-if="reading.attachments.length" class="history-attachments"><h3>{{t('当时的附件')}}</h3><div v-for="(file,index) in reading.attachments" :key="index"><AppIcon name="attachment" :size="16" /><span>{{file.fileName}}</span><small>{{fileSize(String(file.length))}}</small></div></div>
      </template>
      <template #footer><el-button class="action-close" @click="state.detailVisible.value=false"><AppIcon name="close" :size="16" />{{t('关闭')}}</el-button></template>
      </el-dialog>
    </template>
  </ResourceList>
</template>
<style scoped>
.note-history-list :deep(.row-actions){gap:18px}.note-history-list :deep(.row-actions .el-button+.el-button){margin-left:0}

.history-context{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:12px 20px;border-bottom:1px solid var(--el-border-color-lighter);font-size:12px;color:var(--el-text-color-secondary)}
.history-version-meta{display:flex;gap:12px;align-items:center;flex-wrap:wrap;font-size:12px;color:var(--el-text-color-secondary)}.history-version-title{font-size:27px;font-weight:550;overflow-wrap:anywhere;margin:22px 0 14px}.history-move-line{font-size:12px;color:var(--el-text-color-secondary);overflow-wrap:anywhere}.history-move-line span{margin:0 10px;color:#8a9c7d}.history-tags{display:flex;flex-wrap:wrap;gap:7px}.history-version-time{font-size:11px;color:var(--el-text-color-placeholder);border-bottom:1px solid var(--el-border-color-lighter);padding-bottom:18px;margin:18px 0}.history-attachments{border-top:1px solid var(--el-border-color-lighter);margin-top:24px;padding-top:8px}.history-attachments h3{font-size:13px;font-weight:500}.history-attachments>div{display:flex;align-items:center;gap:10px;padding:11px 12px;border-radius:7px;background:var(--el-fill-color-extra-light);margin-top:8px;font-size:12px}.history-attachments span{flex:1;overflow-wrap:anywhere}.history-attachments small{color:var(--el-text-color-secondary)}


.history-change-values{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}.history-change-values>div{padding:12px;border-radius:8px;background:var(--el-color-danger-light-9)}.history-change-values>div:last-child{background:var(--el-color-success-light-9)}.history-change-values p{white-space:pre-wrap;overflow-wrap:anywhere;margin:6px 0 0}
</style>
