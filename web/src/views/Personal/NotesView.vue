<!-- 每日便签 卡片列表与独立阅读预览 -->
<script setup lang="ts">
import { computed, defineAsyncComponent, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { notesApi, previewKind, fileSize, type Note, type NoteFile } from '@/api/Personal/Notes/notes'
import { saveBlob } from '@/components/common/files/download'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'
import { t, language } from '@/i18n'
const NoteEditor = defineAsyncComponent(() => import('@/components/Personal/Notes/NoteEditor.vue'))
import NoteCover from '@/components/Personal/Notes/NoteCover.vue'
import DorpSelect from '@/components/common/resource/DorpSelect.vue'
import NoteBody from '@/components/common/content/RichTextBody.vue'
import NoteAttachmentPreview from '@/components/Personal/Notes/NoteAttachmentPreview.vue'
import AppIcon from '@/components/common/ui/AppIcon.vue'
const auth=useAuthStore()
// 便签默认每页十二条 同时遵守服务端分页上限
const pageSize=ref(Math.min(12,auth.settings?.maxPageSize||12))
const pageSizes=computed(()=>[...new Set([12,20,50,60,Math.min(60,auth.settings?.maxPageSize||20)].filter(size=>size<=Math.min(60,auth.settings?.maxPageSize||20)))].sort((a,b)=>a-b))
const transferBusy=ref(false), importInput=ref<HTMLInputElement>()
const items=ref<Note[]>([]),total=ref(0),page=ref(1),keyword=ref(''),tag=ref(''),date=ref<[Date,Date]|null>(null),sort=ref('new')
const queryKeyword=ref(''),queryTag=ref<string|null>(null),queryDate=ref<[Date,Date]|null>(null),querySort=ref('new')
const tagNames=ref<Record<string,string>>({})
const tagLabel=(value:string)=>tagNames.value[value]||value
const cover=(note:Note)=>note.attachments.find(item=>previewKind(item.fileName)==='image')
const filter=ref('all'),loading=ref(false),error=ref(''),tags=ref<string[]>([]),maxUploadBytes=ref('0')
const editorVisible=ref(false),editing=ref<Note|null>(null),reading=ref<Note|null>(null),file=ref<NoteFile|null>(null),opening=ref(false)
const noteEditor=ref<{dirty:boolean;close:()=>Promise<void>}>()
const singleOrganization=computed(()=>selectedOrganizationIds.value.length===1)
const today=new Date(),day=today.getDate(),month=today.toLocaleDateString(language.value,{month:'long',weekday:'long'})
const filterOptions=[{key:'all',label:'全部便签',icon:'notes'},{key:'today',label:'今天的记录',icon:'calendar'},{key:'pinned',label:'置顶收藏',icon:'check'},{key:'attachments',label:'有附件的便签',icon:'upload'}]
const listTitle=computed(()=>tag.value?'# '+tagLabel(tag.value):t(filterOptions.find(item=>item.key===filter.value)?.label||'全部便签'))
let abort:AbortController|undefined,revision=0
const formatTime=(value:string)=>new Date(value).toLocaleString(language.value,{year:'numeric',month:'short',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false})
const summary=(text:string)=>text.replace(/```[\s\S]*?```/g,t('代码片段')).replace(/!\[[^\]]*\]\([^)]*\)/g,'').replace(/\[([^\]]+)\]\([^)]*\)/g,'$1').replace(/(^|\n)\s{0,3}(?:#{1,6}\s|>\s|[-*+]\s)/g,'$1').replace(/[*_`~]/g,'').trim()
// 读取当前条件可用的选项
async function options(){const organization=selectedOrganizationIds.value.join(',');try{const result=await notesApi.options();if(organization!==selectedOrganizationIds.value.join(','))return;tags.value=result.tags;tagNames.value=result.tagNames;maxUploadBytes.value=String(result.maxUploadBytes)}catch(cause){if(organization===selectedOrganizationIds.value.join(','))error.value=cause instanceof Error?cause.message:t('便签读取失败')}}
// 构造列表和导出共用的查询参数
function queryParameters(){
  const query=new URLSearchParams({page:String(page.value),pageSize:String(pageSize.value),keyword:keyword.value,tag:tag.value,pinnedOnly:String(filter.value==='pinned'),withAttachments:String(filter.value==='attachments'),oldestFirst:String(sort.value==='old')})
  const range=filter.value==='today'?[new Date(),new Date()]:date.value
  if(range){const from=new Date(range[0]!);from.setHours(0,0,0,0);const until=new Date(range[1]!);until.setHours(0,0,0,0);until.setDate(until.getDate()+1);query.set('from',from.toISOString());query.set('until',until.toISOString())}
  return query
}
// 读取当前功能数据并更新加载状态
async function load(){
  abort?.abort();const version=++revision
  if(!singleOrganization.value){items.value=[];total.value=0;loading.value=false;return}
  const request=new AbortController();abort=request;loading.value=true;error.value=''
  const query=queryParameters()
  try{const result=await notesApi.list(query,request.signal);if(version!==revision)return;items.value=result.items;total.value=result.total}
  catch(cause){if(!request.signal.aborted&&version===revision)error.value=cause instanceof Error?cause.message:t('便签读取失败')}
  finally{if(version===revision)loading.value=false}
}
// 调整每页数量后从第一页重新查询
function resizePage(){page.value=1;void load()}
// 应用查询条件并加载匹配数据
function search(){keyword.value=queryKeyword.value;tag.value=queryTag.value||'';date.value=queryDate.value;sort.value=querySort.value;if(filter.value==='today'&&date.value)filter.value='all';page.value=1;void load()}
// 清空筛选状态并重新加载数据
function reset(){queryKeyword.value='';queryTag.value=null;queryDate.value=null;querySort.value='new';filter.value='all';search()}
// 切换便签分类并清理冲突的筛选项
function selectFilter(value:string){filter.value=value;tag.value='';queryTag.value=null;date.value=null;queryDate.value=null;page.value=1;void load()}
// 按标签编码查询便签
function selectTag(value:string){tag.value=value;queryTag.value=value;filter.value='all';page.value=1;void load()}
// 初始化空白便签并打开编辑器
function newNote(){if(!singleOrganization.value)return;editing.value=null;editorVisible.value=true}
// 读取所选记录并打开详情
async function open(note:Note){if(opening.value)return;opening.value=true;const version=revision;try{const result=await notesApi.detail(note.id);if(version===revision)reading.value=result}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('便签读取失败'))}finally{opening.value=false}}
// 准备所选记录的编辑状态
function edit(note:Note){editing.value=note;reading.value=null;editorVisible.value=true}
// 保存后刷新列表和关联选项
async function saved(note:Note){reading.value=note;await Promise.all([load(),options()])}
// 确认删除并刷新当前列表
async function remove(note:Note){
  try{await ElMessageBox.confirm(t('确定删除这条便签吗？'),t('删除便签'),{confirmButtonText:t('删除'),cancelButtonText:t('取消'),type:'warning'})}catch{return}
  try{await notesApi.remove(note);reading.value=null;if(items.value.length===1&&page.value>1)page.value--;await Promise.all([load(),options()]);ElMessage.success(t('已删除'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('删除失败'))}
}
// 下载便签导入模板
async function downloadTemplate(){
  if(transferBusy.value)return
  transferBusy.value=true
  try{saveBlob(await notesApi.template(),t('{0}导入模板.xlsx',[t('每日便签')]))}
  catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('下载失败'))}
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
async function importWorkbook(event:Event){
  const input=event.target as HTMLInputElement, selected=input.files?.[0];input.value=''
  if(!selected||transferBusy.value)return
  const organization=selectedOrganizationIds.value.join(',')
  transferBusy.value=true
  try{
    const result=await notesApi.importWorkbook(selected)
    ElMessage.success(t('已导入 {0} 条，跳过重复 {1} 条',[result.inserted,result.skipped]))
    if(organization===selectedOrganizationIds.value.join(',')){page.value=1;await Promise.all([load(),options()])}
  }catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('导入失败'))}
  finally{transferBusy.value=false}
}
// 将完整便签正文导出为文件
function exportNote(note:Note){saveBlob(new Blob([note.content],{type:'text/markdown;charset=utf-8'}),(note.title||t('未命名便签'))+'.md')}
watch(()=>selectedOrganizationIds.value.join(','),()=>{reading.value=null;file.value=null;editorVisible.value=false;editing.value=null;tags.value=[];tagNames.value={};queryTag.value=null;tag.value='';items.value=[];page.value=1;void load();if(singleOrganization.value)void options()})
onBeforeRouteLeave(async()=>{if(editorVisible.value&&noteEditor.value?.dirty){await noteEditor.value.close();return !editorVisible.value}return true})
onMounted(()=>{void load();if(singleOrganization.value)void options()})
onBeforeUnmount(()=>{revision++;abort?.abort();})
</script>
<template>
  <section class="daily-notes">
    <header class="notes-welcome"><div><span class="notes-eyebrow">{{t('每日灵感 · 日常碎片')}}</span><h1>{{t('让想法，有处安放。')}}</h1><p>{{t('灵光一现、日常碎片，或是一篇很长的思考。都值得记下来。')}}</p></div><div class="notes-date"><strong>{{day}}</strong><div>{{month}}<small>{{t('慢慢记录，自有回响')}}</small></div></div></header>
    <el-alert v-if="!singleOrganization" :title="t('请先选择一个组织再执行此操作')" type="info" :closable="false" show-icon />
    <div v-if="auth.can('notes:create')" class="notes-quick-capture"><div class="notes-avatar">{{auth.profile?.user.displayName?.slice(0,1)||'✎'}}</div><button :disabled="!singleOrganization" class="notes-capture-prompt" @click="newNote">{{t('此刻，你在想些什么？')}}<small>{{t('文字、照片、文件，都可以放在这里')}}</small></button><el-button class="action-create" type="success" :disabled="!singleOrganization" @click="newNote"><AppIcon name="plus" :size="15" />{{t('开始记录')}}</el-button></div>
    <div class="notes-layout"><aside class="notes-sidebar"><div class="notes-nav-label">{{t('我的记录')}}</div><button v-for="item in filterOptions" :key="item.key" :class="{active:filter===item.key&&!tag}" @click="selectFilter(item.key)"><AppIcon :name="item.icon" :size="15" /><span>{{t(item.label)}}</span></button><div class="notes-nav-label tag-label">{{t('按标签浏览')}}</div><button v-for="value in tags" :key="value" :class="{active:tag===value}" @click="selectTag(value)"><span class="tag-hash">#</span><span>{{tagLabel(value)}}</span></button><p v-if="!tags.length" class="notes-no-tags">{{t('写下第一条带标签的便签')}}</p><div class="notes-private"><AppIcon name="permissions" :size="13" />{{t('仅本人可见')}}</div></aside>
      <div class="notes-main">
        <form class="field-query" @submit.prevent="search">
          <div class="query-grid">
            <div class="query-field"><span class="query-field-label">{{t('搜索便签')}}</span><div class="query-value-row"><el-input v-model="queryKeyword" clearable :placeholder="t('搜索标题、正文、标签、文件名')" :maxlength="200" /></div></div>
            <div class="query-field"><span class="query-field-label">{{t('记录日期')}}</span><div class="query-value-row"><span class="query-operator-trigger fixed"><AppIcon name="calendar" :size="17" /></span><el-date-picker v-model="queryDate" type="daterange" :start-placeholder="t('开始日期')" :end-placeholder="t('结束日期')" /></div></div>
            <div class="query-field"><span class="query-field-label">{{t('便签标签')}}</span><div class="query-value-row"><DorpSelect v-if="singleOrganization" :key="selectedOrganizationIds.join(',')" v-model="queryTag" resource="dictionary:note_label" consumer="notes" /></div></div>
            
          </div>
          <div class="query-actions"><el-button class="action-query" type="primary" native-type="submit" :disabled="!singleOrganization"><AppIcon name="search" :size="16" />{{t('查询')}}</el-button><el-button class="action-reset" @click="reset"><AppIcon name="refresh" :size="16" />{{t('重置')}}</el-button><el-button class="action-refresh" type="info" :loading="loading" :disabled="!singleOrganization" :aria-label="t('刷新列表')" @click="load"><AppIcon name="refresh" :size="17" /></el-button><el-button class="action-import" v-if="auth.can('notes:import')" type="warning" :disabled="!singleOrganization||transferBusy" @click="importInput?.click()"><AppIcon name="upload" :size="16" />{{t('导入')}}</el-button><el-button class="action-view" v-if="auth.can('notes:import')" :disabled="!singleOrganization||transferBusy" @click="downloadTemplate">{{t('下载模板')}}</el-button><el-button class="action-export" v-if="auth.can('notes:export')" type="success" :disabled="!singleOrganization||transferBusy" @click="exportQuery"><AppIcon name="download" :size="16" />{{t('导出')}}</el-button></div>
          <input ref="importInput" type="file" accept=".xlsx" hidden @change="importWorkbook" />
        </form>
        <div class="notes-list-toolbar"><h2>{{listTitle}} <small>{{t('共 {0} 条',[total])}}</small></h2><el-select v-model="querySort" class="notes-sort" :aria-label="t('排序方式')" @change="search"><el-option value="new" :label="t('最新记录')" /><el-option value="old" :label="t('最早记录')" /></el-select></div>
      <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
      <div class="content-card notes-cards-panel">
        <div v-loading="loading||opening" class="notes-results">
          <div v-if="items.length" class="notes-grid"><article v-for="note in items" :key="note.id" class="personal-note-card" :class="{pinned:note.isPinned}">
            <div class="personal-note-meta"><span>{{formatTime(note.createdAt)}}</span><span v-if="note.isPinned" class="note-pin">{{t('置顶')}}</span></div>
            <button class="personal-note-open" @click="open(note)"><h3>{{note.title||t('未命名便签')}}</h3><p>{{summary(note.content)||t('一份值得留存的附件')}}</p><NoteCover v-if="cover(note)" :file="cover(note)!" /></button>
            <button v-if="note.attachments.length" class="personal-note-attachment" @click="open(note)"><AppIcon name="upload" :size="14" /><span>{{note.attachments[0]?.fileName}}</span><small v-if="note.attachments.length>1">+{{note.attachments.length-1}}</small></button>
            <div class="personal-note-bottom"><button v-for="value in note.tags" :key="value" class="note-tag" @click="selectTag(value)"># {{tagLabel(value)}}</button><el-button class="action-view" link type="primary" @click="open(note)">{{t('展开阅读')}}</el-button></div>
          </article></div><el-empty v-else-if="!loading" :description="t(error?'数据暂不可用':'暂无数据，试试新增或调整查询条件')" :image-size="75" />
       </div>
        <div class="table-footer"><span>{{t('共 {0} 条',[total.toLocaleString()])}}</span><el-pagination v-model:current-page="page" v-model:page-size="pageSize" :page-sizes="pageSizes" :total="total" layout="sizes, prev, pager, next, jumper" @size-change="resizePage" @current-change="load" /></div>
      </div>
      <p class="notes-endline">{{t('每一条小小的记录，都是生活留下的线索。')}}</p></div>
    </div>
    <NoteEditor v-if="editorVisible" ref="noteEditor" v-model="editorVisible" :initial="editing" :tag-names="tagNames" :max-upload-bytes="maxUploadBytes" @saved="saved" />
    <el-dialog :model-value="!!reading" :title="t('便签预览')" width="900px" append-to-body @update:model-value="!$event&&(reading=null)"><template v-if="reading"><div class="note-reading-header"><div class="notes-eyebrow">{{formatTime(reading.createdAt)}}</div><h1>{{reading.title||t('未命名便签')}}</h1><div class="note-reading-tags"><span v-for="value in reading.tags" :key="value" class="note-tag"># {{tagLabel(value)}}</span></div></div><NoteBody :content="reading.content" /><div class="note-reading-files"><button v-for="attachment in reading.attachments" :key="attachment.id" @click="file=attachment"><AppIcon name="upload" :size="17" /><span>{{attachment.fileName}}<small>{{fileSize(attachment.length)}} · {{t(previewKind(attachment.fileName)==='download'?'下载文件':'点击预览')}}</small></span><AppIcon name="arrow" :size="14" /></button></div></template><template #footer><div v-if="reading" class="note-reading-footer"><el-button class="action-delete" v-if="auth.can('notes:delete')" type="danger" plain @click="remove(reading)">{{t('删除')}}</el-button><span /><el-button class="action-export" v-if="auth.can('notes:export')" @click="exportNote(reading)">{{t('导出 Markdown')}}</el-button><el-button class="action-edit" v-if="auth.can('notes:update')" type="primary" @click="edit(reading)">{{t('编辑便签')}}</el-button></div></template></el-dialog>
    <NoteAttachmentPreview v-model="file" />
  </section>
