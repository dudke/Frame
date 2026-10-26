<!-- 页面路由 /personal/accounting/categories
后端目录 api/Domains/Personal/Accounting/Categories
共用业务目录 api/Domains/Personal/Accounting/Shared 前端共用组件 web/src/views/Personal/Accounting/Shared
数据表 personal_accounting_budget personal_accounting_category personal_accounting_profile
实体 AccountingBudget AccountingCategory AccountingProfile
DTO 文件 AccountingBudgetDto AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/Personal/Accounting/Shared/AccountingPage.vue'
</script>
<template><Page section="categories" /></template>
