<!-- 页面路由 /personal/accounting/templates
后端目录 api/Domains/Personal/Accounting/Templates
共用业务目录 api/Domains/Personal/Accounting/Shared 前端共用组件 web/src/views/Personal/Accounting/Shared
数据表 personal_accounting_template personal_accounting_profile
实体 AccountingTemplate AccountingProfile
DTO 文件 AccountingTemplateDto AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/Personal/Accounting/Shared/AccountingPage.vue'
</script>
<template><Page section="templates" /></template>
