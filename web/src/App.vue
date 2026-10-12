<!-- 应用根组件、语言及全局界面配置。 -->
<script setup lang="ts">
import { computed } from 'vue'
import { language } from '@/i18n'
import en from 'element-plus/es/locale/lang/en'
import zhCn from 'element-plus/es/locale/lang/zh-cn'
const locale = computed(() => (language.value === 'en-US' ? en : zhCn))
</script>
<template>
  <el-config-provider :locale="locale"><RouterView /></el-config-provider>
</template>
