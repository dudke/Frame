<!-- 页面路由 /personal/accounting/entries
后端目录 api/Domains/personal/accounting/entries
共用业务目录 api/Domains/personal/accounting/shared 前端共用组件 web/src/views/personal/accounting/shared
数据表 personal_accounting_attachment personal_accounting_entry personal_accounting_profile
实体 AccountingAttachment AccountingEntry AccountingProfile
DTO 文件 AccountingEntryDto AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/personal/accounting/shared/AccountingPage.vue'
</script>
<template><Page section="entries" /></template>
