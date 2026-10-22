<!-- 页面路由 /personal/accounting/accounts
后端目录 api/Domains/personal/accounting/accounts
共用业务目录 api/Domains/personal/accounting/shared 前端共用组件 web/src/views/personal/accounting/shared
数据表 personal_account personal_accounting_profile
实体 PersonalAccount AccountingProfile
DTO 文件 AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/personal/accounting/shared/AccountingPage.vue'
</script>
<template><Page section="accounts" /></template>
