<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { accountingApi, type Entry, type AccountingFile, type EntryContext } from '@/api/Personal/Accounting/accounting'
import AttachmentPreview from '@/components/Common/Files/AttachmentPreview.vue'
import { previewKind } from '@/components/Common/Files/media'
import AccountingPhoto from './AccountingPhoto.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import RichTextBody from '@/components/Common/Content/RichTextBody.vue'
import { currencyMoney } from './currency'
import { t,language } from '@/i18n'
const visible=defineModel<boolean>({required:true})
const props=withDefaults(defineProps<{entry:Entry|null;categories?:EntryContext['categories'];categoryName?:string;canDelete?:boolean}>(),{categories:()=>[]})
const emit = defineEmits<{ deleted: [] }>()
const preview=ref<AccountingFile|null>(null)
const deleting = ref(false)
const kindLabel = computed(() => t(props.entry?.transferDirection === 'in' ? '转入'
  : props.entry?.transferDirection === 'out' ? '转出'
    : props.entry?.kind === 'expense' ? '支出' : props.entry?.kind === 'income' ? '收入' : '转账'))
const name=computed(()=>{if(props.categoryName)return props.categoryName;const child=props.categories.find(c=>c.id===props.entry?.categoryId);const parent=props.categories.find(c=>c.id===child?.parentId);return child?(parent?parent.name+' / ':'')+child.name:''})
const bodySections = computed(() => {
  const body = props.entry?.content || ''
  const images = new Map((props.entry?.attachments || []).filter(file => previewKind(file.fileName) === 'image').map(file => [file.id, file]))
  const sections: { text?: string; image?: AccountingFile }[] = []
  let offset = 0
  for (const match of body.matchAll(/!\[([^\]]*)\]\(attachment:\/\/(\d+)\)/g)) {
    if (match.index > offset) sections.push({ text: body.slice(offset, match.index) })
    const image = images.get(match[2]!)
    sections.push(image ? { image } : { text: match[1] || t('图片') })
    offset = match.index + match[0].length
  }
  if (offset < body.length) sections.push({ text: body.slice(offset) })
  return sections
})
const extraPhotos = computed(() => {
  const inline = new Set(bodySections.value.map(section => section.image?.id))
  return (props.entry?.attachments || []).filter(file => !inline.has(file.id) && previewKind(file.fileName) === 'image')
})
watch(visible,value=>{if(!value)preview.value=null})
async function remove() {
  const entry = props.entry
  if (!entry || !props.canDelete || entry.readOnly || deleting.value) return
  deleting.value = true
  try {
    await ElMessageBox.confirm(t('确认删除这笔流水？'), t('删除确认'), {
      type: 'warning', confirmButtonText: t('删除'), cancelButtonText: t('取消'),
      confirmButtonClass: 'el-button--danger',
    })
    await accountingApi.remove('entries', entry.id, entry.updatedAt)
    visible.value = false
    emit('deleted')
    ElMessage.success(t('已删除'))
  } catch (cause) {
    if (cause !== 'cancel' && cause !== 'close')
      ElMessage.error(cause instanceof Error ? cause.message : t('操作失败'))
  } finally {
    deleting.value = false
  }
}
</script>
<template>
  <el-dialog v-model="visible" :title="t('流水详情')" width="min(620px, calc(100vw - 24px))" align-center append-to-body>
    <template v-if="entry">
      <div class="detail-heading">
        <el-tag :type="entry.kind==='income'?'success':entry.kind==='expense'?'warning':'info'">{{kindLabel}}</el-tag>
        <strong>{{currencyMoney(entry.amount,entry.currency)}}</strong>
        <h2 v-if="name">{{name}}</h2>
      </div>
      <div class="detail-fields">
        <div><span>{{t('发生时间')}}</span><b>{{new Date(entry.occurredAt).toLocaleString(language)}}</b></div>
        <div v-if="entry.tags"><span>{{t('标签')}}</span><b>{{entry.tags}}</b></div>
        <div v-if="entry.remark"><span>{{t('备注')}}</span><b>{{entry.remark}}</b></div>
      </div>
      <section v-if="bodySections.length" class="detail-content">
        <template v-for="(part,index) in bodySections" :key="index">
          <button v-if="part.image" type="button" class="detail-inline-photo" :aria-label="part.image.fileName" @click="preview=part.image"><AccountingPhoto :file="part.image"/></button>
          <RichTextBody v-else-if="part.text" :content="part.text"/>
        </template>
      </section>
      <div class="detail-photos">
        <button v-for="photo in extraPhotos" :key="photo.id" type="button" :aria-label="photo.fileName" @click="preview=photo"><AccountingPhoto :file="photo"/></button>
      </div>
      <div v-if="canDelete&&!entry.readOnly" class="detail-actions">
        <el-button type="danger" plain :loading="deleting" @click="remove"><AppIcon name="delete" :size="16"/>{{t('删除流水')}}</el-button>
      </div>
    </template>
  </el-dialog>
  <AttachmentPreview :model-value="preview" :load="accountingApi.file" @update:model-value="!$event&&(preview=null)"/>
</template>
<style scoped>.detail-heading{display:flex;flex-direction:column;align-items:center;gap:20px;padding:20px 0 30px}.detail-heading strong{font-size:34px;font-weight:550}.detail-heading h2{font-size:15px;font-weight:400;margin:0}.detail-fields{border-top:1px solid var(--el-border-color-lighter);padding:25px 0;display:grid;gap:20px;font-size:12px}.detail-fields>div{display:flex;justify-content:space-between;gap:20px}.detail-fields span{color:var(--el-text-color-secondary)}.detail-fields b{font-weight:400}.detail-photos{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}.detail-photos button{border:0;background:none;padding:0;cursor:pointer;overflow:hidden;border-radius:8px}.detail-photos :deep(img){width:100%;height:120px;object-fit:cover}.detail-content{white-space:pre-wrap;overflow-wrap:anywhere;margin:0 0 16px;padding:14px;border-radius:10px;background:var(--el-fill-color-light)}.detail-actions{display:flex;justify-content:center;margin-top:24px}.detail-fields b{min-width:0;overflow-wrap:anywhere;text-align:right}.detail-inline-photo{display:block;max-width:100%;padding:0;margin:10px 0;border:0;border-radius:8px;background:transparent;cursor:pointer;overflow:hidden}.detail-inline-photo :deep(img){display:block;max-width:100%;max-height:420px;object-fit:contain}</style>
