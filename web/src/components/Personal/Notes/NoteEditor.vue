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
import DorpSelect from '@/components/common/resource/DorpSelect.vue'
import { useAuthStore } from '@/stores/auth'
import { selectedOrganizationIds } from '@/api/common/management-context'
import NoteBody from '@/components/common/content/RichTextBody.vue'
import NoteAttachmentPreview from './NoteAttachmentPreview.vue'
import AppIcon from '@/components/common/ui/AppIcon.vue'
const auth=useAuthStore()
const visible = defineModel<boolean>({ required: true })
const props = defineProps<{ initial: Note | null; notebookId: string; maxUploadBytes: string; tagNames: Record<string,string> }>()
const emit = defineEmits<{ saved: [note: Note] }>()
const editor = shallowRef<Editor>(), mode = ref<'rich'|'markdown'>('rich'), markdown = ref('')
const draft = ref<NoteDraft>({ notebookId:'0',title:'',content:'',tags:'',isPinned:false,attachments:[] })
const files = ref<File[]>([]), busy = ref(false), error = ref(''), fileInput = ref<HTMLInputElement>(), camera = ref<HTMLInputElement>(), mdInput = ref<HTMLInputElement>()
const previewFile = ref<NoteFile | null>(null)
const initialState = ref('')
// 根据编辑模式取得当前完整正文
function body() { return mode.value === 'markdown' ? markdown.value : editor.value?.getMarkdown() || '' }
const dirty = computed(() => files.value.length > 0 || JSON.stringify({ ...draft.value, content: body() }) !== initialState.value)
watch(visible, async value => {
  if (!value) { editor.value?.destroy(); editor.value = undefined; return }
  const note = props.initial
  draft.value = { id:note?.id,notebookId:note?.notebookId || props.notebookId,title:note?.title || '',content:note?.content || '',tags:note?.tags.join(', ') || '',isPinned:note?.isPinned || false,version:note?.version,attachments:[...(note?.attachments || [])] }
  mode.value = 'rich'; markdown.value = draft.value.content; files.value = []; error.value = ''
  editor.value?.destroy()
  editor.value = new Editor({ extensions:[StarterKit.configure({ link:{ openOnClick:false } }),TableKit,TaskList,TaskItem.configure({nested:true}),Markdown], content:draft.value.content,contentType:'markdown', editorProps:{attributes:{'aria-label':t('便签正文'),role:'textbox','aria-multiline':'true'}} })
  initialState.value = JSON.stringify({ ...draft.value, content: editor.value.getMarkdown() })
  await nextTick()
}, { immediate:true })
// 检查未保存内容后关闭编辑窗口
async function close(done?: () => void) {
  if (busy.value) return
  if (dirty.value) {
    try { await ElMessageBox.confirm(t('尚有未保存的内容，确定放弃本次编辑吗？'),t('离开编辑'),{confirmButtonText:t('放弃编辑'),cancelButtonText:t('继续编辑'),type:'warning'}) }
    catch { return }
  }
  visible.value = false; done?.()
}
// 切换编辑模式并同步正文
function changeMode(value: 'rich'|'markdown') {
  if (value === mode.value) return
  if (value === 'markdown') markdown.value = editor.value?.getMarkdown() || ''
  else editor.value?.commands.setContent(markdown.value, { contentType:'markdown' })
  mode.value = value
}
// 校验待上传文件大小并保留有效文件
function append(incoming: File[]) {
  const maximum = Number(props.maxUploadBytes)
  const rejected = incoming.filter(file => file.size === 0 || maximum > 0 && file.size > maximum)
  if (rejected.length) ElMessage.error(t('文件为空或超过上传限制') + ': ' + rejected.map(file => file.name).join(', '))
  files.value.push(...incoming.filter(file => !rejected.includes(file)))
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
    const note=await notesApi.save({...draft.value,content:body()},files.value)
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
onBeforeUnmount(()=>{ editor.value?.destroy();window.removeEventListener('beforeunload',preventUnload) })
defineExpose({ dirty, close })
</script>
<template>
  <el-dialog v-model="visible" :title="t(initial ? '编辑便签' : '记下此刻')" width="940px" :close-on-click-modal="false" :before-close="close" append-to-body class="personal-note-editor">
    <fieldset class="note-editor-fieldset" :disabled="busy" :inert="busy" @drop="drop" @dragover.prevent @paste.capture="paste">
      <div class="note-book-field"><span>{{t('所属便签本')}}</span><DorpSelect v-model="draft.notebookId" resource="note-notebooks" consumer="notes" :action="initial?'update':'create'" :disabled="!!initial&&!auth.can('notes:move')" /></div>
      <input v-model="draft.title" class="note-title-input" :placeholder="t('给这份想法起个名字（可选）')" :aria-label="t('便签标题')" maxlength="200" />
      <div class="note-mode-bar"><el-radio-group :model-value="mode" size="small" @update:model-value="changeMode($event as 'rich'|'markdown')"><el-radio-button value="rich">{{t('富文本')}}</el-radio-button><el-radio-button value="markdown">Markdown</el-radio-button></el-radio-group><span>{{t('正文不设字数上限')}}</span><el-button class="action-import" text size="small" @click="mdInput?.click()">{{t('导入 Markdown')}}</el-button></div>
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
      <div v-else class="note-markdown-split"><textarea v-model="markdown" :aria-label="t('Markdown 正文')" :placeholder="t('从一个想法开始，不用急着写完……')" /><div class="note-markdown-preview"><span>{{t('即时预览')}}</span><NoteBody :content="markdown" /></div></div>
      <NoteTagSelect v-model="draft.tags" :labels="tagNames" :action="initial?'update':'create'" />
      <div class="note-upload-bar"><el-button class="action-create" size="small" @click="fileInput?.click()"><AppIcon name="upload" :size="14" />{{t('添加文件 / 图片')}}</el-button><el-button size="small" @click="camera?.click()">{{t('拍照')}}</el-button><span>{{t('支持拖放、粘贴图片')}} · {{t('单文件上限')}} {{fileSize(maxUploadBytes)}}</span><el-checkbox v-model="draft.isPinned">{{t('置顶')}}</el-checkbox></div>
      <div class="note-pending-files"><div v-for="file in draft.attachments" :key="file.id"><button class="file-label" @click="previewFile=file">{{file.fileName}} · {{fileSize(file.length)}}</button><button :aria-label="t('移除附件')" @click="draft.attachments=draft.attachments.filter(item=>item.id!==file.id)">×</button></div><div v-for="(file,index) in files" :key="index"><span>{{file.name}} · {{fileSize(file.size)}}</span><button :aria-label="t('移除附件')" @click="files.splice(index,1)">×</button></div></div>
      <input ref="fileInput" type="file" multiple hidden @change="pick" /><input ref="camera" type="file" accept="image/*" capture="environment" hidden @change="pick" /><input ref="mdInput" type="file" accept=".md,.markdown,text/markdown" hidden @change="importMarkdown" />
    </fieldset>
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
    <template #footer><div class="note-editor-footer"><span>{{t('仅本人可见')}}</span><div><el-button :disabled="busy" @click="close()">{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="busy" @click="save">{{t('保存便签')}}</el-button></div></div></template>
  </el-dialog>
  <NoteAttachmentPreview v-model="previewFile" />
</template>
<style scoped>
.note-book-field{display:flex;align-items:center;gap:12px;margin-bottom:16px;font-size:12px;color:var(--el-text-color-secondary)}.note-book-field .el-select{width:220px;max-width:70%}

.note-editor-fieldset{border:0;padding:0;margin:0;min-width:0}.note-title-input{border:0;width:100%;outline:none;font-size:24px;padding:8px 0 22px;background:transparent;color:var(--el-text-color-primary)}.note-title-input::placeholder{color:var(--el-text-color-placeholder);font-size:18px}.note-mode-bar{display:flex;gap:12px;align-items:center;border-bottom:1px solid var(--el-border-color-lighter);padding-bottom:14px}.note-mode-bar>span{font-size:11px;color:var(--el-text-color-secondary);margin-left:auto}.note-format-bar{display:flex;gap:6px;flex-wrap:wrap;padding:12px 0;border-bottom:1px solid var(--el-border-color-lighter)}.note-format-bar button{padding:7px 10px;min-width:32px;border:0;border-radius:5px;background:transparent;color:var(--el-text-color-regular);cursor:pointer}.note-format-bar button:hover,.note-format-bar button.active{background:#e8f0e5;color:#396447}.rich-note-content :deep(.tiptap){outline:none;min-height:300px;max-height:48vh;overflow:auto;padding:16px 3px;line-height:1.85;overflow-wrap:anywhere}.rich-note-content :deep(pre){background:var(--el-fill-color-light);padding:14px;border-radius:8px;white-space:pre-wrap}.rich-note-content :deep(blockquote){border-left:3px solid #a1bb96;margin-left:0;padding-left:15px}.rich-note-content :deep(table){border-collapse:collapse;width:100%}.rich-note-content :deep(td),.rich-note-content :deep(th){border:1px solid var(--el-border-color);padding:8px;min-width:70px}.rich-note-content :deep(ul[data-type=taskList]){list-style:none;padding:0}.rich-note-content :deep(ul[data-type=taskList] li){display:flex;gap:8px}.note-markdown-split{display:grid;grid-template-columns:1fr 1fr;min-height:340px}.note-markdown-split textarea{background:transparent;color:var(--el-text-color-primary);border:0;border-right:1px solid var(--el-border-color-lighter);outline:none;resize:vertical;min-height:340px;line-height:1.9;padding:18px 16px 18px 0;font-family:Consolas,monospace;font-size:13px;min-width:0}.note-markdown-preview{padding:18px;max-height:48vh;overflow:auto;min-width:0}.note-markdown-preview>span{font-size:10px;color:var(--el-text-color-placeholder);display:block;margin-bottom:16px}.note-upload-bar{display:flex;gap:8px;align-items:center;flex-wrap:wrap;border-top:1px solid var(--el-border-color-lighter);padding-top:14px}.note-upload-bar .el-button+.el-button{margin-left:0}.note-upload-bar>span{font-size:10px;color:var(--el-text-color-secondary);margin-left:auto}.note-pending-files{display:flex;flex-wrap:wrap;gap:8px;margin-top:14px}.note-pending-files>div{display:flex;align-items:center;gap:7px;border:1px solid var(--el-border-color-lighter);border-radius:7px;padding:8px 10px;font-size:11px;overflow-wrap:anywhere;max-width:100%}.note-pending-files button{border:0;background:none;cursor:pointer;color:#b17c67}.note-pending-files .file-label{color:var(--el-text-color-regular);text-align:left;overflow-wrap:anywhere}.note-editor-footer{display:flex;align-items:center;justify-content:space-between;gap:12px}.note-editor-footer>span{font-size:11px;color:var(--el-text-color-secondary)}@media(max-width:700px){.note-markdown-split{grid-template-columns:1fr}.note-markdown-split textarea{border-right:0;min-height:200px}.note-markdown-preview{max-height:200px;padding:14px 0;border-top:1px solid var(--el-border-color-lighter)}.note-mode-bar{flex-wrap:wrap}.note-mode-bar>span{margin-left:0}.note-upload-bar>span{width:100%;margin-left:0}}
</style>
