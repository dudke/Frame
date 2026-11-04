<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { reactive, onMounted } from 'vue'
import { request } from '@/api/Common/client'
import { t } from '@/i18n'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
const {busy,error,run}=useIntegrationPage()
const form=reactive({demoRegistrationEnabled:true,organizationApplicationsEnabled:true,miniProgramRegistrationEnabled:true,publicWebUrl:'',emailCodeLifetimeSeconds:300,emailResendSeconds:60,emailMaxAttempts:5})
onMounted(()=>void run(async()=>{Object.assign(form,await request('/system/registration-policy',{loginOrganization:true}))}))
async function save(){await request('/system/registration-policy',{method:'PUT',body:form,loginOrganization:true})}
</script>
<template><el-alert v-if="error" :title="error" type="error" :closable="false"/><el-form label-position="top" :disabled="busy"><el-form-item :label="t('演示组织用户注册')"><el-switch v-model="form.demoRegistrationEnabled"/></el-form-item><el-form-item :label="t('组织申请注册')"><el-switch v-model="form.organizationApplicationsEnabled"/></el-form-item><el-form-item :label="t('小程序微信手机号注册')"><el-switch v-model="form.miniProgramRegistrationEnabled"/></el-form-item><el-form-item :label="t('注册成功通知网址')"><el-input v-model="form.publicWebUrl" maxlength="500" placeholder="https://example.com"/></el-form-item><el-form-item :label="t('邮箱验证码有效期（秒）')"><el-input-number v-model="form.emailCodeLifetimeSeconds" :min="60" :max="1800"/></el-form-item><el-form-item :label="t('邮箱验证码重发间隔（秒）')"><el-input-number v-model="form.emailResendSeconds" :min="30" :max="600"/></el-form-item><el-form-item :label="t('邮箱验证码最多尝试次数')"><el-input-number v-model="form.emailMaxAttempts" :min="1" :max="10"/></el-form-item><el-button class="action-save" type="primary" @click="run(save,'保存成功')"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></el-form><p>{{t('验证码模式、短信供应商凭据、演示组织编码及初始密码由 appsettings 或环境变量维护。')}}</p></template>
