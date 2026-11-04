<!-- 密码输入校验及修改对话框，用户重置请求由页面传入。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

import { reactive, ref, watch, computed } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { authApi, type Id } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
const props = defineProps<{
  userId?: Id
  userName?: string
  reset?: (password: string) => Promise<unknown>
}>()
const visible = defineModel<boolean>({ default: false })
const emit = defineEmits<{ saved: [] }>()
const form = reactive({ currentPassword: '', password: '', confirm: '' })
const formRef = ref<FormInstance>()
const saving = ref(false)
const error = ref('')
const rules = computed<FormRules>(() => ({
  currentPassword: [{ required: true, message: t('请填写原密码'), trigger: 'blur' }],
  password: [
    { required: true, message: t('请填写新密码'), trigger: 'blur' },
    {
      min: auth.settings?.passwordMinLength,
      max: auth.settings?.passwordMaxLength,
      message: t('密码为 {0}–{1} 位', [
        auth.settings?.passwordMinLength,
        auth.settings?.passwordMaxLength,
      ]),
      trigger: 'blur',
    },
  ],
  confirm: [
    {
      validator: (_rule, value, callback) =>
        callback(value === form.password ? undefined : new Error(t('两次密码不一致'))),
      trigger: 'blur',
    },
  ],
}))
watch(visible, (value) => {
  if (value) {
    Object.assign(form, { currentPassword: '', password: '', confirm: '' })
    error.value = ''
    formRef.value?.clearValidate()
  }
})
// 提交当前编辑内容并处理保存结果
async function save() {
  if (!(await formRef.value?.validate().catch(() => false))) return
  saving.value = true
  error.value = ''
  try {
    if (props.userId && props.reset) await props.reset(form.password)
    else await authApi.password(form.currentPassword, form.password)
    visible.value = false
    ElMessage.success(
      props.userId ? t('密码已重置，该账号需重新登录') : t('密码已修改，请重新登录'),
    )
    emit('saved')
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('密码修改失败')
  } finally {
    saving.value = false
  }
}
</script>
<template>
  <el-dialog draggable
    v-model="visible"
    :title="userId ? t('重置密码 · {0}', [userName || userId]) : t('修改密码')"
    width="460px"
    :close-on-click-modal="false"
    :close-on-press-escape="!saving"
    :show-close="!saving"
    destroy-on-close
  >
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" class="dialog-alert" />
    <el-form
      ref="formRef"
      :model="form"
      :rules="rules"
      label-position="right"
      label-width="120px"
      @submit.prevent="save"
    >
      <el-form-item v-if="!userId" :label="t('原密码')" prop="currentPassword"
        ><el-input
          v-model="form.currentPassword"
          type="password"
          show-password
          autocomplete="current-password"
      /></el-form-item>
      <el-form-item :label="t('新密码')" prop="password"
        ><el-input
          v-model="form.password"
          type="password"
          show-password
          autocomplete="new-password"
          :maxlength="auth.settings?.passwordMaxLength"
      /></el-form-item>
      <el-form-item :label="t('确认新密码')" prop="confirm"
        ><el-input
          v-model="form.confirm"
          type="password"
          show-password
          autocomplete="new-password"
          :maxlength="auth.settings?.passwordMaxLength"
      /></el-form-item>
      <p class="field-hint">
        {{ t('至少') }}{{ t(auth.settings?.passwordMinLength)
        }}{{ t('位。修改后，这个账号需要在所有设备上重新登录。') }}
      </p>
    </el-form>
    <template #footer
      ><el-button class="action-close" :disabled="saving" @click="visible = false"
        ><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button
      ><el-button class="action-edit" type="primary" :loading="saving" @click="save"
        ><AppIcon name="edit" :size="16" />{{ t('确认修改') }}</el-button
      ></template
    >
  </el-dialog>
</template>
