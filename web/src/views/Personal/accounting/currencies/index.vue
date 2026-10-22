<!-- 页面路由 /personal/accounting/currencies
后端目录 api/Domains/personal/accounting/currencies
共用业务目录 api/Domains/personal/accounting/shared 前端共用组件 web/src/views/personal/accounting/shared
数据表 personal_accounting_currency personal_accounting_profile
实体 AccountingCurrency AccountingProfile
DTO 文件 AccountingCurrencyDto AccountingSettingDto
-->
<script setup lang="ts">
import Page from '@/views/personal/accounting/shared/AccountingPage.vue'
</script>
<template><Page section="currencies" /></template>
