<!-- 页面路由 /personal/couple/home
后端目录 api/Domains/Personal/Couple/Home
共用业务目录 api/Domains/Personal/Couple/Shared
数据表 personal_couple personal_couple_delivery personal_couple_file personal_couple_record
实体 Couple CoupleContent CoupleDelivery CoupleFile CoupleRecord
DTO CoupleActionInput CoupleInviteInput CoupleInput CoupleInteractionInput
-->
<script setup lang="ts">
import Page from '@/views/Personal/Couple/Shared/CouplePage.vue'
</script>
<template><Page section="home" /></template>
