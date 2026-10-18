<!-- 独立任务日志查询页面 复用公共任务日志列表 -->
<script setup lang="ts">
import { onMounted } from 'vue'
import { useRouter } from 'vue-router'
const router=useRouter()
onMounted(()=>void router.replace({path:'/configuration/scheduled-jobs',query:{tab:'logs'}}))
</script>
<template><section class="resource-page" /></template>
