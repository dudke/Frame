<!-- 页面路由 /personal/couple/question
后端目录 api/Domains/personal/couple/question
共用业务目录 api/Domains/personal/couple/shared 前端共用组件 web/src/views/personal/couple/shared
数据表 personal_couple_answer personal_couple_question personal_couple_skip personal_couple personal_couple_delivery personal_couple_file personal_couple_interaction personal_couple_record
实体 CoupleAnswerContent CoupleQuestionContent CoupleSkipContent Couple CoupleDelivery CoupleFile CoupleInteraction CoupleRecord
DTO 文件 CoupleDto
-->
<script setup lang="ts">
import Page from '@/views/personal/couple/shared/CouplePage.vue'
</script>
<template><Page section="question" /></template>
