<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, ref, onMounted } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import { useCoupleDictionaries } from './dictionaries'
const {entries:dictionaryEntries,label:dictionaryLabel}=useCoupleDictionaries()
import { coupleApi, type CoupleRecord, type CoupleInteraction, type InteractionContent, type CoupleHome } from '@/api/Personal/Couple/couple'
const props=defineProps<{record:CoupleRecord;readonly?:boolean}>(),auth=useAuthStore(),rows=ref<CoupleInteraction[]>([]),home=ref<CoupleHome|null>(null)
const loading=ref(false),busy=ref(false),error=ref(''),editing=ref<CoupleInteraction|null>(null),kind=ref('answer')
// 一次编辑生命周期固定幂等标识
function fresh():InteractionContent{return{text:'',notes:'',assigneeId:null,dueDate:'',done:false,sort:0,revision:0,parentRevision:props.record.revision,source:'web',clientRequestId:createUuid()}}
const draft=ref(fresh()),can=computed(()=>!props.readonly&&!props.record.readOnly&&auth.can('couple:respond'))
const kinds=computed(()=>props.record.kind==='question'?(props.record.mine&&props.record.visibility==='shared'?[]:['answer','skip']):props.record.kind==='checklist'?['item']:props.record.kind==='event'?props.record.mine?[]:['rsvp']:[])
const sorted=computed(()=>[...rows.value].sort((a,b)=>a.content.sort-b.content.sort))
// 后端决定答案揭晓状态 前端不接收未揭晓的他人答案
async function load(){loading.value=true;error.value='';try{const result=await coupleApi.interactions(props.record.id);rows.value=result.items;home.value=await coupleApi.home()}catch(e){error.value=String(e)}finally{loading.value=false}}
// 条目共同编辑始终带原修订号 回应只能编辑本人内容
function edit(row:CoupleInteraction){editing.value=row;kind.value=row.kind;draft.value={...row.content,revision:row.revision,parentRevision:props.record.revision}}
function reset(){editing.value=null;draft.value=fresh();kind.value=kinds.value[0]||'answer'}
async function save(){if(busy.value)return;busy.value=true;try{await coupleApi.interact(props.record.id,kind.value,draft.value,editing.value?.id);reset();await load()}catch(e){ElMessage.error(String(e))}finally{busy.value=false}}
// 删除保留软删除记录并使用同类操作确认
async function remove(row:CoupleInteraction){if(busy.value)return;try{await ElMessageBox.confirm(t('确定删除此条目吗'),t('删除确认'),{type:'warning'});busy.value=true;await coupleApi.removeInteraction(props.record.id,row);await load()}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
onMounted(()=>{reset();void load()})
</script>
<template>
  <section v-loading="loading" class="interaction-panel">
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <el-alert v-if="record.kind==='question'" :title="t(record.visibility==='private'?'仅自己可见':record.mine?'邀请对象回答，回答后双方可见':'对象邀请你回答，也可以选择跳过')" :closable="false"/>
    <el-alert v-if="record.kind==='event'&&record.content.requireConfirmation&&!rows.some(r=>r.kind==='rsvp')" :title="t('待确认')" :closable="false"/>
    <el-empty v-if="!sorted.length&&!loading" :description="t('暂无记录')" :image-size="50"/>
    <article v-for="row in sorted" :key="row.id" class="interaction-row">
      <div><el-tag size="small">{{dictionaryLabel('interaction',row.kind)}}</el-tag> {{t(row.mine?'本人':'伴侣')}} · <strong>{{row.kind==='skip'?dictionaryLabel('interaction','skip'):row.kind==='rsvp'?dictionaryLabel('rsvp',row.content.text):row.content.text}}</strong>
        <span v-if="row.kind==='item'"> · {{dictionaryLabel('status',row.content.done?'done':'todo')}} · {{row.content.dueDate}} · {{t('排序')}} {{row.content.sort}} · {{row.content.assigneeId===home?.userId?t('本人'):row.content.assigneeId?t('伴侣'):t('未分配')}}</span>
        <p>{{row.content.notes}}</p></div>
      <div v-if="can&&(row.mine||row.kind==='item')"><el-button class="action-edit" link :disabled="busy" @click="edit(row)"><AppIcon name="edit" :size="16" />{{t('编辑')}}</el-button><el-button class="action-delete" type="danger" link :disabled="busy" @click="remove(row)"><AppIcon name="delete" :size="16" />{{t('删除')}}</el-button></div>
    </article>
    <el-form v-if="can&&kinds.length" label-position="top" :disabled="busy" class="interaction-form">
      <el-form-item :label="t('互动类型')"><el-select v-model="kind" :disabled="!!editing"><el-option v-for="option in (dictionaryEntries.interaction||[]).filter(item=>kinds.includes(item.code))" :key="option.code" :value="option.code" :label="option.name"/></el-select></el-form-item>
      <el-form-item v-if="kind==='rsvp'" :label="t('确认结果')"><DictionarySelect v-model="draft.text" type="couple_rsvp"/></el-form-item>
      <el-form-item v-else-if="!['skip'].includes(kind)" :label="t(kind==='item'?'条目':'内容')"><el-input v-model="draft.text" type="textarea" maxlength="2000" :rows="2"/></el-form-item>
      <template v-if="kind==='item'">
        <el-form-item :label="t('负责人')"><el-select v-model="draft.assigneeId" clearable><el-option v-if="home" :value="home.userId" :label="t('本人')"/><el-option v-if="home?.pair&&record.visibility==='shared'" :value="home.pair.firstUserId===home.userId?home.pair.secondUserId:home.pair.firstUserId" :label="t('伴侣')"/></el-select></el-form-item>
        <el-form-item :label="t('截止日期')"><el-date-picker v-model="draft.dueDate" type="date" value-format="YYYY-MM-DD"/></el-form-item>
        <el-form-item :label="t('排序')"><el-input-number v-model="draft.sort" :min="0" :max="10000"/></el-form-item>
        <el-form-item :label="t('已完成')"><el-switch v-model="draft.done"/></el-form-item>
        <el-form-item :label="t('备注')"><el-input v-model="draft.notes" maxlength="1000"/></el-form-item>
      </template>
      <el-button class="action-save" type="primary" :loading="busy" @click="draft.dueDate=draft.dueDate||'';save()"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button><el-button class="action-close" v-if="editing" @click="reset"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button>
    </el-form>
  </section>
</template>
<style scoped>
.interaction-panel{margin-top:20px}.interaction-row{padding:12px 0;display:flex;justify-content:space-between;gap:12px;border-bottom:1px solid var(--el-border-color-lighter);overflow-wrap:anywhere;white-space:pre-wrap}.interaction-form{margin-top:20px}.interaction-form :deep(.el-select){width:100%}
</style>
