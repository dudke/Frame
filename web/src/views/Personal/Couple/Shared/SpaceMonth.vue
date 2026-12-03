<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'
import * as dates from './dates'
const props=defineProps<{month:string;selected:string;marks?:Record<string,string>;futureDisabled?:boolean}>()
const emit=defineEmits<{'update:month':[value:string];select:[value:string]}>()
const cells=computed(()=>dates.month(props.month))
function change(value:unknown){if(typeof value==='string'&&/^\d{4}-\d{2}$/.test(value)&&value>='1901-01'&&value<='2099-12')emit('update:month',value)}
</script>
<template>
  <section class="month-card"><div class="month-bar"><el-button :disabled="month<='1901-01'" :aria-label="t('上个月')" @click="change(dates.shiftMonth(month,-1))"><AppIcon name="back" :size="18"/></el-button><el-date-picker :model-value="month" type="month" value-format="YYYY-MM" :clearable="false" @update:model-value="change"/><el-button :disabled="month>='2099-12'" :aria-label="t('下个月')" @click="change(dates.shiftMonth(month,1))"><AppIcon name="arrow" :size="18"/></el-button></div>
  <div class="month-grid"><span v-for="label in ['日','一','二','三','四','五','六']" :key="label" class="weekday">{{t(label)}}</span><button v-for="cell in cells" :key="cell.key" :disabled="!cell.date||(futureDisabled&&cell.date>dates.today())" :aria-label="cell.date" :aria-pressed="cell.date===selected" :class="[marks?.[cell.date],{selected:cell.date===selected,today:cell.date===dates.today()}]" @click="emit('select',cell.date)">{{cell.number}}<small v-if="cell.date===dates.today()">{{t('今天')}}</small></button></div><slot/></section>
</template>
<style scoped>
.month-card{background:var(--el-bg-color);border-radius:22px;padding:24px;border:1px solid #eee5e5}.month-bar{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-bottom:18px}.month-bar :deep(.el-date-editor){max-width:180px}.month-grid{display:grid;grid-template-columns:repeat(7,minmax(0,1fr));gap:5px}.weekday{text-align:center;padding:12px 0;color:#9a8a8d}.month-grid button{border:2px solid transparent;border-radius:12px;background:transparent;min-height:56px;color:var(--el-text-color-primary);font:inherit;cursor:pointer;display:flex;flex-direction:column;justify-content:center;align-items:center;gap:3px}.month-grid button:disabled{opacity:.35;cursor:default}.month-grid .actual{background:#db657d;color:white}.month-grid .predicted{background:#fce8ed;border:2px dashed #d88ca0;color:#a44b64}.month-grid .mine{background:#e5f2e8}.month-grid .partner{background:#fbe6ed}.month-grid .both{background:linear-gradient(135deg,#e5f2e8 50%,#fbe6ed 50%)}.month-grid .selected{box-shadow:inset 0 0 0 2px #74605e}.month-grid small{font-size:10px}@media(max-width:600px){.month-card{padding:14px}.month-grid button{min-height:45px}}
</style>
