<!--
页面路由 /personal/notes/entries
-->
<script setup lang="ts">
import { computed, nextTick, ref, shallowRef, watch, onBeforeUnmount } from 'vue'
import { Editor, EditorContent } from '@tiptap/vue-3'
import StarterKit from '@tiptap/starter-kit'
import { Markdown } from '@tiptap/markdown'
import { TableKit } from '@tiptap/extension-table'
import TaskList from '@tiptap/extension-task-list'
import TaskItem from '@tiptap/extension-task-item'
import { ElMessage, ElMessageBox, ElRadioGroup, ElRadioButton } from 'element-plus'
import { notesApi, fileSize, type Note, type NoteFile, type NoteDraft } from '@/api/Personal/Notes/notes'
import { t } from '@/i18n'
import NoteTagSelect from './NoteTagSelect.vue'
import { useAuthStore } from '@/stores/auth'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import NoteInlineBody from './NoteInlineBody.vue'
import { noteImage, noteImagePattern } from './noteImage'
import { previewKind, previewMime, type Notebook } from '@/api/Personal/Notes/notes'
import { createUuid } from '@/api/Common/uuid'
import NoteAttachmentPreview from './NoteAttachmentPreview.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const auth=useAuthStore()
const visible = defineModel<boolean>({ required: true })
const props = defineProps<{ initial: Note | null; notebookId: string; maxUploadBytes: string; tagNames: Record<string,string>; books: Notebook[] }>()
const emit = defineEmits<{ saved: [note: Note]; removed: []; cancel: []; pinned:[note: {isPinned:boolean;version:string}] }>()
const editor = shallowRef<Editor>(), mode = ref<'rich'|'markdown'>('rich'), markdown = ref('')
const draft = ref<NoteDraft>({ notebookId:'0',title:'',content:'',tags:'',isPinned:false,attachments:[] })
const inlineFiles=new Map<string,File>(), draftImages=ref<Record<string,string>>({})
const cachedImages=new Map<string,Promise<string|undefined>>()
const urls=new Set<string>()
const imageRequest=new AbortController()
const markdownInput=ref<HTMLTextAreaElement>()
const bodyChanged=ref(0)
const pinning=ref(false)
const files = ref<File[]>([]), busy = ref(false), error = ref(''), fileInput = ref<HTMLInputElement>(), imageInput = ref<HTMLInputElement>(), camera = ref<HTMLInputElement>(), mdInput = ref<HTMLInputElement>()
const previewFile = ref<NoteFile | null>(null)
const initialState = ref(''), initialContent=ref('')
// 根据编辑模式取得当前完整正文
function body() { void bodyChanged.value; return mode.value === 'markdown' ? markdown.value : editor.value?.getMarkdown() || '' }
const dirty = computed(() => files.value.length > 0 || JSON.stringify({ ...draft.value, content: body() }) !== initialState.value)
watch(visible, async value => {
  if (!value) { editor.value?.destroy(); editor.value = undefined; return }
  const note = props.initial
  draft.value = { id:note?.id,notebookId:note?.notebookId || props.notebookId,title:note?.title || '',content:note?.content || '',tags:note?.tags.join(', ') || '',isPinned:note?.isPinned || false,version:note?.version,attachments:[...(note?.attachments || [])] }
  const legacyImages=draft.value.attachments.filter(file=>previewKind(file.fileName)==='image'&&!draft.value.content.includes('(attachment://'+file.id+')'))
  for(const file of legacyImages)draft.value.content+='\n\n!['+file.fileName.replace(/[\[\]\r\n]/g,' ')+'](attachment://'+file.id+')'
  initialContent.value=draft.value.content
  mode.value = 'rich'; markdown.value = draft.value.content; files.value = []; error.value = ''
  editor.value?.destroy()
  editor.value = new Editor({ extensions:[StarterKit.configure({ link:{ openOnClick:false } }),TableKit,TaskList,TaskItem.configure({nested:true}),noteImage(resolveImage),Markdown], content:draft.value.content,contentType:'markdown', onUpdate:()=>{bodyChanged.value++}, editorProps:{attributes:{'aria-label':t('便签正文'),role:'textbox','aria-multiline':'true'}} })
  initialState.value = JSON.stringify({ ...draft.value, content: body() })
  await nextTick()
}, { immediate:true })
// 检查未保存内容后关闭编辑窗口
async function close() {
  if (busy.value || pinning.value) return false
  if (dirty.value) {
    try { await ElMessageBox.confirm(t('尚有未保存的内容，确定放弃本次编辑吗？'),t('离开编辑'),{confirmButtonText:t('放弃编辑'),cancelButtonText:t('继续编辑'),type:'warning'}) }
    catch { return false }
  }
  visible.value = false
  return true
}
async function cancelEntry(){if(await close())emit('cancel')}
// 切换编辑模式并同步正文
function changeMode(value: 'rich'|'markdown') {
  if (value === mode.value) return
  if (value === 'markdown') markdown.value = editor.value?.getMarkdown() || ''
  else editor.value?.commands.setContent(markdown.value, { contentType:'markdown' })
  mode.value = value
}
function resolveImage(reference:string){
  if(draftImages.value[reference])return Promise.resolve(draftImages.value[reference])
  if(!cachedImages.has(reference)){
    const file=draft.value.attachments.find(file=>'attachment://'+file.id===reference&&previewKind(file.fileName)==='image')
    if(!file)return Promise.resolve(undefined)
    cachedImages.set(reference,notesApi.file(file,imageRequest.signal).then(blob=>{
      if(imageRequest.signal.aborted)return
      const url=URL.createObjectURL(new Blob([blob],{type:previewMime(file.fileName)}));urls.add(url);return url
    }))
  }
  return cachedImages.get(reference)!
}
function insertImage(file:File){
  const reference='attachment-upload://'+createUuid(), alt=file.name.replace(/[\[\]\r\n]/g,' ')
  inlineFiles.set(reference,file)
  const url=URL.createObjectURL(file);urls.add(url);draftImages.value[reference]=url
  if(mode.value==='rich')editor.value?.chain().focus().insertContent({type:'noteImage',attrs:{reference,alt}}).run()
  else {
    const input=markdownInput.value, position=input?.selectionStart??markdown.value.length
    const marker='\n!['+alt+']('+reference+')\n'
    markdown.value=markdown.value.slice(0,position)+marker+markdown.value.slice(input?.selectionEnd??position)
    void nextTick(()=>{input?.focus();input?.setSelectionRange(position+marker.length,position+marker.length)})
  }
}
function uploadPayload(){
  const uploads:File[]=[]
  const indexes=new Map<string,number>()
  const content=body().replace(noteImagePattern,(match,alt:string,reference:string)=>{
    if(!reference.startsWith('attachment-upload://'))return match
    const file=inlineFiles.get(reference)
    if(!file)throw new Error(t('图片未能保存，请重新插入'))
    const index=indexes.get(reference)??uploads.length
    if(!indexes.has(reference)){indexes.set(reference,index);uploads.push(file)}
    return '!['+alt+'](attachment-upload://'+index+')'
  })
  const attachments=draft.value.attachments.filter(file=>{
    const marker='(attachment://'+file.id+')'
    return !initialContent.value.includes(marker)||content.includes(marker)
  })
  return {content,attachments,uploads:[...uploads,...files.value]}
}
async function pin(){
  if(busy.value||pinning.value)return
  if(!draft.value.id){draft.value.isPinned=!draft.value.isPinned;return}
  if(!draft.value.version)return
  pinning.value=true
  try{
    const result=await notesApi.pin(draft.value.id,!draft.value.isPinned,draft.value.version)
    Object.assign(draft.value,result)
    const baseline=JSON.parse(initialState.value)
    initialState.value=JSON.stringify({...baseline,...result})
    emit('pinned',result)
    ElMessage.success(t(result.isPinned?'已置顶':'已取消置顶'))
  }catch(cause){error.value=cause instanceof Error?cause.message:t('保存失败')}
  finally{pinning.value=false}
}
async function remove(){
  if(busy.value||pinning.value||!props.initial||!draft.value.version)return
  try{await ElMessageBox.confirm(t('确定删除这条便签吗？'),t('删除便签'),{type:'warning'})}catch{return}
  busy.value=true
  try{await notesApi.remove({...props.initial,version:draft.value.version});visible.value=false;emit('removed')}
  catch(cause){error.value=cause instanceof Error?cause.message:t('删除失败')}
  finally{busy.value=false}
}
// 校验待上传文件大小并保留有效文件
function append(incoming: File[]) {
  const maximum = Number(props.maxUploadBytes)
  const rejected = incoming.filter(file => file.size === 0 || maximum > 0 && file.size > maximum)
  if (rejected.length) ElMessage.error(t('文件为空或超过上传限制') + ': ' + rejected.map(file => file.name).join(', '))
  for(const file of incoming.filter(file=>!rejected.includes(file))){
    if(previewKind(file.name)==='image')insertImage(file)
    else files.value.push(file)
  }
}
// 读取选中的文件并清空文件选择状态
function pick(event: Event) { const input=event.target as HTMLInputElement; append(Array.from(input.files || [])); input.value='' }
// 接收拖入的文件并加入待上传列表
function drop(event: DragEvent) { if (!event.dataTransfer?.files.length) return; event.preventDefault(); if (!busy.value) append(Array.from(event.dataTransfer.files)) }
// 接收剪贴板中的图片和文件
function paste(event: ClipboardEvent) { if (!event.clipboardData?.files.length) return; event.preventDefault(); if (!busy.value) append(Array.from(event.clipboardData.files)) }
// 确认替换后导入正文并推导便签标题
async function importMarkdown(event: Event) {
  const input = event.target as HTMLInputElement, file = input.files?.[0]; input.value = ''
  if (!file) return
  try {
    if (body().trim()) await ElMessageBox.confirm(t('导入 Markdown 将替换当前正文，是否继续？'),t('导入 Markdown'),{confirmButtonText:t('替换正文'),cancelButtonText:t('取消')})
    const content = await file.text()
    markdown.value = content; mode.value = 'markdown'
    if (!draft.value.title) draft.value.title=file.name.replace(/\.(md|markdown)$/i,'')
  } catch (cause) { if (cause instanceof Error) ElMessage.error(cause.message) }
}
// 提交当前编辑内容并处理保存结果
async function save() {
  if (busy.value) return
  if(!draft.value.notebookId){error.value=t('请选择便签本');return}
  const organization=selectedOrganizationIds.value.join(',')
  busy.value=true; error.value=''
  try {
    const {content,attachments,uploads}=uploadPayload()
    const maximum=Number(props.maxUploadBytes)
    if(maximum>0&&uploads.reduce((sum,file)=>sum+file.size,0)>maximum)throw new Error(t('附件总大小超过上传限制'))
    const note=await notesApi.save({...draft.value,content,attachments},uploads)
    if(organization!==selectedOrganizationIds.value.join(','))return
    visible.value=false; emit('saved',note); ElMessage.success(t('便签已保存'))
  } catch(cause) {error.value=cause instanceof Error?cause.message:t('保存失败')}
  finally {busy.value=false}
}
// 校验链接后插入当前编辑位置
async function link() {
  try { const {value}=await ElMessageBox.prompt(t('输入 http 或 https 链接'),t('插入链接'),{inputPattern:/^https?:\/\/\S+$/i,inputErrorMessage:t('请输入有效链接')}); editor.value?.chain().focus().setLink({href:value}).run() } catch { /* 用户取消输入 */ }
}
// 在存在未保存内容时提示用户确认离开
function preventUnload(event: BeforeUnloadEvent) { if (visible.value && dirty.value) {event.preventDefault();event.returnValue=''} }
window.addEventListener('beforeunload',preventUnload)
onBeforeUnmount(()=>{ imageRequest.abort(); for(const url of urls)URL.revokeObjectURL(url); editor.value?.destroy();window.removeEventListener('beforeunload',preventUnload) })
defineExpose({ dirty, close })
</script>
<template>
  <section v-if="visible" class="note-entry">
    <header class="note-entry-heading"><h1>{{t(initial?'编辑便签':'记一笔')}}</h1></header>
    <div class="note-entry-toolbar">
      <el-select v-model="draft.notebookId" :aria-label="t('所属便签本')" :placeholder="t('请选择便签本')" :disabled="busy||pinning||!!initial&&(!auth.can('notes:move')||books.some(book=>book.id===initial?.notebookId&&book.isShared))">
        <el-option v-for="book in books" :key="book.id" :value="book.id" :label="book.name" />
      </el-select>
      <span class="grow" />
      <el-button class="action-close" :disabled="busy||pinning" @click="cancelEntry"><AppIcon name="back" :size="16" />{{t('返回')}}</el-button>
      <el-button :type="draft.isPinned?'warning':'default'" plain :loading="pinning" :disabled="busy" @click="pin"><AppIcon name="check" :size="16" />{{t(draft.isPinned?(initial?'已置顶':'保存后置顶'):'置顶')}}</el-button>
      <el-button class="action-save" type="primary" :loading="busy" :disabled="pinning" @click="save"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button>
    </div>
    <fieldset class="note-editor-fieldset" :disabled="busy" :inert="busy" @drop="drop" @dragover.prevent @paste.capture="paste">
      <input v-model="draft.title" class="note-title-input" :placeholder="t('请输入标题')" :aria-label="t('便签标题')" maxlength="200" />
      <div class="note-mode-bar"><el-radio-group :model-value="mode" size="small" @update:model-value="changeMode($event as 'rich'|'markdown')"><el-radio-button value="rich">{{t('富文本')}}</el-radio-button><el-radio-button value="markdown">Markdown</el-radio-button></el-radio-group><span>{{t('正文不设字数上限')}}</span><el-button class="action-import" text size="small" @click="mdInput?.click()"><AppIcon name="upload" :size="16" />{{t('导入 Markdown')}}</el-button></div>
      <template v-if="mode === 'rich' && editor">
        <div class="note-format-bar">
          <button :class="{active:editor.isActive('bold')}" :aria-label="t('粗体')" @click="editor.chain().focus().toggleBold().run()"><b>B</b></button>
          <button :class="{active:editor.isActive('italic')}" :aria-label="t('斜体')" @click="editor.chain().focus().toggleItalic().run()"><i>I</i></button>
          <button :class="{active:editor.isActive('underline')}" :aria-label="t('下划线')" @click="editor.chain().focus().toggleUnderline().run()"><u>U</u></button>
          <button :aria-label="t('二级标题')" @click="editor.chain().focus().toggleHeading({level:2}).run()">H2</button>
          <button :aria-label="t('无序列表')" @click="editor.chain().focus().toggleBulletList().run()">☷</button>
          <button :aria-label="t('待办清单')" @click="editor.chain().focus().toggleTaskList().run()">☑</button>
          <button :aria-label="t('引用')" @click="editor.chain().focus().toggleBlockquote().run()">❞</button>
          <button :aria-label="t('代码块')" @click="editor.chain().focus().toggleCodeBlock().run()">&lt;/&gt;</button>
          <button :aria-label="t('插入表格')" @click="editor.chain().focus().insertTable({rows:3,cols:3,withHeaderRow:true}).run()">▦</button>
          <button :aria-label="t('插入链接')" @click="link">↗</button>
          <button :aria-label="t('撤销')" @click="editor.chain().focus().undo().run()">↶</button><button :aria-label="t('重做')" @click="editor.chain().focus().redo().run()">↷</button>
        </div>
        <EditorContent :editor="editor" class="rich-note-content" />
      </template>
      <div v-else class="note-markdown-split"><textarea ref="markdownInput" v-model="markdown" :aria-label="t('Markdown 正文')" :placeholder="t('从一个想法开始，不用急着写完……')" /><div class="note-markdown-preview"><span>{{t('即时预览')}}</span><NoteInlineBody :content="markdown" :files="draft.attachments" :draft-images="draftImages" /></div></div>
      <NoteTagSelect v-model="draft.tags" :labels="tagNames" :action="initial?'update':'create'" />
      <div class="note-upload-bar"><el-button class="action-create" size="small" @click="imageInput?.click()"><AppIcon name="attachment" :size="14" />{{t('插入图片')}}</el-button><el-button size="small" @click="fileInput?.click()"><AppIcon name="plus" :size="14" />{{t('添加附件')}}</el-button><el-button size="small" @click="camera?.click()"><AppIcon name="arrow" :size="16" />{{t('拍照')}}</el-button><span>{{t('支持拖放、粘贴图片')}} · {{t('单文件上限')}} {{fileSize(maxUploadBytes)}}</span></div>
      <div class="note-pending-files"><div v-for="file in draft.attachments" :key="file.id"><button class="file-label" @click="previewFile=file">{{file.fileName}} · {{fileSize(file.length)}}</button><button v-if="!body().includes('(attachment://'+file.id+')')" :aria-label="t('移除附件')" @click="draft.attachments=draft.attachments.filter(item=>item.id!==file.id)">×</button></div><div v-for="(file,index) in files" :key="index"><span>{{file.name}} · {{fileSize(file.size)}}</span><button :aria-label="t('移除附件')" @click="files.splice(index,1)">×</button></div></div>
      <input ref="fileInput" type="file" multiple hidden @change="pick" /><input ref="imageInput" type="file" accept="image/*" multiple hidden @change="pick" /><input ref="camera" type="file" accept="image/*" capture="environment" hidden @change="pick" /><input ref="mdInput" type="file" accept=".md,.markdown,text/markdown" hidden @change="importMarkdown" />
    </fieldset>
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
    <div class="note-entry-delete" v-if="initial&&auth.can('notes:delete')"><el-button class="action-delete" type="danger" plain :disabled="busy||pinning" @click="remove"><AppIcon name="delete" :size="16" />{{t('删除便签')}}</el-button></div>
  </section>
  <NoteAttachmentPreview v-model="previewFile" />
