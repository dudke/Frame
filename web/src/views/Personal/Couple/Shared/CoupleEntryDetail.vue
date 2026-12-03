<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, watch, onBeforeUnmount } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import { coupleApi, type CoupleRecord } from '@/api/Personal/Couple/couple'
import { useCoupleDictionaries } from './dictionaries'
const {label:dictionaryLabel}=useCoupleDictionaries()
import CoupleInteractions from './CoupleInteractions.vue'
import CoupleMemories from './CoupleMemories.vue'
const props=defineProps<{record:CoupleRecord;readonly?:boolean}>(),emit=defineEmits<{changed:[]}>(),auth=useAuthStore(),current=ref(props.record),busy=ref(false),pictures=ref<{id:string;url:string}[]>([])
let generation=0
// 私有图片仅在当前授权记录中预览 关闭时释放对象地址
function clear(){pictures.value.forEach(p=>URL.revokeObjectURL(p.url));pictures.value=[]}
async function loadPictures(){const version=++generation;clear();try{for(const file of current.value.files){const blob=await coupleApi.file(file.id);if(version!==generation)return;pictures.value.push({id:file.id,url:URL.createObjectURL(blob)})}}catch(e){ElMessage.error(String(e))}}
// 封存和撤回都需要明确确认 原修订号避免旧页面覆盖新状态
async function lifecycle(action:string){if(busy.value)return;try{await ElMessageBox.confirm(t(action==='seal'?'封存后正文和图片不能修改 确认封存吗':action==='withdraw'?'撤回后对方不能再解锁 确认撤回吗':'确认揭晓给当前伴侣吗'),t('操作确认'),{type:'warning'});busy.value=true;current.value=await coupleApi.lifecycle(current.value,action);await loadPictures();emit('changed')}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
async function removeFile(id:string){if(busy.value)return;try{await ElMessageBox.confirm(t('确定删除此条目吗'),t('删除确认'),{type:'warning'});busy.value=true;await coupleApi.removeFile(id);current.value=await coupleApi.detail(current.value.id);await loadPictures();emit('changed')}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
watch(()=>props.record,row=>{current.value=row;void loadPictures()},{immediate:true})
onBeforeUnmount(()=>{generation++;clear()})
</script>
<template><section class="entry-detail" v-loading="busy"><el-tag v-if="current.readOnly" type="info">{{t('只读历史')}}</el-tag>
  <p>{{dictionaryLabel(current.kind==='period'?'period_visibility':'visibility',current.visibility)}} · {{current.content.date}} {{current.content.endDate}}</p>
  <p v-if="current.kind==='capsule'">{{dictionaryLabel('lifecycle',current.lifecycle==='sealed'&& current.content.unlockAtUtc&&Date.parse(current.content.unlockAtUtc)<=Date.now()?'unlocked':current.lifecycle)}} · {{t('解锁时间')}} {{current.content.unlockAtUtc?new Date(current.content.unlockAtUtc).toLocaleString():''}}</p>
  <el-alert v-if="!current.bodyAvailable" :title="t('内容已封存 到期并且原关系有效时才能查看')" :closable="false"/>
  <template v-if="current.bodyAvailable">
    <p v-if="current.content.startsAtUtc">{{new Date(current.content.startsAtUtc).toLocaleString()}} <span v-if="current.content.endsAtUtc">— {{new Date(current.content.endsAtUtc).toLocaleString()}}</span></p>
    <p v-if="current.content.location">{{current.content.location}}</p>
    <p v-if="current.kind==='anniversary'">{{t(current.content.counter==='countup'?'第 {0} 天':'剩余 {0} 天',[current.content.counter==='countup'?current.elapsedDays:current.remainingDays])}}</p>
    <p v-if="current.nextDate">{{t('下一次日期')}} {{current.nextDate}} · {{t('剩余 {0} 天',[current.remainingDays])}}</p>
    <p v-if="current.kind==='period'&&current.visibility!=='dates'">{{t('经量')}} {{dictionaryLabel('flow',current.content.flow)}} · {{t('疼痛程度')}} {{current.content.pain}} · {{dictionaryLabel('mood',current.content.mood)}}</p>
    <p v-if="current.kind==='wish'">{{dictionaryLabel('wish_category',current.content.category)}} · {{dictionaryLabel('status',current.content.status)}} · {{t('优先级')}} {{dictionaryLabel('priority',String(current.content.priority))}}</p>
    <p v-if="current.kind==='gift'">{{t('预算')}} {{current.content.minimumBudget}}–{{current.content.maximumBudget}}</p>
    <p v-if="current.kind==='gift'">{{t(current.revealed?'已揭晓':'未揭晓')}} · {{t('揭晓时间')}} {{current.content.revealAtUtc?new Date(current.content.revealAtUtc).toLocaleString():t('手动揭晓')}}</p>
    <p v-if="current.kind==='event'">{{t(current.content.allDay?'全天':'定时日程')}} · {{t(current.content.requireConfirmation?'需要对方确认':'无需确认')}}</p>
    <p class="notes">{{current.content.notes}}</p><a v-if="current.content.link" :href="current.content.link" target="_blank" rel="noopener noreferrer">{{t('链接')}}</a>
    <div class="pictures"><div v-for="photo in pictures" :key="photo.id"><el-image :src="photo.url" :preview-src-list="pictures.map(item=>item.url)" preview-teleported fit="contain" style="width:220px;height:180px"/><el-button v-if="!readonly&&current.mine&&!current.readOnly&&auth.can('couple:update')&&(current.kind!=='capsule'||current.lifecycle==='draft')" class="action-delete" type="danger" link :disabled="busy" @click="removeFile(photo.id)"><AppIcon name="delete" :size="16" />{{t('删除')}}</el-button></div></div>
    <CoupleInteractions v-if="['event','question','checklist'].includes(current.kind)" :key="current.id+':'+current.revision" :record="current" :readonly="readonly"/>
    <CoupleMemories v-if="current.kind==='album'" :from="current.content.date" :until="current.content.endDate" :album-id="current.id" readonly/>
  </template>
  <div v-if="!readonly&&current.mine&&!current.readOnly&&auth.can('couple:update')" class="lifecycle-actions">
    <el-button v-if="current.kind==='capsule'&& current.lifecycle==='draft'" class="action-save" type="primary" :disabled="busy" @click="lifecycle('seal')"><AppIcon name="arrow" :size="16" />{{t('封存')}}</el-button>
    <el-button v-if="current.kind==='capsule'&& current.lifecycle==='sealed'&& current.content.unlockAtUtc&&Date.parse(current.content.unlockAtUtc)>Date.now()" type="danger" :disabled="busy" @click="lifecycle('withdraw')"><AppIcon name="arrow" :size="16" />{{t('撤回')}}</el-button>
    <el-button v-if="current.kind==='gift'&&!current.revealed" class="action-save" type="primary" :disabled="busy" @click="lifecycle('reveal')"><AppIcon name="arrow" :size="16" />{{t('手动揭晓')}}</el-button>
  </div>
</section></template>
<style scoped>.notes{white-space:pre-wrap;overflow-wrap:anywhere}.pictures{display:flex;gap:12px;flex-wrap:wrap}.pictures img{max-width:100%;max-height:300px}.pictures>div{max-width:280px}.lifecycle-actions{margin-top:20px}.entry-detail :deep(.el-tag){margin:4px}</style>
