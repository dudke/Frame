<script setup lang="ts">
withDefaults(defineProps<{ as?: string }>(), { as: 'div' })
</script>

<template><component :is="as" class="surface-card"><slot /></component></template>

<style scoped>
.surface-card{border:1px solid var(--el-border-color-lighter);border-radius:12px;background:var(--el-bg-color);box-shadow:0 2px 10px rgba(20,38,60,.04)}
</style>
