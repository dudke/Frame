<!-- 页面路由 /personal/accounting/accounts
后端目录 api/Domains/Personal/Accounting/Accounts
共用业务目录 api/Domains/Personal/Accounting/Shared 前端共用组件 web/src/views/Personal/Accounting/Shared
数据表 personal_account personal_accounting_profile
实体 PersonalAccount AccountingProfile
DTO 文件 AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/Personal/Accounting/Shared/AccountingPage.vue'
</script>
<template><Page section="accounts" /></template>
