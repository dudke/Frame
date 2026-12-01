<script setup lang="ts">
import { t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const start=defineModel<string>('start',{default:''}), end=defineModel<string>('end',{default:''})
const emit=defineEmits<{change:[]}>()
const afterEnd=(day:Date)=>!!end.value&&day>new Date(end.value+'T00:00:00')
const beforeStart=(day:Date)=>!!start.value&&day<new Date(start.value+'T00:00:00')
function clear(){start.value='';end.value='';emit('change')}
</script>
<template>
  <div class="note-dates">
    <el-date-picker v-model="start" type="date" :editable="false" value-format="YYYY-MM-DD" :aria-label="t('开始日期')" :placeholder="t('开始日期')" :disabled-date="afterEnd" @change="emit('change')" />
    <el-date-picker v-model="end" type="date" :editable="false" value-format="YYYY-MM-DD" :aria-label="t('结束日期')" :placeholder="t('结束日期')" :disabled-date="beforeStart" @change="emit('change')" />
    <el-button v-if="start||end" class="action-reset" plain @click="clear"><AppIcon name="reset" :size="15" />{{t('清除日期')}}</el-button>
  </div>
</template>
<style scoped>
.note-dates{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.note-dates :deep(.el-date-editor){width:136px}
.note-dates :deep(.el-input__wrapper){border-radius:8px;background:var(--el-fill-color-light)}
</style>
