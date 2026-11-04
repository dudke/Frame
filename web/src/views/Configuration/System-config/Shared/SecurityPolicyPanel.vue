<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { onMounted, reactive } from 'vue'
import { request } from '@/api/Common/client'
import { refreshAppearance } from '@/stores/appearance'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { t } from '@/i18n'
interface Policy { passwordMinLength: number; passwordMaxLength: number; lockoutAttempts: number; lockoutMinutes: number; requireDigit: boolean; requireUppercase: boolean; requireLowercase: boolean; requireNonAlphanumeric: boolean }
const {busy,error,run,confirm} = useIntegrationPage()
const draft = reactive<Policy>({passwordMinLength:8,passwordMaxLength:128,lockoutAttempts:5,lockoutMinutes:15,requireDigit:true,requireUppercase:false,requireLowercase:false,requireNonAlphanumeric:false})
const checks = [{key:'requireDigit' as const,label:'必须包含数字'}, {key:'requireUppercase' as const,label:'必须包含大写字母'}, {key:'requireLowercase' as const,label:'必须包含小写字母'}, {key:'requireNonAlphanumeric' as const,label:'必须包含特殊字符'}]
// 读取当前功能数据并更新加载状态
async function load() { Object.assign(draft, await request<Policy>('/security-policy', {loginOrganization:true})) }
// 提交当前编辑内容并处理保存结果
async function save() {
  if (draft.passwordMinLength > draft.passwordMaxLength) throw new Error(t('密码最小长度不能大于最大长度'))
  await confirm('此策略影响所有组织的共享账号，新密码按新规则校验，已有锁定不会提前解除，是否继续？')
  const body = {passwordMinLength:draft.passwordMinLength,passwordMaxLength:draft.passwordMaxLength,lockoutAttempts:draft.lockoutAttempts,lockoutMinutes:draft.lockoutMinutes,requireDigit:draft.requireDigit,requireUppercase:draft.requireUppercase,requireLowercase:draft.requireLowercase,requireNonAlphanumeric:draft.requireNonAlphanumeric}
  await request('/security-policy', {method:'PUT',body,loginOrganization:true})
  await refreshAppearance(); await load()
}
onMounted(() => run(load))
</script>
<template>
  <div>
    <el-alert :title="t('平台范围：所有组织共享账号策略，仅平台管理员可维护。已有密码不会被重置，强度规则用于新建、改密和重置密码。')" type="warning" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-form label-width="140px" :disabled="busy" class="policy-grid">
      <el-form-item :label="t('密码最小长度')" required><el-input-number v-model="draft.passwordMinLength" :min="6" :max="200" :precision="0" /></el-form-item>
      <el-form-item :label="t('密码最大长度')" required><el-input-number v-model="draft.passwordMaxLength" :min="6" :max="200" :precision="0" /></el-form-item>
      <el-form-item :label="t('连续失败锁定次数')" required><el-input-number v-model="draft.lockoutAttempts" :min="1" :max="100" :precision="0" /></el-form-item>
      <el-form-item :label="t('锁定分钟数')" required><el-input-number v-model="draft.lockoutMinutes" :min="1" :max="1440" :precision="0" /></el-form-item>
      <el-form-item v-for="item in checks" :key="item.key" :label="t(item.label)"><el-switch v-model="draft[item.key]" /></el-form-item>
    </el-form>
    <el-button class="action-save" type="primary" :loading="busy" @click="run(save, '保存成功')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button><RefreshButton class="action-refresh" :disabled="busy" @click="run(load)" label="刷新" />
  </div>
</template>
<style scoped>
.policy-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px 24px;max-width:900px;margin:24px 0}@media(max-width:850px){.policy-grid{grid-template-columns:1fr}}
</style>
