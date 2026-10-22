<script setup lang="ts">
import AttachmentPreview from '@/components/common/files/AttachmentPreview.vue'
import { notesApi, type NoteFile } from '@/api/personal/notes/notes'
const model = defineModel<NoteFile | null>({ required: true })
// 便签附件仍通过业务下载接口校验归属
const load = (file: { id: string }, signal?: AbortSignal) => notesApi.file(file as NoteFile, signal)
</script>
<template><AttachmentPreview :model-value="model" :load="load" @update:model-value="!$event && (model=null)" /></template>
