<!-- 中英文语言切换。 -->
<script setup lang="ts">
// 语言选择跨页面持久化
import { language } from '@/i18n'
</script>
<template>
  <el-select v-model="language" class="language-switch" aria-label="Language / 语言">
    <el-option label="中文" value="zh-CN" /><el-option label="English" value="en-US" />
  </el-select>
</template>
