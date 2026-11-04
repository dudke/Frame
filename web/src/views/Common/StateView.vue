<!-- 访问受限、页面不存在及连接中断状态页面。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
const route = useRoute()
const router = useRouter()
const forbidden = computed(() => route.path === '/403')
const unavailable = computed(() => route.path === '/unavailable')
</script>
<template>
  <div class="state-page">
    <div class="state-code">{{ t(unavailable ? t('连接中断') : forbidden ? '403' : '404') }}</div>
    <h1>
      {{
        t(
          unavailable
            ? t('暂时无法连接服务')
            : forbidden
              ? t('你没有这个页面的访问权限')
              : t('这个页面暂不存在'),
        )
      }}
    </h1>
    <p>
      {{
        t(
          unavailable
            ? t('请确认网络和服务状态后重试。')
            : forbidden
              ? t('页面需要菜单授权和接口查询权限。')
              : t('请检查地址，或回到工作台继续。'),
        )
      }}
    </p>
    <el-button
      type="warning"
      v-if="unavailable"
      @click="router.replace(typeof route.query.redirect === 'string' ? route.query.redirect : '/')"
      ><AppIcon name="check" :size="16" />{{ t('重试连接') }}</el-button
    ><el-button class="action-nav" type="primary" @click="router.push('/')"
      ><AppIcon name="back" :size="16" />{{ t('返回工作台') }}</el-button
    >
  </div>
</template>
