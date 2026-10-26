<!-- 页面路由 /system/users
后端目录 api/Domains/System/Users
数据表 auth_organization_member sys_user auth_user_role
实体 OrganizationMember User UserRole
DTO UserDto
-->
<!-- 用户基础资料与当前组织归属统一维护 -->
<script setup lang="ts">
import EmailCodeField from '@/components/Common/Authorization/EmailCodeField.vue'
import PhoneCodeField from '@/components/Common/Authorization/PhoneCodeField.vue'
import AvatarPreview from '@/components/Common/Files/AvatarPreview.vue'
import { h, reactive, ref } from 'vue'
import { ElButton, ElMessage, ElMessageBox } from 'element-plus'
import { adminApi, type Row } from '@/api/Common/admin'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds, rowOrganizations } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import type { Module } from '@/components/Common/Resource/resource'
import { commonColumns } from '@/components/Common/Resource/resource'
import { useManagementScope } from '@/components/Common/Resource/useManagementScope'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
import AvatarPicker from '@/components/Common/Files/AvatarPicker.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import PasswordDialog from '@/components/Common/Authorization/PasswordDialog.vue'
import PersonalAccessDialog from '@/views/Personal/Shared/PersonalAccessDialog.vue'
import AssignmentDialog from '@/components/Common/Authorization/AssignmentDialog.vue'
import UserOrganizations from '@/views/System/Users/Shared/UserOrganizations.vue'
const auth = useAuthStore()
const module = {
  resource:'users',title:'用户维护',group:'系统管理',description:'统一维护账号资料和组织归属',importable:true,
  queryFields:[{key:'userName'},{key:'displayName'},{key:'phone'}],
  fields:[
    {key:'avatarData',label:'头像',wide:true,default:''},
    {key:'userName',label:'登录账号',required:true,immutable:true,maxLength:100},
    {key:'displayName',label:'姓名',required:true,maxLength:100},
    {key:'phone',label:'手机号',maxLength:32,validation:'phone'},
    {key:'allowAppOrganizationSelection',label:'App自由选择组织',type:'switch',default:false},
    {key:'email',label:'邮箱',maxLength:254,validation:'email'},
    {key:'gender',label:'性别',type:'dorp',dorp:'dictionary:sys_gender',required:true,default:''},
    {key:'password',label:'初始密码',type:'password',required:true,createOnly:true,maxLength:200,default:'123456'},
    {key:'organizationIds',label:'所属组织',required:true,createOnly:true,wide:true},
    {key:'departmentId',label:'所属部门',type:'dorp',dorp:'departments',valueMode:'id',default:null},
    {key:'positionId',label:'所属岗位',type:'dorp',dorp:'positions',valueMode:'id',default:null},
    {key:'membershipEnabled',label:'成员启用状态',type:'switch',default:true},
    {key:'isAdministrator',label:'是否管理员',type:'switch',default:false,adminOnly:true,activeText:'是',inactiveText:'否'},
    {key:'allowMultipleSessions',label:'允许同端多处登录',type:'switch',default:false,adminOnly:true},
    {key:'enabled',label:'账号启用状态',type:'switch',default:true,adminOnly:true},
  ],
  columns:[{key:'displayName',label:'姓名'},{key:'userName',label:'登录账号'},{key:'phone',label:'手机号'},{key:'allowAppOrganizationSelection',label:'App自由选择组织',format:'status'},{key:'email',label:'邮箱'},
    {key:'departmentCode',label:'部门编码'},{key:'positionCode',label:'岗位编码'},
    {key:'membershipEnabled',label:'成员启用状态',format:'status'},...commonColumns.filter(x=>x.key!=='enabled')],
  assignments:[{kind:'roles',label:'分配角色',resource:'roles',permission:'users:assign-roles'}],
} satisfies Module
const personalAccessVisible = ref(false)
const passwordVisible = ref(false), assignmentVisible = ref(false), existingVisible = ref(false)
const existingSaving = ref(false), existingError = ref('')
const record = ref<Row|null>(null)
const existing = reactive({userName:'',organizationIds:[] as string[]})
const assignment = module.assignments[0]!
const scope = useManagementScope(module.resource,false,async()=>{passwordVisible.value=false;assignmentVisible.value=false;existingVisible.value=false;await state.reset()})
// 新增默认使用当前组织 编辑始终使用该行所属组织
function targetOf(form:Record<string,unknown> = {}) {
  return ((form.organizationIds || state.editRecord.value?.organizationIds) as string[] | undefined)?.[0]
    || selectedOrganizationIds.value[0] || auth.profile?.organizationId || ''
}
// 将表单未知值转换为组织标识集合
function organizationIdsOf(form:Record<string,unknown>):string[]{return Array.isArray(form.organizationIds)?form.organizationIds.map(String):[]}
// 跨组织同时新增时禁用单组织的部门岗位
function multiOrganization(form:Record<string,unknown>){return Array.isArray(form.organizationIds) && form.organizationIds.length>1}
// 新增切换组织时清除原组织的部门岗位
function clearReferences(form:Record<string,unknown>){form.departmentId=null;form.positionId=null}
// 保存时显式指定目标组织 不更改登录会话
async function saveUser(row:Row|null,body:Record<string,unknown>){
  const organization = (row?.organizationIds as string[]|undefined)?.[0] || (body.organizationIds as string[]|undefined)?.[0] || targetOf()
  const result = await request(row?'/users/'+row.id:'/users',{method:row?'PUT':'POST',body,headers:{'X-Organization-Id':organization}})
  const profile=auth.profile
  if(profile&&row?.id===profile.user.id){profile.user.displayName=String(body.displayName || '').trim();window.dispatchEvent(new Event('frame:profile-updated'))}
  return result
}
// 移出组织后由后端判断是否还需删除没有其他组织归属的账号
async function removeMembership(row:Row){
  record.value=row
  if(row.queryOrganizationId)rowOrganizations.set(row.id,String(row.queryOrganizationId))
  await state.run('membership:'+row.id,async()=>{
    await ElMessageBox.confirm(t('确定移出当前组织吗 如果该用户没有其他组织归属 将同时删除账号'),t('移出组织'),{type:'warning',confirmButtonText:t('移出组织'),cancelButtonText:t('取消')})
    await request('/users/'+row.id+'/membership',{method:'DELETE'})
    ElMessage.success(t('已移出组织'));await state.saved()
  })
}
const state: ReturnType<typeof useResourceList> = useResourceList(module,{
  initialize:scope.initialize,canPermission:scope.canPermission,
  can:action=>scope.can(action) && (action!=='reset-password' || !!auth.profile?.isAdministrator),
  defaults:()=>({organizationIds:[selectedOrganizationIds.value[0] || auth.profile?.organizationId].filter(Boolean)}),
  requests:{save:saveUser},actionWidth:300,
  cell:(row,column)=>column.key==='displayName'?h('span',{class:'table-user'},[h('span',{class:'mini-avatar'},String(row.displayName || '?').slice(0,1)),h('span',String(row.displayName || '—'))]):undefined,
  actions:row=>[
    ...(auth.can("organizations:update")?[h(ElButton,{link:true,onClick:()=>{record.value=row;personalAccessVisible.value=true}},()=>t("账号功能授权"))]:[]),
    ...(scope.canPermission('users:assign-roles')?[h(ElButton,{link:true,class:'action-edit',onClick:()=>{if(row.queryOrganizationId)rowOrganizations.set(row.id,String(row.queryOrganizationId));record.value=row;assignmentVisible.value=true}},()=>t('分配角色'))]:[]),
    ...(auth.profile?.isAdministrator && scope.canPermission('users:delete') && row.id!==auth.profile?.user.id?[h(ElButton,{link:true,class:'action-delete',disabled:!!state.busy.value,onClick:()=>removeMembership(row)},()=>t('移出组织'))]:[]),
    ...(state.can('reset-password')?[h(ElButton,{link:true,class:'action-edit',onClick:()=>{if(row.queryOrganizationId)rowOrganizations.set(row.id,String(row.queryOrganizationId));record.value=row;passwordVisible.value=true}},()=>t('重置密码'))]:[]),
  ],
})
// 已有账号通过独立入口加入组织 不重新设置其姓名或密码
function openExisting(){existing.userName='';existing.organizationIds=[selectedOrganizationIds.value[0] || auth.profile?.organizationId || ''].filter(Boolean);existingError.value='';existingVisible.value=true}
// 只提交账号和组织关系 不接收全局账号设置
async function addExisting(){
  if(existingSaving.value)return
  if(!existing.userName.trim() || !existing.organizationIds.length){existingError.value=t('请填写完整账号并选择组织');return}
  existingSaving.value=true;existingError.value=''
  try{await request('/users/existing',{method:'POST',body:existing,headers:{'X-Organization-Id':existing.organizationIds[0]!}});existingVisible.value=false;ElMessage.success(t('用户已加入组织'));await state.saved()}
  catch(cause){existingError.value=cause instanceof Error?cause.message:t('保存失败')}
  finally{existingSaving.value=false}
}
</script>
<template>
  <ResourceList :scope="scope" :state="state">
    <template #detail-header="{record:detail}"><AvatarPreview v-if="detail?.avatarData" :src="String(detail.avatarData)" :name="String(detail.displayName||'')" :size="72"/></template>
    <template #after-query><el-tooltip :content="t('分配账号级个人功能菜单、按钮及明确的只读数据授权')"><el-button v-if="auth.can('organizations:update')" :disabled="!!state.busy.value" @click="record=null;personalAccessVisible=true">{{t('账号功能授权')}}</el-button></el-tooltip><el-button v-if="scope.can('create')" class="action-associate" :disabled="!!state.busy.value" @click="openExisting">{{t('添加已有用户')}}</el-button></template>
    <template #field-email="{form,saving,editing}"><el-input :model-value="String(form.email || '')" @update:model-value="form.email=$event" maxlength="254"/><EmailCodeField v-if="String(form.email || '') !== (editing ? String(state.editRecord.value?.email || '') : '')" :model-value="{ challengeId: String(form.emailChallengeId || ''), code: String(form.emailCode || '') }" @update:model-value="form.emailChallengeId=$event.challengeId;form.emailCode=$event.code" :email="String(form.email || '')" :disabled="saving"/></template>
    <template #field-phone="{form,saving,editing}"><el-input :model-value="String(form.phone || '')" @update:model-value="form.phone=$event" maxlength="32"/><PhoneCodeField v-if="String(form.phone || '') !== (editing ? String(state.editRecord.value?.phone || '') : '')" :model-value="{ challengeId: String(form.phoneChallengeId || ''), code: String(form.phoneCode || '') }" @update:model-value="form.phoneChallengeId=$event.challengeId;form.phoneCode=$event.code" :phone="String(form.phone || '')" purpose="profile-phone" :disabled="saving"/></template>
    <template #field-avatarData="{form,saving,setPending}"><AvatarPicker :model-value="String(form.avatarData || '')" @update:model-value="form.avatarData=$event || ''" :name="String(form.displayName || '')" :disabled="saving" @busy="setPending" /></template>
    <template #field-organizationIds="{form,saving}"><UserOrganizations :model-value="organizationIdsOf(form)" @update:model-value="form.organizationIds=$event" :disabled="saving" @change="clearReferences(form)"/></template>
    <template #field-departmentId="{form,saving,editing}"><DorpSelect :model-value="form.departmentId == null ? null : String(form.departmentId)" @update:model-value="form.departmentId=$event" resource="departments" consumer="users" :action="editing?'update':'create'" value-mode="id" :organization-id="targetOf(form)" :disabled="saving || multiOrganization(form)" /></template>
    <template #field-positionId="{form,saving,editing}"><DorpSelect :model-value="form.positionId == null ? null : String(form.positionId)" @update:model-value="form.positionId=$event" resource="positions" consumer="users" :action="editing?'update':'create'" value-mode="id" :organization-id="targetOf(form)" :disabled="saving || multiOrganization(form)" /></template>
  </ResourceList>
  <el-dialog v-model="existingVisible" :title="t('添加已有用户')" width="min(520px, 95vw)" :show-close="!existingSaving" :close-on-click-modal="false" :close-on-press-escape="!existingSaving" draggable>
    <el-alert :title="t('把已注册的平台账号加入所选组织，沿用原账号登录；个人数据仍归该账号。')" type="info" :closable="false" show-icon style="margin-bottom:16px"/><el-alert v-if="existingError" :title="existingError" type="error" :closable="false"/>
    <el-form label-width="100px" :disabled="existingSaving" @submit.prevent="addExisting"><el-form-item :label="t('登录账号')" required><el-input v-model="existing.userName" maxlength="100" :placeholder="t('填写已存在的共享账号')"/></el-form-item><el-form-item :label="t('所属组织')" required><UserOrganizations v-model="existing.organizationIds" :disabled="existingSaving"/></el-form-item></el-form>
    <template #footer><el-button :disabled="existingSaving" @click="existingVisible=false">{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="existingSaving" @click="addExisting">{{t('保存')}}</el-button></template>
  </el-dialog>
  <AssignmentDialog v-model="assignmentVisible" :module="module" :record="record" :assignment="assignment" :load-options="()=>adminApi.options('users',record!.id,'roles')" :load-relations="()=>adminApi.relations('users',record!.id,'roles')" :save-relations="ids=>adminApi.assign('users',record!.id,'roles',ids)" @saved="state.saved" />
  <PersonalAccessDialog v-model="personalAccessVisible" :user-id="record?.id" :name="String(record?.displayName || record?.userName || '')" />
  <PasswordDialog v-model="passwordVisible" :user-id="record?.id" :user-name="String(record?.displayName || '')" :reset="password=>adminApi.resetPassword(record!.id,password)" @saved="state.saved" />
</template>

<style scoped>
.action-associate{--el-button-bg-color:#536785;--el-button-border-color:#536785;--el-button-text-color:#fff;--el-button-hover-bg-color:#667b9b;--el-button-hover-border-color:#667b9b;--el-button-hover-text-color:#fff}
</style>
