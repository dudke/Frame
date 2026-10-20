<script setup lang="ts">
import { computed } from 'vue'
import { marked } from 'marked'
import DOMPurify from 'dompurify'
const props = defineProps<{ content: string }>()
// 私人附件通过单独的认证入口展示 正文不自动请求远程图片或嵌入第三方页面
const html = computed(() => DOMPurify.sanitize(marked.parse(props.content, { async: false, gfm: true, breaks: true }), {
  FORBID_TAGS: ['img', 'iframe', 'video', 'audio', 'style', 'input', 'form'],
  FORBID_ATTR: ['style', 'srcset'],
}))
</script>
<template><div class="note-prose" v-html="html" /></template>
<style scoped>
.note-prose{line-height:1.9;overflow-wrap:anywhere;color:var(--el-text-color-regular)}.note-prose :deep(pre){padding:16px;border-radius:9px;background:var(--el-fill-color-light);white-space:pre-wrap;overflow:auto}.note-prose :deep(blockquote){border-left:3px solid #99b795;margin:16px 0;padding:0 16px;color:var(--el-text-color-secondary)}.note-prose :deep(table){border-collapse:collapse;display:block;overflow:auto}.note-prose :deep(td),.note-prose :deep(th){border:1px solid var(--el-border-color);padding:8px 12px}.note-prose :deep(a){color:#477a64}.note-prose :deep(h1),.note-prose :deep(h2),.note-prose :deep(h3){line-height:1.5}.note-prose :deep(p){margin:0 0 12px}
</style>