</template>
<style scoped>
.daily-notes{--note-green:#416d55;max-width:1680px;margin:0 auto;padding:8px 0 30px}.notes-welcome{display:flex;align-items:center;justify-content:space-between;gap:25px;margin:0 0 28px}.notes-eyebrow{font-size:10px;color:#8a9c7d;letter-spacing:2px}.notes-welcome h1{font-weight:550;letter-spacing:1px;font-size:31px;margin:12px 0;color:var(--el-text-color-primary)}.notes-welcome p{font-size:12px;color:var(--el-text-color-secondary);line-height:1.9;margin:0}.notes-date{display:flex;gap:14px;align-items:center;border-left:1px solid var(--el-border-color);padding-left:24px}.notes-date strong{font-size:44px;font-weight:400;letter-spacing:-2px;color:#617951}.notes-date>div{font-size:12px}.notes-date small{display:block;font-size:10px;margin-top:9px;color:var(--el-text-color-secondary)}.notes-quick-capture{border:1px solid var(--el-border-color-lighter);background:var(--el-bg-color);border-radius:14px;padding:22px 24px;display:flex;align-items:center;gap:17px;box-shadow:0 4px 18px #28412404;margin-bottom:30px}.notes-avatar{width:38px;height:38px;background:#e8efdf;color:#839571;display:grid;place-items:center;border-radius:50%;font-size:16px;flex-shrink:0}.notes-capture-prompt{flex:1;text-align:left;cursor:pointer;background:transparent;border:0;color:var(--el-text-color-regular);font-size:14px}.notes-capture-prompt small{display:block;font-size:10px;color:var(--el-text-color-placeholder);margin-top:8px}.notes-quick-capture .el-button{background:var(--note-green);border-color:var(--note-green);border-radius:8px}.notes-layout{display:grid;grid-template-columns:170px minmax(0,1fr);gap:28px}.notes-sidebar{padding:6px 0;min-width:0}.notes-nav-label{color:var(--el-text-color-placeholder);font-size:10px;letter-spacing:1px;padding:0 12px 12px}.notes-sidebar>button{display:flex;gap:10px;align-items:center;width:100%;padding:12px 13px;border:0;background:transparent;border-radius:8px;margin-bottom:5px;text-align:left;font-size:12px;color:var(--el-text-color-secondary);cursor:pointer;overflow-wrap:anywhere}.notes-sidebar>button:hover,.notes-sidebar>button.active{color:#486d3c;background:#eaf0e5}.tag-label{margin-top:25px}.tag-hash{font-size:16px;color:#9cb18e}.notes-no-tags{font-size:10px;color:var(--el-text-color-placeholder);padding:0 12px;line-height:1.8}.notes-private{border-top:1px solid var(--el-border-color-lighter);margin:25px 8px 0;padding-top:18px;font-size:9px;line-height:1.7;color:#9ca58f;display:flex;gap:6px;align-items:center}.notes-main{min-width:0}.notes-list-toolbar{display:flex;justify-content:space-between;gap:14px;align-items:center;margin-bottom:21px;flex-wrap:wrap}.notes-list-toolbar h2{font-size:16px;font-weight:550;margin:0;white-space:nowrap}.notes-list-toolbar h2 small{font-size:10px;font-weight:400;color:var(--el-text-color-placeholder);margin-left:9px}.notes-results{min-height:270px}.note-tag{background:#edf3e6;color:#8a9e76;font-size:9px;border:0;padding:4px 7px;border-radius:4px;cursor:pointer;overflow-wrap:anywhere}.notes-endline{text-align:center;color:var(--el-text-color-placeholder);font-size:11px;letter-spacing:1px;margin-top:35px}.note-reading-header{margin-bottom:26px}.note-reading-header h1{font-size:28px;font-weight:550;margin:16px 0;overflow-wrap:anywhere}.note-reading-tags{display:flex;gap:7px}.note-reading-files{display:flex;flex-direction:column;gap:10px;margin-top:26px}.note-reading-files button{display:flex;gap:13px;align-items:center;border:1px solid var(--el-border-color-lighter);border-radius:9px;padding:14px;background:var(--el-fill-color-extra-light);cursor:pointer;text-align:left;color:var(--el-text-color-regular)}.note-reading-files button>span{flex:1;overflow-wrap:anywhere;font-size:13px}.note-reading-files small{display:block;font-size:10px;color:var(--el-text-color-secondary);margin-top:5px}.note-reading-footer{display:flex;gap:8px}.note-reading-footer>span{flex:1}.note-reading-footer .el-button+.el-button{margin-left:0}@media(max-width:1450px){.notes-layout{gap:22px;grid-template-columns:155px minmax(0,1fr)}}@media(max-width:1000px){.notes-layout{grid-template-columns:1fr}.notes-sidebar{display:flex;gap:6px;overflow:auto;align-items:center}.notes-sidebar>button{width:auto;flex-shrink:0;padding:10px}.notes-nav-label,.notes-no-tags,.notes-private{display:none}}@media(max-width:680px){.notes-welcome h1{font-size:25px}.notes-date{display:none}.notes-quick-capture{padding:16px;gap:10px}.notes-quick-capture .el-button{font-size:11px;padding:9px}.notes-capture-prompt{font-size:12px}.notes-capture-prompt small{font-size:9px}.notes-welcome{margin-bottom:22px}.notes-sidebar>button{font-size:11px}.note-reading-header h1{font-size:23px}}
.notes-table-card{padding:0;background:transparent;border:0;box-shadow:none}.notes-table-card .table-footer{padding:16px 0;gap:12px;flex-wrap:wrap}.notes-table-card .el-pagination{max-width:100%;overflow-x:auto}.notes-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px;align-items:start}.personal-note-card{border:1px solid var(--el-border-color-lighter);border-radius:12px;padding:20px;background:var(--el-bg-color);min-width:0;transition:box-shadow .2s,border-color .2s}.personal-note-card:hover{border-color:#bdcfb2;box-shadow:0 6px 24px #2c4e2908}.personal-note-card.pinned{background:color-mix(in srgb,#dce8b6 14%,var(--el-bg-color));border-color:#dfe7cd}.personal-note-meta{display:flex;justify-content:space-between;gap:8px;font-size:11px;color:var(--el-text-color-secondary);margin-bottom:16px}.note-pin{color:var(--note-green)}.personal-note-open{display:block;width:100%;border:0;background:transparent;padding:0;text-align:left;cursor:pointer;color:inherit}.personal-note-open h3{font-size:17px;font-weight:550;margin:0 0 12px;overflow-wrap:anywhere}.personal-note-open p{font-size:12px;line-height:1.9;color:var(--el-text-color-secondary);display:-webkit-box;-webkit-line-clamp:5;-webkit-box-orient:vertical;overflow:hidden;white-space:pre-wrap;overflow-wrap:anywhere;min-height:68px;margin:0}.personal-note-attachment{display:flex;align-items:center;gap:8px;width:100%;border:1px solid var(--el-border-color-lighter);border-radius:7px;background:var(--el-fill-color-extra-light);padding:10px;margin-top:14px;font-size:11px;color:var(--el-text-color-secondary);cursor:pointer}.personal-note-attachment span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1;text-align:left}.personal-note-bottom{display:flex;align-items:center;gap:6px;flex-wrap:wrap;border-top:1px solid var(--el-border-color-extra-light);padding-top:12px;margin-top:18px}.personal-note-bottom>.el-button{margin-left:auto}.personal-note-bottom .note-tag{font-size:11px}.notes-main .field-query{background:var(--el-bg-color);border-color:var(--el-border-color-lighter)}@media(max-width:1450px){.notes-grid{grid-template-columns:repeat(2,minmax(0,1fr))}}@media(max-width:680px){.notes-grid{grid-template-columns:1fr}}
.notes-sort{width:140px}
</style>
