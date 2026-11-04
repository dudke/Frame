<!-- 页面路由 /platform/organization-applications
后端目录 api/Domains/Platform/Organization-applications
平台主库表 org_application 实体 OrganizationApplication
DTO OrganizationApplicationInput OrganizationApplicationReview
-->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { h, ref } from 'vue'
import { ElButton, ElMessage } from 'element-plus'
import { t } from '@/i18n'
import { applicationsApi } from '@/api/Platform/Organization-applications'
import type { Row } from '@/api/Common/admin'
import type { Module } from '@/components/Common/Resource/resource'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore(), visible = ref(false), target = ref<Row>(), approve = ref(true), note = ref(''), submitting = ref(false), error = ref('')
const statuses: Record<string,string> = { pending:'待审核',processing:'创建中',approved:'已通过',rejected:'已驳回',failed:'创建失败',simulated:'模拟发送',sent:'已发送' }
const module: Module = { resource:'organization-applications',description:'组织申请与审核记录', title:'组织申请记录', group:'平台管理', adminOnly:true, readonly:true,fields:[],
  queryFields:[{key:'organizationName'},{key:'userName'},{key:'phone'},{key:'status',dorp:'dictionary:organization_application_status'},{key:'createdAt'}],
  columns:[{key:'organizationName',label:'组织名称'},{key:'organizationCode',label:'组织编码'},{key:'userName',label:'申请账号'},{key:'displayName',label:'申请人'},{key:'phone',label:'手机号'},{key:'status',label:'审核状态'},{key:'smsStatus',label:'短信状态'},{key:'reviewNote',label:'审核说明'},{key:'createdAt',label:'申请时间',format:'date',width:180}] }
function open(row:Row, accepted:boolean) { target.value=row; approve.value=accepted; note.value=''; error.value=''; visible.value=true }
const state=useResourceList(module,{requests:{fields:applicationsApi.fields,page:applicationsApi.page},format:(value,column)=>['status','smsStatus'].includes(column.key)?t(column.key==='smsStatus' && value==='pending'?'待发送':statuses[String(value)]||String(value)):undefined,
  actions:row=>!auth.profile?.isAdministrator||row.status==='rejected'?[]:[
    h(ElButton,{link:true,type:'primary',onClick:()=>open(row,true)},()=>[h(AppIcon,{name:'settings',size:15}),t(row.status==='approved'?'重试通知':row.status==='failed'||row.status==='processing'?'重试创建':'通过')]),
    ...(row.status==='pending'||row.status==='failed'?[h(ElButton,{link:true,type:'danger',onClick:()=>open(row,false)},()=>[h(AppIcon,{name:'settings',size:15}),t('驳回')])]:[])]})
async function submit(){if(!target.value||submitting.value)return;submitting.value=true;error.value='';try{const result=await applicationsApi.review(target.value.id,approve.value,note.value);visible.value=false;ElMessage.success(t(result.smsStatus==='simulated'?'审核已完成，成功短信已模拟发送':'审核已保存'));await state.saved()}catch(cause){error.value=cause instanceof Error?cause.message:t('审核失败')}finally{submitting.value=false}}
</script>
<template><ResourceList :state="state"><template #before-create><el-alert :title="t('仅平台管理员可见。审核通过后创建组织账号；模拟短信不代表实际送达。')" type="info" :closable="false"/></template></ResourceList><el-dialog v-model="visible" :title="t(approve?'通过组织申请':'驳回组织申请')" width="520px" :close-on-click-modal="false"><el-alert v-if="error" :title="error" type="error" :closable="false"/><p>{{target?.organizationName}} · {{target?.userName}} · {{target?.phone}}</p><el-input v-model="note" type="textarea" maxlength="500" :placeholder="t('审核说明')"/><template #footer><el-button class="action-close" :disabled="submitting" @click="visible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="submitting" @click="submit"><AppIcon name="check" :size="16" />{{t('确认')}}</el-button></template></el-dialog></template>
