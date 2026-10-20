<!-- 个人便签历史列表与只读版本阅读 -->
<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { notesApi, fileSize, type NoteHistory, type NoteHistoryDetail, type NoteOperation } from '@/api/Personal/Notes/notes'
import type { FieldDefinition, FieldFilter } from '@/api/common/admin'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'
import { language, t } from '@/i18n'
import FieldQuery from '@/components/common/resource/FieldQuery.vue'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import NoteBody from '@/components/common/content/RichTextBody.vue'
import PersonalViewer from '@/components/Personal/PersonalViewer.vue'
import { personalOwners } from '@/api/Personal/personal-access'

const route=useRoute(),router=useRouter(),auth=useAuthStore()
const single=computed(()=>selectedOrganizationIds.value.length===1)
const noteId=computed(()=>typeof route.query.noteId==='string'&&/^[1-9]\d*$/.test(route.query.noteId)?route.query.noteId:null)
const rows=ref<NoteHistory[]>([]),total=ref(0),page=ref(1),pageSize=ref(Math.min(20,auth.settings?.maxPageSize||20))
const pageSizes=computed(()=>[...new Set([pageSize.value,10,20,50,60].filter(value=>value<=Math.min(60,auth.settings?.maxPageSize||60)))].sort((a,b)=>a-b))
const filters=ref<FieldFilter[]>([]),loading=ref(false),error=ref(''),reading=ref<NoteHistoryDetail|null>(null),opening=ref(false)
const labels:Record<NoteOperation,string>={create:'新增',update:'修改',move:'移动',delete:'删除',import:'导入',baseline:'原有版本'}
const fields:FieldDefinition[]=[
  {key:'title',label:'便签标题',type:'text',searchable:true,importable:false},
  {key:'notebookName',label:'便签本名称',type:'text',searchable:true,importable:false},
  {key:'operation',label:'操作类型',type:'text',searchable:true,importable:false,choices:Object.entries(labels).map(([value,label])=>({value,label}))},
  {key:'createdAt',label:'记录时间',type:'date',searchable:true,importable:false},
]
const queryKey=computed(()=>selectedOrganizationIds.value.join(',')+':'+personalOwners.notes.value+':'+(noteId.value||'all'))
let abort:AbortController|undefined,detailAbort:AbortController|undefined,revision=0
// 统一使用当前语言和本地时区阅读服务端 UTC 时间
function time(value:string){return new Date(value).toLocaleString(language.value,{year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',second:'2-digit',hour12:false})}
// 默认便签本显示系统翻译 自定义便签本名称保留原值
function bookName(row:NoteHistory){return row.notebookId==='0'?t('默认便签本'):row.notebookName}
// 历史查询与单条便签入口共用分页和取消机制
async function load(){
  abort?.abort();const version=++revision
  if(!single.value){rows.value=[];total.value=0;loading.value=false;return}
  const request=new AbortController();abort=request;loading.value=true;error.value=''
  const query=new URLSearchParams({page:String(page.value),pageSize:String(pageSize.value),filters:JSON.stringify(filters.value)})
  if(noteId.value)query.set('noteId',noteId.value)
  try{const result=await notesApi.history(query,request.signal);if(version!==revision)return;rows.value=result.items;total.value=result.total}
  catch(cause){if(version===revision&&!request.signal.aborted)error.value=cause instanceof Error?cause.message:t('历史读取失败')}
  finally{if(version===revision)loading.value=false}
}
// 提交通用查询组件的条件并回到第一页
function search(value:FieldFilter[]){filters.value=value;page.value=1;void load()}
// 改变每页条数后从第一页开始
function resize(){page.value=1;void load()}
// 完整正文按需读取 关闭窗口或切换组织后丢弃旧响应
async function view(row:NoteHistory){
  detailAbort?.abort();const request=new AbortController();detailAbort=request;opening.value=true;reading.value=null
  try{const result=await notesApi.historyDetail(row.id,request.signal);if(!request.signal.aborted&&request===detailAbort)reading.value=result}
  catch(cause){if(!request.signal.aborted)error.value=cause instanceof Error?cause.message:t('历史读取失败')}
  finally{if(request===detailAbort)opening.value=false}
}
// 清除单条便签约束 返回全部历史
function allHistory(){void router.push({name:'note-history'})}
// 从历史进入该便签的全部版本 包含其删除记录
function noteHistory(row:NoteHistory){void router.push({name:'note-history',query:{noteId:row.noteId}})}
// 切换组织或便签约束时重置条件并撤销详情请求
watch(queryKey,()=>{detailAbort?.abort();opening.value=false;reading.value=null;filters.value=[];page.value=1;rows.value=[];total.value=0;void load()},{immediate:true})
onBeforeUnmount(()=>{revision++;abort?.abort();detailAbort?.abort()})
</script>

<template>
  <section class="note-history-page page-list-layout">
    <header class="history-header">
      <div><span class="history-eyebrow">{{t('个人便签')}} / {{t('历史记录')}}</span><h1>{{t('每一次记录，都有迹可循。')}}</h1><p>{{t('查看便签的新建、修改、移动与删除，以及当时的完整内容。')}}</p></div>
      <div class="history-mark" aria-hidden="true"><AppIcon name="note-history" :size="31" /></div>
    </header>
    <PersonalViewer resource="notes" />
    <el-alert v-if="!single" :title="t('请先选择一个组织再执行此操作')" type="info" :closable="false" show-icon />
    <div v-if="noteId" class="history-context"><span>{{t('正在查看单条便签的历史')}}</span><el-button class="action-view" link type="primary" @click="allHistory">{{t('查看全部历史')}}</el-button></div>
    <FieldQuery :key="queryKey" :fields="fields" :available-fields="fields" :default-count="3" preference-key="personal-note-history" @search="search"><template #actions><el-button class="action-refresh icon-button" type="info" :disabled="!single" :loading="loading" :aria-label="t('刷新列表')" @click="load"><AppIcon name="refresh" :size="17" /></el-button></template></FieldQuery>
    <div class="content-card resource-table-card history-table-card">
      <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
      <el-table v-loading="loading||opening" :data="rows" row-key="id" :empty-text="t(error?'数据暂不可用':'暂无历史记录')" stripe>
        <el-table-column :label="t('便签标题')" min-width="220" show-overflow-tooltip><template #default="{row}"><span class="history-note-title">{{row.title||t('未命名便签')}}</span></template></el-table-column>
        <el-table-column :label="t('便签本名称')" min-width="160" show-overflow-tooltip><template #default="{row}">{{bookName(row)}}</template></el-table-column>
        <el-table-column :label="t('操作类型')" width="120"><template #default="{row}"><span class="history-operation" :class="'operation-'+row.operation"><i />{{t(labels[row.operation as NoteOperation])}}</span></template></el-table-column>
        <el-table-column :label="t('记录时间')" min-width="180"><template #default="{row}">{{time(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="180" fixed="right"><template #default="{row}"><el-button class="action-view" link type="primary" @click="view(row)">{{t('查看版本')}}</el-button><el-button v-if="!noteId" class="action-view" link type="primary" @click="noteHistory(row)">{{t('全部版本')}}</el-button></template></el-table-column>
      </el-table>
      <div class="table-footer"><span>{{t('共 {0} 条',[total.toLocaleString()])}}</span><el-pagination v-model:current-page="page" v-model:page-size="pageSize" :page-sizes="pageSizes" :total="total" layout="sizes, prev, pager, next, jumper" @size-change="resize" @current-change="load" /></div>
    </div>
    <p class="history-footnote">{{t('历史从功能启用后开始记录；已有便签首次变更时保留原有版本，更早的修改过程不补录。')}}</p>
    <el-dialog :model-value="!!reading" :title="t('历史版本')" width="900px" append-to-body @update:model-value="!$event&&(reading=null)">
      <template v-if="reading">
        <div class="history-version-meta"><el-tag effect="plain">{{t(labels[reading.operation])}}</el-tag><span>{{time(reading.createdAt)}}</span><span>{{bookName(reading)}}</span></div>
        <h2 class="history-version-title">{{reading.title||t('未命名便签')}}</h2>
        <p v-if="reading.operation==='move'" class="history-move-line">{{reading.previousNotebookName||t('默认便签本')}} <span>→</span> {{bookName(reading)}}</p>
        <div class="history-tags"><el-tag v-if="reading.isPinned" type="warning" size="small">{{t('置顶')}}</el-tag><el-tag v-for="tag in reading.tags" :key="tag" size="small" type="info"># {{tag}}</el-tag></div>
        <p class="history-version-time">{{t('内容版本时间')}} · {{time(reading.versionAt)}}</p>
        <NoteBody :content="reading.content" />
        <div v-if="reading.attachments.length" class="history-attachments"><h3>{{t('当时的附件')}}</h3><div v-for="(file,index) in reading.attachments" :key="index"><AppIcon name="attachment" :size="16" /><span>{{file.fileName}}</span><small>{{fileSize(String(file.length))}}</small></div></div>
      </template>
      <template #footer><el-button class="action-view" @click="reading=null">{{t('关闭')}}</el-button></template>
    </el-dialog>
  </section>
</template>

<style scoped>
.note-history-page{max-width:1680px;margin:0 auto;padding:8px 0 24px}.history-header{display:flex;justify-content:space-between;align-items:center;gap:20px;margin-bottom:26px}.history-eyebrow{font-size:10px;letter-spacing:2px;color:#8a9c7d}.history-header h1{font-size:28px;font-weight:550;letter-spacing:1px;margin:12px 0}.history-header p{font-size:12px;color:var(--el-text-color-secondary);line-height:1.9;margin:0}.history-mark{width:66px;height:66px;flex-shrink:0;display:grid;place-items:center;border-radius:20px;background:color-mix(in srgb,#8aab86 12%,var(--el-bg-color));color:#688368}.history-context{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:12px 16px;margin-bottom:16px;border:1px solid var(--el-border-color-lighter);border-radius:10px;background:var(--el-bg-color);font-size:12px;color:var(--el-text-color-secondary)}.history-note-title{font-weight:500}.history-operation{display:inline-flex;align-items:center;gap:7px;font-size:12px;color:var(--el-text-color-secondary)}.history-operation i{width:6px;height:6px;border-radius:50%;background:#93a59b}.operation-create i,.operation-import i{background:#719b7c}.operation-update i{background:#6d90b5}.operation-move i{background:#b29467}.operation-delete i{background:#c18480}.history-footnote{font-size:11px;color:var(--el-text-color-placeholder);line-height:1.9;margin:18px 0 0}.history-version-meta{display:flex;gap:12px;align-items:center;flex-wrap:wrap;font-size:12px;color:var(--el-text-color-secondary)}.history-version-title{font-size:27px;font-weight:550;overflow-wrap:anywhere;margin:22px 0 14px}.history-move-line{font-size:12px;color:var(--el-text-color-secondary);overflow-wrap:anywhere}.history-move-line span{margin:0 10px;color:#8a9c7d}.history-tags{display:flex;flex-wrap:wrap;gap:7px}.history-version-time{font-size:11px;color:var(--el-text-color-placeholder);border-bottom:1px solid var(--el-border-color-lighter);padding-bottom:18px;margin:18px 0}.history-attachments{border-top:1px solid var(--el-border-color-lighter);margin-top:24px;padding-top:8px}.history-attachments h3{font-size:13px;font-weight:500}.history-attachments>div{display:flex;align-items:center;gap:10px;padding:11px 12px;border-radius:7px;background:var(--el-fill-color-extra-light);margin-top:8px;font-size:12px}.history-attachments span{flex:1;overflow-wrap:anywhere}.history-attachments small{color:var(--el-text-color-secondary)}.history-table-card .table-footer{flex-wrap:wrap;gap:12px}.history-table-card .el-pagination{max-width:100%;overflow:auto}@media(max-width:680px){.history-header h1{font-size:23px}.history-mark{display:none}.history-header{margin-bottom:20px}.history-context{flex-wrap:wrap}.history-version-title{font-size:22px}}
</style>
