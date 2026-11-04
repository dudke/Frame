<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'

const element = ref<HTMLElement>()
const ready = ref(false)
let observer: IntersectionObserver | undefined

// 接近可视区域时才挂载卡片，首次显示后保留状态，避免滚动造成重复请求。
onMounted(() => {
  if (typeof IntersectionObserver === 'undefined') { ready.value = true; return }
  observer = new IntersectionObserver(entries => {
    if (entries.some(entry => entry.isIntersecting)) {
      ready.value = true
      observer?.disconnect()
    }
  }, { rootMargin: '120px 0px' })
  if (element.value) observer.observe(element.value)
})
onBeforeUnmount(() => observer?.disconnect())
</script>

<template>
  <div ref="element" class="visible-section">
    <slot v-if="ready" />
    <div v-else class="section-placeholder" aria-hidden="true" />
  </div>
</template>

<style scoped>
.visible-section { min-width: 0; }
.section-placeholder { min-height: 240px; }
</style>
