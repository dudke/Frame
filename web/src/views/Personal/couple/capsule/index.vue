<!-- 页面路由 /personal/couple/capsule
后端目录 api/Domains/personal/couple/capsule
共用业务目录 api/Domains/personal/couple/shared 前端共用组件 web/src/views/personal/couple/shared
数据表 personal_couple_capsule personal_couple personal_couple_delivery personal_couple_file personal_couple_interaction personal_couple_record
实体 CoupleCapsuleContent Couple CoupleDelivery CoupleFile CoupleInteraction CoupleRecord
DTO 文件 CoupleDto
-->
<script setup lang="ts">
import Page from '@/views/personal/couple/shared/CouplePage.vue'
</script>
<template><Page section="capsule" /></template>
