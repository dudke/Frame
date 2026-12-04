<!-- 页面路由 /configuration/system-config
后端目录 api/Domains/Configuration/System-config
数据表 sys_security_policy sys_config
实体 SecurityPolicy SystemConfig
DTO RuntimeSettingItem SecurityPolicyInput ConfigInput
-->
<script setup lang="ts">
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import type { FieldFilter } from '@/api/Common/admin'
import { matchesLocalFields, queryField } from '@/components/Common/Resource/resource'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import RegistrationPolicyPanel from './Shared/RegistrationPolicyPanel.vue'
import { computed, onMounted, reactive, ref } from 'vue'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { refreshAppearance } from '@/stores/appearance'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { t } from '@/i18n'
import RuntimeParameters from '@/views/Configuration/System-config/Shared/RuntimeParameters.vue'
import SecurityPolicyPanel from '@/views/Configuration/System-config/Shared/SecurityPolicyPanel.vue'
interface Config { code: string; name: string; value: string; remark: string }
const auth = useAuthStore(), { busy, error, run, confirm } = useIntegrationPage()
const single = computed(() => selectedOrganizationIds.value.length === 1)
const can = (action: string) => single.value && auth.can('system-config:' + action)
const rows = ref<Config[]>([]), tab = ref('common'), filters = ref<FieldFilter[]>([]), page = ref(1)
const editing = ref(false), existing = ref(false)
const draft = reactive({ code: '', name: '', value: '', remark: '' })
const definitions = [
  { code: 'notifications:popup-enabled', name: '通知弹窗提醒', defaultValue: 'true', limit: 5, description: '开启：收到新通知时弹窗。关闭：只更新未读角标，消息仍保存在通知中心。' },
  { code: 'ui:system-name', name: '系统名称', defaultValue: 'Frame', limit: 40, description: '显示在左侧导航顶部和浏览器标题，保存后立即生效。' },
  { code: 'ui:welcome-message', name: '工作台欢迎语', defaultValue: '欢迎使用管理工作台', limit: 200, description: '显示在工作台的问候语下方，保存后立即生效。' },
]
const values = reactive<Record<string, string>>({})
const queryFields = [
  queryField('name', '参数名称'),
  queryField('code', '参数键'),
  queryField('remark', '用途说明'),
]
const filtered = computed(() => rows.value.filter(row =>
  !definitions.some(item => item.code === row.code) && matchesLocalFields(row, filters.value, queryFields),
))
function search(value: FieldFilter[]) { filters.value = value; page.value = 1 }
const items = computed(() => filtered.value.slice((page.value - 1) * 20, page.value * 20))
// 读取当前功能数据并更新加载状态
async function load() {
  if (!single.value) return
  rows.value = await request<Config[]>('/system/configs')
  for (const item of definitions) values[item.code] = rows.value.find(row => row.code === item.code)?.value ?? item.defaultValue
}
// 保存常用设置并刷新界面配置
async function saveCommon(item: typeof definitions[number]) {
  if (!can('update')) return
  await request('/system/configs/' + encodeURIComponent(item.code), { method: 'PUT', body: { name: item.name, value: values[item.code] ?? '', remark: item.description } })
  await refreshAppearance(); await load()
  window.dispatchEvent(new CustomEvent('frame:settings-saved', { detail: { organizationId: selectedOrganizationIds.value[0] } }))
}
// 读取所选记录并打开详情
function open(row?: Config) { existing.value = !!row; Object.assign(draft, row || { code: '', name: '', value: '', remark: '' }); editing.value = true }
// 提交当前编辑内容并处理保存结果
async function save() {
  if (!can('update')) return
  draft.code = draft.code.trim(); draft.name = draft.name.trim()
  if (!/^[a-zA-Z0-9_:-]{1,100}$/.test(draft.code)) throw new Error(t('编码仅允许字母、数字、下划线、冒号和短横线，最多 100 字符'))
  if (!draft.name) throw new Error(t('请填写名称'))
  if (!existing.value && await request<Config | null>('/system/configs/' + encodeURIComponent(draft.code))) throw new Error(t('编码已存在，请编辑已有记录'))
  await request('/system/configs/' + encodeURIComponent(draft.code), { method: 'PUT', body: draft })
  editing.value = false; await load()
}
// 确认删除并刷新当前列表
async function remove(row: Config) {
  await confirm(t('确认删除「{0}」？', [row.name]))
  await request('/system/configs/' + encodeURIComponent(row.code), { method: 'DELETE' }); await load()
  page.value = Math.max(1, Math.min(page.value, Math.ceil(filtered.value.length / 20)))
}
// 整理配置内容的缩进并提示格式错误
function formatJson() { try { draft.value = JSON.stringify(JSON.parse(draft.value), null, 2) } catch { error.value = t('配置值不是有效的 JSON') } }
onMounted(() => void run(load))
</script>
<template>
  <section class="resource-page integration-page">
    <el-alert v-if="!single" :title="t('请选择一个组织维护配置和字典')" type="info" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    <div class="content-card config-page">
      <h3>{{ t('系统配置') }}</h3><p class="muted">{{ t('管理当前组织的使用方式。例如关闭通知弹窗后，新消息只增加右上角角标，不再弹出打扰。') }}</p>
      <el-tabs v-model="tab"><el-tab-pane name="common" ><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>{{t('常用设置')}}</span></template></el-tab-pane><el-tab-pane name="runtime" ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('实时参数')}}</span></template></el-tab-pane><el-tab-pane v-if="auth.profile?.isAdministrator" name="registration" ><template #label><span class="tab-label"><AppIcon name="plus" :size="16"/>{{t('平台注册设置')}}</span></template></el-tab-pane><el-tab-pane v-if="auth.profile?.isAdministrator" name="policy" ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('账号安全策略')}}</span></template></el-tab-pane><el-tab-pane name="custom" ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('自定义参数')}}</span></template></el-tab-pane></el-tabs>
      <RegistrationPolicyPanel v-if="tab === 'registration' && auth.profile?.isAdministrator"/><RuntimeParameters v-else-if="tab === 'runtime'" /><SecurityPolicyPanel v-else-if="tab === 'policy'" />
      <template v-else-if="tab === 'common'">
        <div class="setting-card" v-for="item in definitions" :key="item.code">
          <h4>{{ t(item.name) }}</h4><p class="muted">{{ t(item.description) }}</p>
          <el-switch v-if="item.code === 'notifications:popup-enabled'" v-model="values[item.code]" active-value="true" inactive-value="false" :aria-label="t(item.name)" :disabled="busy || !can('update')" :active-text="t('开启弹窗')" :inactive-text="t('仅角标提醒')" />
          <el-input v-else v-model="values[item.code]" :aria-label="t(item.name)" :disabled="busy || !can('update')" :maxlength="item.limit" show-word-limit />
          <div class="setting-footer"><small class="muted">{{ t('参数键') }}：{{ item.code }}</small><el-button class="action-save" v-if="can('update')" type="primary" :loading="busy" @click="run(() => saveCommon(item), '保存成功，界面已更新')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button></div>
        </div>
        <el-alert :title="t('数据库连接、JWT 密钥和服务器端口仍由部署配置维护；此页面用于组织级业务参数。')" type="info" :closable="false" show-icon />
      </template>
      <template v-else-if="tab === 'custom'">
        <el-alert :title="t('自定义参数不会自动改变系统行为，需要在对应业务功能中使用。')" :description="t('例如：订单超时时间 order:timeout-minutes = 30，供订单模块判断超时。请在用途说明中写明使用位置。')" type="info" :closable="false" show-icon />
        <FieldQuery :fields="queryFields" :available-fields="queryFields" :initial-filters="filters" @search="search">
          <template #after-query><el-button class="action-create" v-if="can('update')" type="success" @click="open()"><AppIcon name="plus" :size="16" />{{ t('新增参数') }}</el-button></template>
          <template #actions><RefreshButton class="action-refresh" :disabled="!single" :loading="busy" @click="run(load)" label="刷新" /></template>
        </FieldQuery>
        <el-table :data="items" v-loading="busy" border>
          <el-table-column prop="name" :label="t('参数名称')" min-width="160" /><el-table-column prop="code" :label="t('参数键')" min-width="180" show-overflow-tooltip /><el-table-column prop="value" :label="t('参数值')" min-width="180" show-overflow-tooltip /><el-table-column prop="remark" :label="t('用途说明')" min-width="240" show-overflow-tooltip />
          <el-table-column :label="t('操作')" width="150" fixed="right"><template #default="{ row }"><el-button class="action-edit" link type="primary" :disabled="busy" @click="open(row)"><AppIcon name="edit" :size="16" />{{ t(can('update') ? '编辑' : '查看') }}</el-button><el-button class="action-delete" v-if="can('delete')" link type="danger" :disabled="busy" @click="run(() => remove(row), '删除成功')"><AppIcon name="delete" :size="16" />{{ t('删除') }}</el-button></template></el-table-column>
          <template #empty>{{ t('暂无自定义参数，常用界面设置请在上方常用设置中维护。') }}</template>
        </el-table><el-pagination v-model:current-page="page" :page-size="20" :total="filtered.length" layout="total, prev, pager, next" />
      </template>
    </div>
    <el-dialog v-model="editing" :title="t(existing ? '参数详情' : '新增参数')" width="min(600px, 94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form label-position="top" :disabled="busy || !can('update')">
        <el-form-item :label="t('参数名称')" required><el-input v-model="draft.name" maxlength="100" :placeholder="t('例如：订单超时时间')" /></el-form-item>
        <el-form-item :label="t('参数键')" required><el-input v-model="draft.code" :disabled="existing" maxlength="100" placeholder="order:timeout-minutes" /></el-form-item>
        <el-form-item :label="t('参数值')"><el-input v-model="draft.value" type="textarea" :rows="4" maxlength="16000" show-word-limit /><el-button link @click="formatJson"><AppIcon name="arrow" :size="16" />{{ t('格式化 JSON') }}</el-button></el-form-item>
        <el-form-item :label="t('用途说明')"><el-input v-model="draft.remark" type="textarea" :rows="2" maxlength="1000" :placeholder="t('填写用途、单位、使用位置和生效方式')" /></el-form-item>
      </el-form><template #footer><el-button class="action-close" @click="editing = false"><AppIcon name="close" :size="16" />{{ t('关闭') }}</el-button><el-button class="action-save" v-if="can('update')" type="primary" :loading="busy" @click="run(save, '保存成功')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.config-page{padding:24px}.muted{color:var(--el-text-color-secondary);font-size:13px;line-height:1.7}.setting-card{max-width:780px;padding:20px;margin:16px 0;border:1px solid var(--el-border-color-light);border-radius:10px}.setting-card h4{margin:0}.setting-footer{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-top:14px}.el-pagination{margin-top:18px}
</style>
