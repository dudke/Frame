<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { accountingApi, type Entry, type AccountingFile, type EntryContext } from '@/api/Personal/Accounting/accounting'
import AttachmentPreview from '@/components/Common/Files/AttachmentPreview.vue'
import { previewKind } from '@/components/Common/Files/media'
import AccountingPhoto from './AccountingPhoto.vue'
import { currencyMoney } from './currency'
import { t,language } from '@/i18n'
const visible=defineModel<boolean>({required:true})
const props=withDefaults(defineProps<{entry:Entry|null;categories?:EntryContext['categories'];categoryName?:string}>(),{categories:()=>[]})
const preview=ref<AccountingFile|null>(null)
const kindLabel = computed(() => t(props.entry?.transferDirection === 'in' ? '转入'
  : props.entry?.transferDirection === 'out' ? '转出'
    : props.entry?.kind === 'expense' ? '支出' : props.entry?.kind === 'income' ? '收入' : '转账'))
const name=computed(()=>{if(props.categoryName)return props.categoryName;const child=props.categories.find(c=>c.id===props.entry?.categoryId);const parent=props.categories.find(c=>c.id===child?.parentId);return child?(parent?parent.name+' / ':'')+child.name:''})
watch(visible,value=>{if(!value)preview.value=null})
</script>
<template><el-dialog v-model="visible" :title="t('账单详情')" width="620px" align-center append-to-body><template v-if="entry"><div class="detail-heading"><el-tag>{{kindLabel}}</el-tag><strong>{{currencyMoney(entry.amount,entry.currency)}}</strong><h2 v-if="name">{{name}}</h2></div><div class="detail-fields"><div><span>{{t('发生时间')}}</span><b>{{new Date(entry.occurredAt).toLocaleString(language)}}</b></div><div v-if="!entry.transferDirection"><span>{{t('标签')}}</span><b>{{entry.tags||'—'}}</b></div></div><div class="detail-photos"><button v-for="photo in entry.attachments.filter(f=>previewKind(f.fileName)==='image')" :key="photo.id" @click="preview=photo"><AccountingPhoto :file="photo"/></button></div></template></el-dialog><AttachmentPreview :model-value="preview" :load="accountingApi.file" @update:model-value="!$event&&(preview=null)"/></template>
<style scoped>.detail-heading{display:flex;flex-direction:column;align-items:center;gap:20px;padding:20px 0 30px}.detail-heading strong{font-size:34px;font-weight:550}.detail-heading h2{font-size:15px;font-weight:400;margin:0}.detail-fields{border-top:1px solid var(--el-border-color-lighter);padding:25px 0;display:grid;gap:20px;font-size:12px}.detail-fields>div{display:flex;justify-content:space-between;gap:20px}.detail-fields span{color:var(--el-text-color-secondary)}.detail-fields b{font-weight:400}.detail-photos{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}.detail-photos button{border:0;background:none;padding:0;cursor:pointer;overflow:hidden;border-radius:8px}.detail-photos :deep(img){width:100%;height:120px;object-fit:cover}</style>
