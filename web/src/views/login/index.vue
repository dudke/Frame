<!-- 页面路由 /login
后端目录 api/Authentication
-->
<!-- 账号登录、组织选择与注册页面。 -->
<script setup lang="ts">
import { t } from '@/i18n'
import LanguageSwitch from '@/components/common/ui/LanguageSwitch.vue'

import { reactive, ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { authApi, type Row, type RegistrationSettings } from '@/api/common/admin'
import AppIcon from '@/components/common/ui/AppIcon.vue'
const auth = useAuthStore()
const router = useRouter()
const route = useRoute()
const form = reactive({ userName: '', password: '' })
const error = ref('')
const registering = ref(false),
  registered = ref('')
const registration = ref<RegistrationSettings | null>(null)
const signup = reactive({
  organizationName: '',
  organizationCode: '',
  userName: '',
  displayName: '',
  password: '',
  confirm: '',
})
onMounted(async () => {
  void loadOrganizations()
  try {
    registration.value = await authApi.registrationSettings()
  } catch {
    /* 登录不依赖注册配置请求 */
  }
})
// 校验注册信息并创建账号
async function register() {
  error.value = ''
  registered.value = ''
  if (!registration.value) return
  if (!signup.organizationName.trim() || !signup.displayName.trim() || !signup.userName.trim()) {
    error.value = t('请完整填写组织和账号信息')
    return
  }
  if (signup.password !== signup.confirm) {
    error.value = t('两次密码不一致')
    return
  }
  if (
    signup.password.length < registration.value.passwordMinLength ||
    signup.password.length > registration.value.passwordMaxLength
  ) {
    error.value = t('密码长度为 {0}–{1} 位', [
      registration.value.passwordMinLength,
      registration.value.passwordMaxLength,
    ])
    return
  }
  choosing.value = true
  try {
    const result = await authApi.register(
      {
        organizationName: signup.organizationName.trim(),
        organizationCode: signup.organizationCode,
        userName: signup.userName.trim(),
        displayName: signup.displayName.trim(),
        password: signup.password,
      },
      (registration.value.timeoutSeconds + 15) * 1000,
    )
    form.userName = signup.userName
    form.password = ''
    signup.password = ''
    signup.confirm = ''
    registering.value = false
    registered.value = t('组织“{0}”已创建，请输入密码登录', [result.name])
    await loadOrganizations()
    organizationId.value = result.id
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('注册失败')
  } finally {
    choosing.value = false
  }
}
const organizations = ref<Row[]>([])
const organizationId = ref('')
const choosing = ref(false)
// 页面初始化加载组织 修改账号密码不重复查询
async function loadOrganizations() {
  choosing.value = true
  error.value = ''
  try {
    organizations.value = await authApi.organizations()
    organizationId.value = organizations.value[0]?.id || ''
    if (!organizations.value.length) error.value = t('没有可登录的组织，请联系管理员')
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('组织读取失败')
  } finally {
    choosing.value = false
  }
}
// 校验表单后提交当前操作
async function submit() {
  if (auth.loading || choosing.value) return
  if (!form.userName.trim() || !form.password) {
    error.value = t('请填写账号和密码')
    return
  }
  error.value = ''
  try {
    if (!organizationId.value) {
      error.value = t('请选择登录组织')
      return
    }
    await auth.login(form.userName, form.password, organizationId.value)
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/'
    await router.replace(
      redirect.startsWith('/') && !redirect.startsWith('//') && !redirect.startsWith('/login')
        ? redirect
        : '/',
    )
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('登录失败，请稍后重试')
  } finally {
    choosing.value = false
  }
}
// 切换登录与注册表单
function toggleRegistration() {
  registering.value = !registering.value
  error.value = ''
  registered.value = ''
}
</script>
<template>
  <div class="login-page">
    <aside class="login-brand">
      <div class="brand-lockup">
        <span class="brand-mark">F</span
        ><span>Frame<span class="brand-subtitle">ADMIN WORKSPACE</span></span>
      </div>
      <div class="login-brand-content">
        <div class="brand-kicker">{{ t('一个工作台，连接整个团队') }}</div>
        <h1>{{ t('让管理') }}<br />{{ t('清晰有序。') }}</h1>
        <p>{{ t('统一管理人员、组织与权限，') }}<br />{{ t('让每一次操作都有迹可循。') }}</p>
        <div class="brand-visual">
          <div class="visual-grid"><span /><span /><span /><span /><span /><span /></div>
          <div class="visual-pill"><i />{{ t('系统管理 · 组织协作 · 操作审计') }}</div>
        </div>
      </div>
      <div class="brand-footer">{{ t('Frame · 后台管理平台') }}</div>
    </aside>
    <main class="login-main">
      <div class="login-box">
        <div class="login-language"><LanguageSwitch /></div>
        <div class="login-mobile-brand"><span class="brand-mark">F</span>Frame</div>
        <div class="eyebrow">{{ t('欢迎回来') }}</div>
        <h2>{{ t(registering ? t('创建组织与账号') : t('登录工作台')) }}</h2>
        <p class="login-description">
          {{
            t(
              registering
                ? t('独立组织，独立数据库。创建后管理自己的团队。')
                : t('填写账号密码，选择组织后直接登录。'),
            )
          }}
        </p>
        <el-alert
          v-if="registered"
          :title="t(registered)"
          type="success"
          :closable="false"
          class="dialog-alert"
        />
        <form v-if="!registering" @submit.prevent="submit">
          <el-alert
            v-if="error"
            :title="t(error)"
            type="error"
            :closable="false"
            show-icon
            class="dialog-alert"
          />
          <label for="login-account">{{ t('账号') }}</label
          ><el-input
            id="login-account"
            v-model="form.userName"
            :placeholder="t('请输入登录账号')"
            autocomplete="username"
            size="large"
            :maxlength="registration?.userNameMaxLength"
            :disabled="auth.loading || choosing"
            ><template #prefix><AppIcon name="users" :size="18" /></template
          ></el-input>
          <label for="login-password">{{ t('密码') }}</label
          ><el-input
            id="login-password"
            v-model="form.password"
            type="password"
            :placeholder="t('请输入密码')"
            autocomplete="current-password"
            size="large"
            :maxlength="registration?.passwordMaxLength"
            :disabled="auth.loading || choosing"
            show-password
            ><template #prefix><AppIcon name="key" :size="18" /></template
          ></el-input>
            <label for="login-organization">{{ t('登录组织') }}</label>
            <el-select
              id="login-organization"
              v-model="organizationId"
              :placeholder="t('请选择组织')"
              size="large"
              style="width: 100%"
              :loading="choosing"
              :disabled="auth.loading || choosing"
            >
              <el-option
                v-for="org in organizations"
                :key="org.id"
                :label="String(org.name)"
                :value="org.id"
              />
            </el-select>
          <el-button v-if="!organizations.length && !choosing" link type="primary" @click="loadOrganizations">{{ t('重新加载组织') }}</el-button>
          <el-button
            type="primary"
            size="large"
            native-type="submit"
            :loading="auth.loading || choosing"
            class="login-submit action-query"
            >{{ t('登录')
            }}<AppIcon name="arrow" :size="17"
          /></el-button>
        </form>
        <form v-else @submit.prevent="register" class="registration-form">
          <el-alert
            v-if="error"
            :title="t(error)"
            type="error"
            :closable="false"
            class="dialog-alert"
          />
          <label for="register-org">{{ t('组织名称') }}</label
          ><el-input
            id="register-org"
            v-model="signup.organizationName"
            :maxlength="registration?.nameMaxLength"
            :disabled="choosing"
            :placeholder="t('例如 星河科技')"
          />
          <label for="register-code">{{ t('组织编码') }}</label
          ><el-input
            id="register-code"
            v-model="signup.organizationCode"
            :maxlength="registration?.codeMaxLength"
            :disabled="choosing"
            :placeholder="t('例如 xinghe，创建后不可更改')"
          />
          <label for="register-account">{{ t('登录账号') }}</label
          ><el-input
            id="register-account"
            v-model="signup.userName"
            :maxlength="registration?.userNameMaxLength"
            autocomplete="username"
            :disabled="choosing"
          />
          <label for="register-name">{{ t('显示名称') }}</label
          ><el-input
            id="register-name"
            v-model="signup.displayName"
            :maxlength="registration?.nameMaxLength"
            :disabled="choosing"
          />
          <label for="register-password">{{ t('密码') }}</label
          ><el-input
            id="register-password"
            v-model="signup.password"
            type="password"
            autocomplete="new-password"
            show-password
            :maxlength="registration?.passwordMaxLength"
            :disabled="choosing"
          />
          <label for="register-confirm">{{ t('确认密码') }}</label
          ><el-input
            id="register-confirm"
            v-model="signup.confirm"
            type="password"
            autocomplete="new-password"
            show-password
            :maxlength="registration?.passwordMaxLength"
            :disabled="choosing"
          />
          <el-button
            type="primary"
            size="large"
            native-type="submit"
            :loading="choosing"
            class="login-submit action-query"
            ><AppIcon name="plus" :size="16" />{{
              t(choosing ? t('正在创建组织数据库…') : t('确认注册并创建组织'))
            }}</el-button
          >
        </form>
        <div v-if="registration?.enabled" class="login-footnote">
          <el-button
            link
            type="primary"
            :disabled="choosing || auth.loading"
            @click="toggleRegistration"
            ><AppIcon name="close" :size="16" />{{
              t(registering ? t('已有账号，返回登录') : t('没有组织？注册新组织'))
            }}</el-button
          >
        </div>
      </div>
      <div class="login-copyright">{{ t('Frame 管理平台') }}</div>
    </main>
  </div>
</template>
