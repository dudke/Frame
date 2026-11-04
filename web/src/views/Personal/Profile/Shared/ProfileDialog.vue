<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { phonePattern, emailPattern } from '@/components/Common/Form/contact-validation'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import EmailCodeField from '@/components/Common/Authorization/EmailCodeField.vue'
import PhoneCodeField from '@/components/Common/Authorization/PhoneCodeField.vue'
import AvatarPicker from '@/components/Common/Files/AvatarPicker.vue'
import { reactive, ref, watch } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { authApi, type PersonalProfile } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
const visible = defineModel<boolean>({ default: false })
const emit = defineEmits<{saved: [profile: PersonalProfile]}>()
const auth = useAuthStore()
const form = reactive<PersonalProfile>({displayName:'',phone:'',email:'',gender:'',avatarData:''})
const originalEmail = ref(''), emailProof = ref({ challengeId: '', code: '' })
const originalPhone = ref(''), proof = ref({ challengeId: '', code: '' })
const formRef = ref<FormInstance>()
const loading = ref(false)
const loaded = ref(false)
const saving = ref(false)
const processing = ref(false)
const error = ref('')
let revision = 0
const rules: FormRules = {
  gender: [{required:true,type:'enum',enum:['male','female'],message:t('请选择男或女'),trigger:'change'}],
  displayName: [{required:true,message:t('请填写姓名'),trigger:'blur'},{max:100,message:t('姓名最多 100 个字符'),trigger:'blur'}],
  phone: [{max:32,message:t('手机号最多 32 个字符'),trigger:'blur'},{pattern:phonePattern,message:t('手机号格式不正确'),trigger:'blur'}],
  email: [{pattern:emailPattern,message:t('邮箱格式不正确'),trigger:'blur'},{max:254,message:t('邮箱最多 254 个字符'),trigger:'blur'}],
}
// 打开时按需读取本人资料 关闭后忽略旧请求
watch(visible, async open => {
  const current = ++revision
  error.value = ''
  if (!open) return
  loaded.value = false
  loading.value = true
  try {
    const profile = await authApi.personalProfile()
    if (current === revision) {originalEmail.value = profile.email || ''; emailProof.value = { challengeId: '', code: '' }; originalPhone.value = profile.phone || ''; proof.value = { challengeId: '', code: '' }; Object.assign(form,{displayName:profile.displayName || '',phone:profile.phone || '',email:profile.email || '',gender:profile.gender || '',avatarData:profile.avatarData || ''}); loaded.value = true; formRef.value?.clearValidate()}
  } catch (cause) {
    if (current === revision) error.value = cause instanceof Error ? cause.message : t('资料读取失败')
  } finally {if (current === revision) loading.value = false}
})
// 只提交可编辑资料 不修改账号和权限 保存后刷新名称
async function save() {
  if (!loaded.value || saving.value || loading.value || processing.value || !(await formRef.value?.validate().catch(()=>false))) return
  saving.value = true; error.value = ''
  try {
    await authApi.saveProfile({...form, emailChallengeId: emailProof.value.challengeId, emailCode: emailProof.value.code, phoneChallengeId: proof.value.challengeId, phoneCode: proof.value.code})
    if (auth.profile) auth.profile.user.displayName = form.displayName.trim()
    emit('saved',{...form})
    visible.value = false
    ElMessage.success(t('个人资料已保存'))
  } catch (cause) {error.value = cause instanceof Error ? cause.message : t('保存失败')}
  finally {saving.value = false}
}
</script>
<template>
  <el-dialog v-model="visible" :title="t('个人资料')" width="min(560px, 95vw)" :close-on-click-modal="false" :close-on-press-escape="!saving && !processing" :show-close="!saving && !processing" draggable>
    <div v-loading="loading">
      <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
      <el-form ref="formRef" :model="form" :rules="rules" label-width="90px" :disabled="loading || saving || processing" @submit.prevent="save">
        <AvatarPicker :model-value="form.avatarData" @update:model-value="form.avatarData=$event || ''" :name="form.displayName" :disabled="loading || saving" @busy="processing=$event" />
        <el-form-item :label="t('登录账号')"><el-input :model-value="auth.profile?.user.userName" disabled /></el-form-item>
        <el-form-item :label="t('姓名')" prop="displayName"><el-input v-model="form.displayName" maxlength="100" /></el-form-item>
        <el-form-item :label="t('手机号')" prop="phone"><el-input v-model="form.phone" maxlength="32" /></el-form-item>
        <el-form-item v-if="form.phone !== originalPhone" :label="t('手机验证码')"><PhoneCodeField v-model="proof" :phone="form.phone" purpose="profile-phone" :disabled="saving"/></el-form-item>
        <el-form-item :label="t('邮箱')" prop="email"><el-input v-model="form.email" maxlength="254" /></el-form-item>
        <el-form-item v-if="form.email !== originalEmail" :label="t('邮箱验证码')"><EmailCodeField v-model="emailProof" :email="form.email" :disabled="saving"/></el-form-item>
        <el-form-item :label="t('性别')" prop="gender"><DictionarySelect :model-value="form.gender" @update:model-value="form.gender=$event as PersonalProfile['gender']" type="sys_gender" login-organization/></el-form-item>
      </el-form>
    </div>
    <template #footer><el-button class="action-close" :disabled="saving || processing" @click="visible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="saving" :disabled="!loaded || loading || processing" @click="save"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template>
  </el-dialog>
</template>

