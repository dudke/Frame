<!-- 页面路由 /personal/accounting/overview
后端目录 api/Domains/Personal/Accounting/Overview
共用业务目录 api/Domains/Personal/Accounting/Shared 前端共用组件 web/src/views/Personal/Accounting/Shared
数据表 personal_accounting_profile
实体 AccountingProfile
DTO 文件 AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/Personal/Accounting/Shared/AccountingPage.vue'
</script>
<template><Page section="overview" /></template>
