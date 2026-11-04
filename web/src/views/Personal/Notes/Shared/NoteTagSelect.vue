<!-- 便签字典标签 按编码保存 分页搜索并保留历史值 -->
<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { optionsApi, type Option } from '@/api/Common/options'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import { ElMessageBox } from 'element-plus'
import { request } from '@/api/Common/client'
const props=defineProps<{ action:'create'|'update'; labels:Record<string,string> }>()
const model=defineModel<string>({default:''})
const auth=useAuthStore()
const values=computed({get:()=>model.value.split(/[,，]/).map(value=>value.trim()).filter(Boolean),set:(value:string[])=>{model.value=value.join(', ')}})
const rows=ref<Option[]>([]),known=ref<Record<string,Option>>(Object.fromEntries(Object.entries(props.labels).map(([code,name])=>[code,{id:'',code,name}]))),loading=ref(false),error=ref(''),page=ref(1),keyword=ref(''),more=ref(false)
const options=computed(()=>[...values.value.filter(code=>!rows.value.some(row=>row.code===code)).map(code=>known.value[code]||{id:'',code,name:code}),...rows.value])
let revision=0,echoRevision=0
async function createTag(){
  try{const result=await ElMessageBox.prompt(t('请输入标签名称'),t('新增标签'),{inputValidator:value=>!!value?.trim()&&value.trim().length<=100});const code=createUuid();await request('/personal/dictionaries/note_label',{method:'PUT',body:{code,name:result.value.trim(),enabled:true,sort:0,spaceId:null,action:'create'}});await search();values.value=[...values.value,code]}
  catch(cause){if(cause!=='cancel'&&cause!=='close')error.value=cause instanceof Error?cause.message:t('操作失败')}
}
// 应用查询条件并加载匹配数据
async function search(value='',append=false){
  const version=++revision, next=append?page.value+1:1, size=Math.min(50,auth.settings?.maxPageSize||50)
  loading.value=true;error.value=''
  try{const result=await optionsApi.get('dictionary:note_label',{keyword:value,page:next,pageSize:size,consumer:'notes',action:props.action});if(version!==revision)return;rows.value=append?[...rows.value,...result]:result;for(const row of result)known.value[row.code]=row;page.value=next;keyword.value=value;more.value=result.length===size}
  catch(cause){if(version===revision)error.value=cause instanceof Error?cause.message:t('选项读取失败')}
  finally{if(version===revision)loading.value=false}
}
watch(()=>[props.action,model.value],async()=>{
  const version=++echoRevision
  try{const result=await Promise.all(values.value.filter(code=>!known.value[code]).map(code=>optionsApi.get('dictionary:note_label',{code,pageSize:1,consumer:'notes',action:props.action})));if(version!==echoRevision)return;for(const rows of result)for(const row of rows)known.value[row.code]=row}
  catch(cause){if(version===echoRevision)error.value=cause instanceof Error?cause.message:t('选项读取失败')}
},{immediate:true})
watch(()=>props.action,()=>{void search()},{immediate:true})
onBeforeUnmount(()=>{revision++;echoRevision++})
</script>
<template>
  <div class="note-tag-select"><el-select v-model="values" multiple filterable remote clearable :multiple-limit="20" :remote-method="(value:string)=>search(value)" :loading="loading" :placeholder="t('搜索并选择便签标签')" :aria-label="t('便签标签')"><el-option v-for="row in options" :key="row.code" :value="row.code" :label="row.name" /><template v-if="more" #footer><el-button class="action-reset" text :loading="loading" @click="search(keyword,true)"><AppIcon name="refresh" :size="16" />{{t('加载更多')}}</el-button></template></el-select><el-button class="action-create" v-if="auth.can('notes:create')" text @click="createTag"><AppIcon name="plus" :size="16" />{{t('新增标签')}}</el-button><p v-if="error" class="field-error">{{error}}</p></div>
</template>
<style scoped>.note-tag-select{padding:16px 0;border-top:1px solid var(--el-border-color-lighter)}.note-tag-select .el-select{width:100%}</style>
