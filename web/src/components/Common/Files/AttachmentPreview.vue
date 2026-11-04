<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, watch, onBeforeUnmount } from 'vue'
import { previewKind, previewMime, fileSize } from './media'
import { saveBlob } from '@/components/Common/Files/download'
import { t } from '@/i18n'
import NoteBody from '@/components/Common/Content/RichTextBody.vue'
interface PreviewFile { id: string; fileName: string; length: string | number }
const props = defineProps<{ load: (file: PreviewFile, signal?: AbortSignal) => Promise<Blob> }>()
const model = defineModel<PreviewFile | null>({ required: true })
const loading = ref(false), error = ref(''), url = ref(''), text = ref(''), blob = ref<Blob | null>(null)
let controller: AbortController | undefined
// 取消旧请求并释放预览资源
function clear() { controller?.abort(); if (url.value) URL.revokeObjectURL(url.value); url.value = ''; blob.value = null; text.value = '' }
watch(model, async file => {
  clear(); error.value = ''; loading.value = false
  if (!file) return
  const request = new AbortController(); controller = request; loading.value = true
  try {
    const raw = await props.load(file, request.signal)
    if (request.signal.aborted) return
    blob.value = raw
    if (previewKind(file.fileName) === 'text') { const content = await raw.text(); if (request.signal.aborted) return; text.value = content }
    else url.value = URL.createObjectURL(new Blob([raw], { type: previewMime(file.fileName) }))
  } catch (cause) { if (!request.signal.aborted) error.value = cause instanceof Error ? cause.message : t('附件读取失败') }
  finally { if (!request.signal.aborted) loading.value = false }
})
onBeforeUnmount(clear)
</script>
<template>
  <el-dialog :model-value="!!model" :title="model?.fileName" width="900px" class="note-file-dialog" append-to-body @update:model-value="!$event && (model = null)">
    <div v-loading="loading" class="attachment-preview">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <template v-if="model && blob">
        <img v-if="previewKind(model.fileName) === 'image'" :src="url" :alt="model.fileName" />
        <iframe v-else-if="previewKind(model.fileName) === 'pdf'" :src="url" :title="model.fileName" sandbox="allow-same-origin" />
        <audio v-else-if="previewKind(model.fileName) === 'audio'" :src="url" controls />
        <video v-else-if="previewKind(model.fileName) === 'video'" :src="url" controls />
        <template v-else-if="previewKind(model.fileName) === 'text'"><NoteBody v-if="/\.(md|markdown)$/i.test(model.fileName)" :content="text" /><pre v-else>{{ text }}</pre></template>
        <el-empty v-else :description="t('此格式请下载后使用本机应用打开')" />
      </template>
    </div>
    <template #footer><span v-if="model" class="file-size">{{ fileSize(model.length) }}</span><el-button class="action-export" type="primary" :disabled="!blob || loading" @click="blob && model && saveBlob(blob, model.fileName)"><AppIcon name="download" :size="16" />{{ t('下载原文件') }}</el-button></template>
  </el-dialog>
</template>
<style scoped>
.attachment-preview{min-height:160px;max-height:65vh;overflow:auto}.attachment-preview img,.attachment-preview video{display:block;max-width:100%;max-height:60vh;margin:auto}.attachment-preview iframe{border:0;width:100%;height:60vh}.attachment-preview audio{width:100%}.attachment-preview pre{white-space:pre-wrap;overflow-wrap:anywhere;line-height:1.8}.file-size{color:var(--el-text-color-secondary);margin-right:16px;font-size:12px}
</style>
