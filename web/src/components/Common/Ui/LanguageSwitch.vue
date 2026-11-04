<!-- 图标语言菜单 登录页与管理页共用 -->
<script setup lang="ts">
// 语言选择跨页面持久化
import { language, supportedLanguages, isSupportedLanguage, t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
// 应用已登记的菜单语言
function selectLanguage(value: unknown) {
  if (isSupportedLanguage(value)) language.value = value
}
</script>
<template>
  <el-dropdown class="language-switch" trigger="click" @command="selectLanguage">
    <el-tooltip :content="t('切换语言')+' · '+supportedLanguages[language].label" placement="bottom"><el-button class="icon-button" :aria-label="t('切换语言')" :title="t('切换语言') + ' · ' + supportedLanguages[language].label">
      <AppIcon name="language" />
    </el-button></el-tooltip>
    <template #dropdown>
      <el-dropdown-menu>
        <el-dropdown-item v-for="(item, code) in supportedLanguages" :key="code" :command="code" :disabled="language === code" :lang="code">
          {{ item.label }}
          <AppIcon v-if="language === code" name="check" :size="16" />
        </el-dropdown-item>
      </el-dropdown-menu>
    </template>
  </el-dropdown>
</template>
