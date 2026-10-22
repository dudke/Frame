<!-- 页面路由 /personal/couple/home
后端目录 api/Domains/personal/couple/home
共用业务目录 api/Domains/personal/couple/shared
数据表 personal_couple personal_couple_delivery personal_couple_file personal_couple_record
实体 Couple CoupleContent CoupleDelivery CoupleFile CoupleRecord
DTO CoupleActionInput CoupleInviteInput CoupleInput CoupleInteractionInput
-->
<script setup lang="ts">
import Page from '@/views/personal/couple/shared/CouplePage.vue'
</script>
<template><Page section="home" /></template>
