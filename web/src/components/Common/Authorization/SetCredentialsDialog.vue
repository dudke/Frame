<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { reactive, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { request } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
const auth=useAuthStore(),router=useRouter(),visible=ref(false),busy=ref(false),error=ref('')
const form=reactive({userName:'',password:'',confirm:''})
watch(()=>auth.profile?.requiresCredentials,value=>{visible.value=!!value},{immediate:true})
async function save(){if(busy.value)return;error.value='';if(form.password!==form.confirm){error.value=t('两次密码不一致');return}busy.value=true;try{await request('/auth/credentials',{method:'PUT',body:{userName:form.userName,password:form.password},loginOrganization:true});auth.clear();await router.replace('/login')}catch(cause){error.value=cause instanceof Error?cause.message:t('保存失败')}finally{busy.value=false}}
</script>
<template><el-dialog v-model="visible" :title="t('设置账号和密码')" width="480px" :close-on-click-modal="false" :show-close="false"><el-alert :title="t('你已通过微信注册，请设置网页账号和密码。保存后使用新凭据重新登录。')" type="info" :closable="false"/><el-alert v-if="error" :title="error" type="error" :closable="false"/><el-form label-position="top" :disabled="busy"><el-form-item :label="t('登录账号')"><el-input v-model="form.userName" autocomplete="username"/></el-form-item><el-form-item :label="t('密码')"><el-input v-model="form.password" type="password" show-password autocomplete="new-password"/></el-form-item><el-form-item :label="t('确认密码')"><el-input v-model="form.confirm" type="password" show-password/></el-form-item></el-form><template #footer><el-button class="action-save" type="primary" :loading="busy" @click="save"><AppIcon name="check" :size="16" />{{t('保存并重新登录')}}</el-button></template></el-dialog></template>
