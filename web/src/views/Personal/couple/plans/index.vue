<!-- 页面路由 /personal/couple/plans
后端目录 api/Domains/personal/couple/plans
共用业务目录 api/Domains/personal/couple/shared 前端共用组件 web/src/views/personal/couple/shared
数据表 personal_couple_checklist personal_couple_gift personal_couple_item personal_couple_wish personal_couple personal_couple_delivery personal_couple_file personal_couple_interaction personal_couple_record
实体 CoupleChecklistContent CoupleGiftContent CoupleItemContent CoupleWishContent Couple CoupleDelivery CoupleFile CoupleInteraction CoupleRecord
DTO 文件 CoupleDto
-->
<script setup lang="ts">
import CoupleWorkspace from '@/views/personal/couple/shared/CoupleWorkspace.vue'
</script>
<template><CoupleWorkspace group="plans" /></template>
