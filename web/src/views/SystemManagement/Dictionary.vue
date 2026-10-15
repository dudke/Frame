<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { dictionaryTypes } from '@/api/admin'
import { request } from '@/api/client'
import { selectedOrganizationIds } from '@/api/management-context'
import { useAuthStore } from '@/stores/auth'
import { useIntegrationPage } from '@/components/common/resource/useIntegrationPage'
import DictionarySelect from '@/components/common/DictionarySelect.vue'
import { t } from '@/i18n'
interface Definition { code: string; name: string; remark: string; enabled: boolean }
interface Item { type: string; code: string; name: string; sort: number; enabled: boolean; remark: string }
const auth = useAuthStore(), { busy, error, run, confirm } = useIntegrationPage()
const single = computed(() => selectedOrganizationIds.value.length === 1)
const can = (action: string) => single.value && auth.can('dictionary:' + action)
const definitions = ref<Definition[]>([]), selected = ref(''), rows = ref<Item[]>([])
const typeSearch = ref(''), itemSearch = ref(''), includeDisabled = ref(true), page = ref(1)
const typeDialog = ref(false), itemDialog = ref(false), existingType = ref(false), existingItem = ref(false)
const typeDraft = reactive<Definition>({ code: '', name: '', remark: '', enabled: true })
const itemDraft = reactive({ code: '', name: '', sort: 0, enabled: true, remark: '' })
const preview = ref(''), previewKey = ref(0)
const current = computed(() => definitions.value.find(item => item.code === selected.value))
const types = computed(() => definitions.value.filter(item => `${item.name} ${item.code}`.toLowerCase().includes(typeSearch.value.toLowerCase())))
const filtered = computed(() => rows.value.filter(item => `${item.code} ${item.name}`.toLowerCase().includes(itemSearch.value.toLowerCase()) && (includeDisabled.value || item.enabled)))
const items = computed(() => filtered.value.slice((page.value - 1) * 20, page.value * 20))
function code(value: string) {
  if (!/^[a-zA-Z0-9_:-]{1,100}$/.test(value)) throw new Error(t('编码仅允许字母、数字、下划线、冒号和短横线，最多 100 字符'))
  return encodeURIComponent(value)
}
async function loadItems() { rows.value = selected.value ? await request<Item[]>('/system/dictionaries/' + encodeURIComponent(selected.value) + '?includeDisabled=true') : []; previewKey.value++ }
async function load() {
  if (!single.value) return
  definitions.value = await request<Definition[]>('/system/dictionary-definitions')
  if (!definitions.value.some(item => item.code === selected.value)) selected.value = definitions.value[0]?.code || ''
  await loadItems()
}
async function choose(value: string) { selected.value = value; page.value = 1; preview.value = ''; await loadItems() }
function openType(row?: Definition) { existingType.value = !!row; Object.assign(typeDraft, row || { code: '', name: '', remark: '', enabled: true }); typeDialog.value = true }
async function saveType() {
  if (!can('update')) return
  typeDraft.code = typeDraft.code.trim(); typeDraft.name = typeDraft.name.trim()
  const encoded = code(typeDraft.code)
  if (!typeDraft.name) throw new Error(t('请填写名称'))
  if (!existingType.value && definitions.value.some(item => item.code === typeDraft.code)) throw new Error(t('编码已存在，请编辑已有记录'))
  if (typeDraft.code === dictionaryTypes.notificationCategory && !typeDraft.enabled) await confirm('停用通知类别后将无法发送新通知，确定停用？')
  await request('/system/dictionary-definitions/' + encoded, { method: 'PUT', body: typeDraft })
  selected.value = typeDraft.code; typeDialog.value = false; await load()
}
async function removeType() {
  if (!current.value) return
  await confirm(t('确认删除「{0}」？', [current.value.name]))
  await request('/system/dictionary-definitions/' + encodeURIComponent(selected.value), { method: 'DELETE' }); await load()
}
function openItem(row?: Item) { existingItem.value = !!row; Object.assign(itemDraft, row || { code: '', name: '', sort: 0, enabled: true, remark: '' }); itemDialog.value = true }
async function saveItem() {
  if (!can('update') || !selected.value) return
  itemDraft.code = itemDraft.code.trim(); itemDraft.name = itemDraft.name.trim()
  const encoded = code(itemDraft.code)
  if (!itemDraft.name) throw new Error(t('请填写名称'))
  if (!existingItem.value && rows.value.some(item => item.code === itemDraft.code)) throw new Error(t('编码已存在，请编辑已有记录'))
  await request('/system/dictionaries/' + encodeURIComponent(selected.value) + '/' + encoded, { method: 'PUT', body: itemDraft })
  itemDialog.value = false; await loadItems()
}
async function removeItem(row: Item) {
  await confirm(t('确认删除「{0}」？', [row.name]))
  await request('/system/dictionaries/' + encodeURIComponent(selected.value) + '/' + encodeURIComponent(row.code), { method: 'DELETE' }); await loadItems()
  page.value = Math.max(1, Math.min(page.value, Math.ceil(filtered.value.length / 20)))
}
onMounted(() => void run(load))
</script>
<template>
  <section class="resource-page integration-page">
    <el-alert v-if="!single" :title="t('请选择一个组织维护配置和字典')" type="info" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    <div class="content-card dictionary-intro"><h3>{{ t('业务字典') }}</h3><p>{{ t('统一维护下拉框中的选项：中文名称供人阅读，业务值供系统保存。例如「业务提醒」对应 business。') }}</p><el-alert :title="t('试一试：选择「通知类别」新增一个启用选项，再打开右上角铃铛 → 发送通知，即可在类别下拉框中使用。')" type="info" :closable="false" /></div>
    <div class="dictionary-layout">
      <aside class="content-card dictionary-types">
        <div class="dictionary-toolbar"><strong>{{ t('字典类型') }}</strong><el-button v-if="can('update')" type="primary" size="small" :disabled="busy" @click="openType()">{{ t('新增类型') }}</el-button></div>
        <el-input v-model="typeSearch" clearable :placeholder="t('搜索类型名称或编码')" />
        <button v-for="definition in types" :key="definition.code" class="dictionary-type" :class="{ active: selected === definition.code }" :disabled="busy" @click="run(() => choose(definition.code))"><strong>{{ definition.name }}</strong><span>{{ definition.code }}</span><small v-if="!definition.enabled">{{ t('已停用') }}</small></button>
        <el-empty v-if="!types.length" :description="t('暂无字典类型')" />
      </aside>
      <div class="content-card dictionary-items" v-loading="busy">
        <template v-if="current">
          <div class="dictionary-toolbar"><div><h3>{{ current.name }}</h3><code>{{ current.code }}</code></div><div><el-button v-if="can('update')" @click="openType(current)">{{ t('编辑类型') }}</el-button><el-button v-if="can('delete') && current.code !== dictionaryTypes.notificationCategory" type="danger" plain @click="run(removeType, '删除成功')">{{ t('删除类型') }}</el-button></div></div>
          <p class="dictionary-description">{{ current.remark || t('尚未填写用途说明，请编辑类型补充。') }}</p>
          <el-alert v-if="!current.enabled" :title="t('此类型已停用，业务表单不会显示其选项。')" type="warning" :closable="false" />
          <div class="dictionary-toolbar"><el-input v-model="itemSearch" clearable :placeholder="t('搜索显示名称或业务值')" style="max-width:260px" @input="page = 1" /><el-checkbox v-model="includeDisabled" @change="page = 1">{{ t('包含停用项') }}</el-checkbox><el-button @click="run(load)">{{ t('刷新') }}</el-button><el-button v-if="can('update')" type="primary" @click="openItem()">{{ t('新增选项') }}</el-button></div>
          <el-table :data="items" border>
            <el-table-column prop="name" :label="t('显示名称')" min-width="150" /><el-table-column prop="code" :label="t('业务值')" min-width="150" /><el-table-column prop="sort" :label="t('排序')" width="85" />
            <el-table-column :label="t('状态')" width="100"><template #default="{ row }"><el-tag :type="row.enabled ? 'success' : 'info'">{{ t(row.enabled ? '启用' : '停用') }}</el-tag></template></el-table-column>
            <el-table-column prop="remark" :label="t('说明')" min-width="180" show-overflow-tooltip /><el-table-column :label="t('操作')" width="150" fixed="right"><template #default="{ row }"><el-button link type="primary" @click="openItem(row)">{{ t(can('update') ? '编辑' : '查看') }}</el-button><el-button v-if="can('delete')" link type="danger" @click="run(() => removeItem(row), '删除成功')">{{ t('删除') }}</el-button></template></el-table-column>
          </el-table><el-pagination v-model:current-page="page" :page-size="20" :total="filtered.length" layout="total, prev, pager, next" />
          <div class="dictionary-preview"><strong>{{ t('业务下拉框效果') }}</strong><p>{{ t('只展示启用类型中的启用选项，按排序值排列。选择后可看到系统实际保存的值。') }}</p><DictionarySelect :key="selected" v-model="preview" :type="selected" :refresh-key="previewKey" /><p>{{ t('保存的业务值') }}：<code>{{ preview || '—' }}</code></p></div>
        </template><el-empty v-else :description="t('请在左侧选择或新增一个字典类型')" />
      </div>
    </div>
    <el-dialog v-model="typeDialog" :title="t(existingType ? '编辑类型' : '新增类型')" width="min(560px, 94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form label-position="top" :disabled="busy || !can('update')"><el-form-item :label="t('类型名称')" required><el-input v-model="typeDraft.name" maxlength="100" :placeholder="t('例如：订单状态')" /></el-form-item><el-form-item :label="t('类型编码')" required><el-input v-model="typeDraft.code" :disabled="existingType" maxlength="100" placeholder="order_status" /></el-form-item><el-form-item :label="t('用途说明')"><el-input v-model="typeDraft.remark" type="textarea" maxlength="1000" :placeholder="t('例如：用于订单编辑页和订单查询条件中的状态选项')" /></el-form-item><el-form-item :label="t('启用状态')"><el-switch v-model="typeDraft.enabled" /></el-form-item></el-form>
      <template #footer><el-button @click="typeDialog = false">{{ t('关闭') }}</el-button><el-button v-if="can('update')" type="primary" :loading="busy" @click="run(saveType, '保存成功')">{{ t('保存') }}</el-button></template>
    </el-dialog>
    <el-dialog v-model="itemDialog" :title="t(existingItem ? '选项详情' : '新增选项')" width="min(560px, 94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" /><p>{{ t('所属类型') }}：{{ current?.name }}</p>
      <el-form label-position="top" :disabled="busy || !can('update')"><el-form-item :label="t('显示名称')" required><el-input v-model="itemDraft.name" maxlength="100" :placeholder="t('例如：待处理')" /></el-form-item><el-form-item :label="t('业务值')" required><el-input v-model="itemDraft.code" :disabled="existingItem" maxlength="100" placeholder="pending" /><small>{{ t('系统保存的固定值，创建后不能修改；修改显示名称不影响已有业务数据。') }}</small></el-form-item><el-form-item :label="t('排序')"><el-input-number v-model="itemDraft.sort" :min="-2147483648" :max="2147483647" :precision="0" /></el-form-item><el-form-item :label="t('启用状态')"><el-switch v-model="itemDraft.enabled" /></el-form-item><el-form-item :label="t('说明')"><el-input v-model="itemDraft.remark" type="textarea" maxlength="1000" /></el-form-item></el-form>
      <template #footer><el-button @click="itemDialog = false">{{ t('关闭') }}</el-button><el-button v-if="can('update')" type="primary" :loading="busy" @click="run(saveItem, '保存成功')">{{ t('保存') }}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.dictionary-intro,.dictionary-types,.dictionary-items{padding:22px}.dictionary-intro{margin-bottom:18px}.dictionary-intro p,.dictionary-description,.dictionary-preview p{font-size:13px;line-height:1.8;color:var(--el-text-color-secondary)}.dictionary-layout{display:grid;grid-template-columns:250px minmax(0,1fr);gap:18px;align-items:start}.dictionary-toolbar{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:16px}.dictionary-toolbar h3{margin:0 0 6px}.dictionary-type{display:flex;flex-direction:column;align-items:flex-start;width:100%;gap:5px;margin-top:10px;padding:14px;border:1px solid var(--el-border-color-lighter);border-radius:8px;background:transparent;text-align:left;color:var(--el-text-color-primary);cursor:pointer}.dictionary-type.active{background:var(--el-color-primary-light-9);border-color:var(--el-color-primary)}.dictionary-type span{font-size:12px;color:var(--el-text-color-secondary)}.dictionary-preview{background:var(--el-fill-color-light);border-radius:8px;padding:18px;margin-top:22px}.dictionary-preview .el-select{max-width:360px}.el-pagination{margin-top:16px}small{color:var(--el-text-color-secondary)}@media(max-width:1000px){.dictionary-layout{grid-template-columns:1fr}.dictionary-types{display:flex;flex-wrap:wrap;gap:8px}.dictionary-types>.dictionary-toolbar,.dictionary-types>.el-input{width:100%}.dictionary-type{width:auto;min-width:180px}}
</style>
