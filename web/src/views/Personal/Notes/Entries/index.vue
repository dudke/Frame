<!-- 页面路由 /personal/notes/entries
后端目录 api/Domains/Personal/Notes/Entries
共用业务目录 api/Domains/Personal/Notes/Shared 前端共用组件 web/src/views/Personal/Notes/Shared
数据表 personal_note_attachment personal_note
实体 NoteAttachment PersonalNote
DTO 文件 NotesDto
-->
<script setup lang="ts">
import Page from '@/views/Personal/Notes/Shared/NotesPage.vue'
</script>
<template><Page section="entries" /></template>
