<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { reactive, ref, watch } from 'vue'
import { request } from '@/api/Common/client'
import { authApi } from '@/api/Common/admin'
import PhoneCodeField from '@/components/Common/Authorization/PhoneCodeField.vue'
import { t } from '@/i18n'
const visible=defineModel<boolean>({default:false})
const busy=ref(false),error=ref(''),success=ref(''),proof=ref({challengeId:'',code:''})
const form=reactive({organizationName:'',organizationCode:'',phone:''})
const rows=ref<{id:string;organizationName:string;status:string;reviewNote:string}[]>([])
const labels:Record<string,string>={pending:'待审核',processing:'创建中',approved:'已通过',rejected:'已驳回',failed:'创建失败'}
async function reload(){rows.value=await request('/auth/my-organization-applications')}
watch(visible,value=>{if(value){error.value='';success.value='';void Promise.all([reload(),authApi.personalProfile().then(profile=>{form.phone=profile.phone||''})]).catch(cause=>{error.value=cause instanceof Error?cause.message:t('读取失败')})}})
async function submit(){
  if(busy.value)return;busy.value=true;error.value='';success.value=''
  try{await request('/auth/my-organization-applications',{method:'POST',body:{...form,...proof.value}});success.value=t('组织申请已提交，请等待平台管理员审核');proof.value={challengeId:'',code:''};await reload()}
  catch(cause){error.value=cause instanceof Error?cause.message:t('提交失败')}finally{busy.value=false}
}
</script>
<template>
  <el-dialog v-model="visible" :title="t('申请注册组织')" width="640px" :close-on-click-modal="false" :show-close="!busy">
    <el-alert :title="t('使用当前账号申请组织，审核通过后加入新组织，个人数据无需搬迁。')" type="info" :closable="false"/>
    <el-alert v-if="error" :title="error" type="error" :closable="false"/><el-alert v-if="success" :title="success" type="success" :closable="false"/>
    <el-form label-position="top" :disabled="busy" @submit.prevent="submit"><el-form-item :label="t('组织名称')" required><el-input v-model="form.organizationName" maxlength="100"/></el-form-item><el-form-item :label="t('组织编码')" required><el-input v-model="form.organizationCode" maxlength="100"/></el-form-item><el-form-item :label="t('手机号')" required><el-input v-model="form.phone" maxlength="32"/><PhoneCodeField v-model="proof" :phone="form.phone" purpose="organization-application" :disabled="busy"/></el-form-item></el-form>
    <el-table :data="rows" max-height="220"><el-table-column prop="organizationName" :label="t('组织名称')"/><el-table-column :label="t('状态')" width="110"><template #default="{row}">{{t(labels[row.status]||row.status)}}</template></el-table-column><el-table-column prop="reviewNote" :label="t('审核说明')"/></el-table>
    <template #footer><RefreshButton :disabled="busy" @click="reload" label="刷新" /><el-button class="action-save" type="primary" :loading="busy" @click="submit"><AppIcon name="check" :size="16" />{{t('提交申请')}}</el-button></template>
  </el-dialog>
</template>