</template>
<style scoped>
.note-book-field{display:flex;align-items:center;gap:12px;margin-bottom:16px;font-size:12px;color:var(--el-text-color-secondary)}.note-book-field .el-select{width:220px;max-width:70%}

.note-editor-fieldset{border:0;padding:0;margin:0;min-width:0}.note-title-input{border:0;width:100%;outline:none;font-size:24px;padding:8px 0 22px;background:transparent;color:var(--el-text-color-primary)}.note-title-input::placeholder{color:var(--el-text-color-placeholder);font-size:18px}.note-mode-bar{display:flex;gap:12px;align-items:center;border-bottom:1px solid var(--el-border-color-lighter);padding-bottom:14px}.note-mode-bar>span{font-size:11px;color:var(--el-text-color-secondary);margin-left:auto}.note-format-bar{display:flex;gap:6px;flex-wrap:wrap;padding:12px 0;border-bottom:1px solid var(--el-border-color-lighter)}.note-format-bar button{padding:7px 10px;min-width:32px;border:0;border-radius:5px;background:transparent;color:var(--el-text-color-regular);cursor:pointer}.note-format-bar button:hover,.note-format-bar button.active{background:#e8f0e5;color:#396447}.rich-note-content :deep(.tiptap){outline:none;min-height:300px;max-height:48vh;overflow:auto;padding:16px 3px;line-height:1.85;overflow-wrap:anywhere}.rich-note-content :deep(pre){background:var(--el-fill-color-light);padding:14px;border-radius:8px;white-space:pre-wrap}.rich-note-content :deep(blockquote){border-left:3px solid #a1bb96;margin-left:0;padding-left:15px}.rich-note-content :deep(table){border-collapse:collapse;width:100%}.rich-note-content :deep(td),.rich-note-content :deep(th){border:1px solid var(--el-border-color);padding:8px;min-width:70px}.rich-note-content :deep(ul[data-type=taskList]){list-style:none;padding:0}.rich-note-content :deep(ul[data-type=taskList] li){display:flex;gap:8px}.note-markdown-split{display:grid;grid-template-columns:1fr 1fr;min-height:340px}.note-markdown-split textarea{background:transparent;color:var(--el-text-color-primary);border:0;border-right:1px solid var(--el-border-color-lighter);outline:none;resize:vertical;min-height:340px;line-height:1.9;padding:18px 16px 18px 0;font-family:Consolas,monospace;font-size:13px;min-width:0}.note-markdown-preview{padding:18px;max-height:48vh;overflow:auto;min-width:0}.note-markdown-preview>span{font-size:10px;color:var(--el-text-color-placeholder);display:block;margin-bottom:16px}.note-upload-bar{display:flex;gap:8px;align-items:center;flex-wrap:wrap;border-top:1px solid var(--el-border-color-lighter);padding-top:14px}.note-upload-bar .el-button+.el-button{margin-left:0}.note-upload-bar>span{font-size:10px;color:var(--el-text-color-secondary);margin-left:auto}.note-pending-files{display:flex;flex-wrap:wrap;gap:8px;margin-top:14px}.note-pending-files>div{display:flex;align-items:center;gap:7px;border:1px solid var(--el-border-color-lighter);border-radius:7px;padding:8px 10px;font-size:11px;overflow-wrap:anywhere;max-width:100%}.note-pending-files button{border:0;background:none;cursor:pointer;color:#b17c67}.note-pending-files .file-label{color:var(--el-text-color-regular);text-align:left;overflow-wrap:anywhere}.note-editor-footer{display:flex;align-items:center;justify-content:space-between;gap:12px}.note-editor-footer>span{font-size:11px;color:var(--el-text-color-secondary)}

.note-entry{max-width:1000px;margin:0 auto;padding:20px 24px 48px}
.note-entry-toolbar{display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin:20px 0}
.note-entry-toolbar .el-select{width:200px}.note-entry-toolbar .grow{flex:1}.note-entry-toolbar .el-button+.el-button{margin:0}
.note-entry-fieldset{background:var(--el-bg-color);border:1px solid var(--el-border-color-lighter);border-radius:16px;padding:20px}
.rich-note-content :deep(.tiptap){min-height:320px;background:var(--el-fill-color-light);padding:16px;border-radius:12px}
.rich-note-content :deep(.inline-note-image){display:block;margin:8px 0}
.rich-note-content :deep(.inline-note-image img){max-width:100%;max-height:400px;border-radius:10px;object-fit:contain}
.note-entry-delete{display:flex;justify-content:center;margin-top:24px}
</style>
