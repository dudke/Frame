<!-- 可拖动宽度手柄及本机宽度偏好。 -->
<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { readWidths, saveWidths, startResize } from '@/components/Common/table'
import { t } from '@/i18n'
const props = defineProps<{
  storageKey: string
  initial: number
  minimum?: number
  maximum?: number
  label: string
}>()
const emit = defineEmits<{ change: [width: number] }>()
const width = ref(readWidths(props.storageKey).width || props.initial)
let stop: (() => void) | undefined
watch(width, (value) => emit('change', value), { immediate: true })
// 根据拖动位置更新目标宽度
function resize(event: PointerEvent) {
  stop?.()
  stop = startResize(
    event,
    width.value,
    (value) => {
      width.value = value
    },
    () => saveWidths(props.storageKey, { width: width.value }),
    props.minimum || 160,
    props.maximum || 480,
  )
}
// 处理键盘触发的宽度调整
function keydown(event: KeyboardEvent) {
  if (!['ArrowLeft', 'ArrowRight'].includes(event.key)) return
  event.preventDefault()
  width.value = Math.max(
    props.minimum || 160,
    Math.min(props.maximum || 480, width.value + (event.key === 'ArrowRight' ? 10 : -10)),
  )
  saveWidths(props.storageKey, { width: width.value })
}
onBeforeUnmount(() => stop?.())
</script>
<template>
  <div
    class="width-handle"
    role="separator"
    tabindex="0"
    aria-orientation="vertical"
    :aria-label="t(label)"
    :title="t(label)"
    :aria-valuenow="width"
    :aria-valuemin="minimum || 160"
    :aria-valuemax="maximum || 480"
    @pointerdown="resize"
    @keydown="keydown"
  />
</template>
