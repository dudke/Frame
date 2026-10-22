<!-- 页面路由 /personal/couple/profile
后端目录 api/Domains/personal/couple/profile
共用业务目录 api/Domains/personal/couple/shared 前端共用组件 web/src/views/personal/couple/shared
数据表 personal_couple_memo personal_couple_profile personal_couple personal_couple_delivery personal_couple_file personal_couple_interaction personal_couple_record
实体 CoupleMemoContent CoupleProfileContent Couple CoupleDelivery CoupleFile CoupleInteraction CoupleRecord
DTO 文件 CoupleDto
-->
<script setup lang="ts">
import CoupleWorkspace from '@/views/personal/couple/shared/CoupleWorkspace.vue'
</script>
<template><CoupleWorkspace group="profile" /></template>
