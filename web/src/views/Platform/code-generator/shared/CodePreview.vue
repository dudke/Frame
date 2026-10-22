<!-- 生成源码分组预览。 -->
<script setup lang="ts">
// 当前预览和历史详情共用源码查看器 源码按原文显示
import { computed, ref, watch } from 'vue'
import { t } from '@/i18n'
import AppIcon from '@/components/common/ui/AppIcon.vue'
export interface GeneratedFile {
  path: string
  content: string
}
const props = defineProps<{ files: GeneratedFile[] }>()
const selected = ref('')
const groups = computed(() => [
  {
    label: '后端代码',
    files: props.files.filter(
      (file) => file.path.startsWith('api/') && !file.path.includes('/GeneratedDefinitions/'),
    ),
  },
  { label: '前端代码', files: props.files.filter((file) => file.path.startsWith('web/')) },
  {
    label: '表结构定义',
    files: props.files.filter((file) => file.path.includes('/GeneratedDefinitions/')),
  },
])
watch(
  () => props.files,
  (files) => {
    if (!files.some((file) => file.path === selected.value)) selected.value = files[0]?.path || ''
  },
  { immediate: true },
)
const current = computed(() => props.files.find((file) => file.path === selected.value))
</script>
<template>
  <div v-if="files.length" class="source-browser">
    <nav class="source-files" :aria-label="t('生成文件列表')">
      <section v-for="group in groups" :key="group.label">
        <h4>{{ t(group.label) }} ({{ group.files.length }})</h4>
        <button
          v-for="file in group.files"
          :key="file.path"
          type="button"
          :class="{ active: selected === file.path }"
          :aria-pressed="selected === file.path"
          @click="selected = file.path"
        >
          <AppIcon name="code" :size="16" />{{ file.path }}
        </button>
      </section>
    </nav>
    <div class="source-content">
      <div class="source-path">{{ current?.path }}</div>
      <pre class="code-preview">{{ current?.content }}</pre>
    </div>
  </div>
  <el-empty v-else :description="t('本次操作没有可用源码')" :image-size="65" />
</template>
