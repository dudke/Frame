<!-- 页面路由 /personal/notes/entries
后端目录 api/Domains/personal/notes/entries
共用业务目录 api/Domains/personal/notes/shared 前端共用组件 web/src/views/personal/notes/shared
数据表 personal_note_attachment personal_note
实体 NoteAttachment PersonalNote
DTO 文件 NotesDto
-->
<script setup lang="ts">
import Page from '@/views/personal/notes/shared/NotesPage.vue'
</script>
<template><Page section="entries" /></template>
