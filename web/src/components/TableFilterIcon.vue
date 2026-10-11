<script setup lang="ts">
// 列筛选使用小号细线漏斗 展开时突出颜色
defineProps<{ opened?: boolean }>()
</script>
<template>
  <svg
    width="12"
    height="12"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.5"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
    :style="{ color: opened ? 'var(--el-color-primary)' : undefined }"
  >
    <path d="M3 4h18l-7 8v7l-4 2v-9z" />
  </svg>
</template>
