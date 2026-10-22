<!-- 页面路由 /personal/couple/calendar
后端目录 api/Domains/personal/couple/calendar
共用业务目录 api/Domains/personal/couple/shared 前端共用组件 web/src/views/personal/couple/shared
数据表 personal_couple_anniversary personal_couple_birthday personal_couple_event personal_couple_rsvp personal_couple personal_couple_delivery personal_couple_file personal_couple_interaction personal_couple_record
实体 CoupleAnniversaryContent CoupleBirthdayContent CoupleEventContent CoupleRsvpContent Couple CoupleDelivery CoupleFile CoupleInteraction CoupleRecord
DTO 文件 CoupleDto
-->
<script setup lang="ts">
import CoupleWorkspace from '@/views/personal/couple/shared/CoupleWorkspace.vue'
</script>
<template><CoupleWorkspace group="calendar" /></template>
