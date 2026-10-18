<!-- 应用根组件、语言及全局界面配置。 -->
<script setup lang="ts">
import { computed } from 'vue'
import { language, supportedLanguages } from '@/i18n'
const locale = computed(() => supportedLanguages[language.value].locale)
</script>
<template>
  <el-config-provider :locale="locale"><RouterView /></el-config-provider>
</template>
