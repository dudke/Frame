<!-- 页面路由 /logs/job-logs
后端目录 api/Domains/logs/job-logs
数据表 log_scheduled_job_run
实体 ScheduledJobRun
-->
<!-- 独立任务日志查询页面 复用公共任务日志列表 -->
<script setup lang="ts">
import JobRunList from '@/views/configuration/scheduled-jobs/shared/JobRunList.vue'
import { t } from '@/i18n'
</script>
<template><section class="resource-page"><div class="page-header"><h2>{{ t('任务运行日志') }}</h2></div><JobRunList /></section></template>
