<!-- 页面路由 /login 后端目录 api/Authentication -->
<script setup lang="ts">
import { reactive, ref, onMounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { t } from '@/i18n'
import LanguageSwitch from '@/components/Common/Ui/LanguageSwitch.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import PhoneCodeField from '@/components/Common/Authorization/PhoneCodeField.vue'
import { useAuthStore } from '@/stores/auth'
import { authApi, type Row, type RegistrationSettings } from '@/api/Common/admin'
import { request } from '@/api/Common/client'
const auth = useAuthStore(), router = useRouter(), route = useRoute()
const form = reactive({ userName: '', password: '' })
const mode = ref<'login' | 'user' | 'organization'>('login'), busy = ref(false), error = ref(''), success = ref('')
const settingsLoading = ref(false), settingsError = ref('')
const settings = ref<RegistrationSettings>(), organizations = ref<Row[]>([]), organizationId = ref('')
const signup = reactive({ organizationName: '', organizationCode: '', userName: '', displayName: '', phone: '', password: '', confirm: '' })
const proof = ref({ challengeId: '', code: '' })
async function loadRegistrationSettings() {
  if (settingsLoading.value) return
  settingsLoading.value = true; settingsError.value = ''
  try { settings.value = await authApi.registrationSettings() }
  catch (cause) { settingsError.value = cause instanceof Error ? cause.message : t('注册设置读取失败') }
  finally { settingsLoading.value = false }
}
onMounted(loadRegistrationSettings)
// 修改凭据后清除之前验证得到的组织范围
watch(() => [form.userName, form.password], () => { organizations.value = []; organizationId.value = '' })
watch(mode, () => { error.value = ''; proof.value = { challengeId: '', code: '' } })
async function login() {
  if (busy.value || auth.loading) return
  error.value = ''; busy.value = true
  try {
    if (!form.userName.trim() || !form.password) throw new Error(t('请填写账号和密码'))
    if (!organizations.value.length) {
      organizations.value = await authApi.organizations(form.userName.trim(), form.password)
      if (!organizations.value.length) organizationId.value = '0'
      if (organizations.value.length === 1) organizationId.value = organizations.value[0]!.id
      else if (organizations.value.length > 1) return
    }
    if (!organizationId.value) throw new Error(t('请选择登录组织'))
    await auth.login(form.userName, form.password, organizationId.value)
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/'
    await router.replace(redirect.startsWith('/') && !redirect.startsWith('//') && !redirect.startsWith('/login') ? redirect : '/')
  } catch (cause) { error.value = cause instanceof Error ? cause.message : t('登录失败') }
  finally { busy.value = false }
}
async function register() {
  if (busy.value) return
  busy.value = true; error.value = ''; success.value = ''
  try {
    if (!signup.userName.trim() || !signup.displayName.trim()) throw new Error(t('请完整填写账号信息'))
    if (mode.value === 'user' && signup.password !== signup.confirm) throw new Error(t('两次密码不一致'))
    const common = { userName: signup.userName.trim(), displayName: signup.displayName.trim(), phone: signup.phone.trim(), challengeId: proof.value.challengeId, code: proof.value.code }
    if (mode.value === 'organization') {
      await request('/auth/organization-applications', { public: true, method: 'POST', body: { ...common, organizationName: signup.organizationName, organizationCode: signup.organizationCode } })
      mode.value = 'login'; success.value = t('组织申请已提交，请等待平台管理员审核')
    } else {
      await request('/auth/register', { public: true, method: 'POST', body: { ...common, password: signup.password } })
      mode.value = 'login'; success.value = t('注册成功，可使用账号密码登录个人空间')
    }
    form.userName = signup.userName; form.password = ''; signup.password = ''; signup.confirm = ''
  } catch (cause) { error.value = cause instanceof Error ? cause.message : t('提交失败') }
  finally { busy.value = false }
}
</script>
<template>
  <div class="login-page"><aside class="login-brand"><div class="brand-lockup"><span class="brand-mark">F</span><span>Frame<span class="brand-subtitle">ADMIN WORKSPACE</span></span></div><div class="login-brand-content"><div class="brand-kicker">{{ t('一个工作台，连接整个团队') }}</div><h1>{{ t('让管理') }}<br />{{ t('清晰有序。') }}</h1><p>{{ t('统一管理人员、组织与权限，') }}<br />{{ t('让每一次操作都有迹可循。') }}</p><div class="brand-visual"><div class="visual-grid"><span/><span/><span/><span/><span/><span/></div><div class="visual-pill"><i/>{{ t('系统管理 · 组织协作 · 操作审计') }}</div></div></div><div class="brand-footer">{{ t('Frame · 后台管理平台') }}</div></aside>
  <main class="login-main"><div class="login-box"><div class="login-language"><LanguageSwitch/></div><div class="eyebrow">{{ t('欢迎回来') }}</div><h2>{{ t(mode === 'login' ? '登录工作台' : mode === 'user' ? '注册用户' : '注册组织') }}</h2><p v-if="mode !== 'login'" class="login-description">{{ t(mode === 'user' ? '验证手机号后即可注册并使用个人空间。' : '验证手机号并提交申请，审核结果将通过短信通知。') }}</p>
  <el-alert v-if="error" :title="error" type="error" :closable="false" class="dialog-alert"/><el-alert v-if="success" :title="success" type="success" :closable="false" class="dialog-alert"/>
  <form v-if="mode === 'login'" @submit.prevent="login">
    <label>{{ t('账号') }}</label><el-input v-model="form.userName" autocomplete="username" size="large" :disabled="busy" :placeholder="t('请输入登录账号')"/>
    <label>{{ t('密码') }}</label><el-input v-model="form.password" type="password" show-password autocomplete="current-password" size="large" :disabled="busy" :placeholder="t('请输入密码')"/>
    <template v-if="organizations.length > 1"><label>{{ t('登录组织') }}</label><el-select v-model="organizationId" size="large" style="width:100%" :disabled="busy" :placeholder="t('请选择组织')"><el-option v-for="item in organizations" :key="item.id" :value="item.id" :label="String(item.name)"/></el-select></template>
    <el-button type="primary" size="large" native-type="submit" class="login-submit" :loading="busy || auth.loading">{{ t(organizations.length > 1 ? '进入组织' : '登录') }}<AppIcon name="arrow" :size="17"/></el-button>
    <p class="login-footnote">{{ t('如果是小程序用户，请扫码登录') }} <el-button link type="primary" @click="ElMessage.info(t('功能暂未实现'))"><AppIcon name="arrow" :size="16" />{{ t('扫码登录') }}</el-button></p>
  </form>
  <form v-else class="registration-form" @submit.prevent="register">
    <template v-if="mode === 'organization'"><label>{{ t('组织名称') }}</label><el-input v-model="signup.organizationName" :maxlength="settings?.nameMaxLength" :disabled="busy"/><label>{{ t('组织编码') }}</label><el-input v-model="signup.organizationCode" :maxlength="settings?.codeMaxLength" :disabled="busy"/></template>
    <label>{{ t('登录账号') }}</label><el-input v-model="signup.userName" :maxlength="settings?.userNameMaxLength" :disabled="busy" autocomplete="username"/>
    <label>{{ t('显示名称') }}</label><el-input v-model="signup.displayName" :maxlength="settings?.nameMaxLength" :disabled="busy"/>
    <label>{{ t('手机号') }}</label><el-input v-model="signup.phone" maxlength="32" :disabled="busy" autocomplete="tel"/>
    <label>{{ t('手机验证码') }}</label><PhoneCodeField public v-model="proof" :phone="signup.phone" :purpose="mode === 'organization' ? 'organization-application' : 'demo-register'" :disabled="busy"/>
    <template v-if="mode === 'user'"><label>{{ t('密码') }}</label><el-input v-model="signup.password" type="password" show-password autocomplete="new-password" :disabled="busy"/><label>{{ t('确认密码') }}</label><el-input v-model="signup.confirm" type="password" show-password :disabled="busy"/></template>
    <el-button native-type="submit" type="primary" size="large" class="login-submit" :loading="busy"><AppIcon name="plus" :size="16" />{{ t(mode === 'user' ? '注册' : '提交组织申请') }}</el-button>
  </form>
  <el-alert v-if="settingsError && mode === 'login'" :title="settingsError" type="error" :closable="false" class="dialog-alert"><el-button link type="primary" :loading="settingsLoading" @click="loadRegistrationSettings"><AppIcon name="refresh" :size="16" />{{ t('重试') }}</el-button></el-alert>
  <div class="login-footnote"><el-button v-if="mode !== 'login'" link type="primary" :disabled="busy" @click="mode = 'login'"><AppIcon name="back" :size="16" />{{ t('返回登录') }}</el-button><el-button v-if="mode === 'login' && settings?.demoRegistrationEnabled !== false" link type="success" :disabled="busy || !settings" :loading="settingsLoading" @click="mode = 'user'">{{ t('注册用户') }}</el-button><el-button v-if="mode === 'login' && settings?.organizationApplicationsEnabled" link type="success" @click="mode = 'organization'">{{ t('注册组织') }}</el-button></div>
  </div><div class="login-copyright">{{ t('Frame 管理平台') }}</div></main></div>
</template>
