<!-- 页面路由 /configuration/dictionary
后端目录 api/Domains/Configuration/Dictionary
数据表 sys_dictionary sys_dictionary_type
实体 DictionaryItem DictionaryType BuiltInDictionaryTypeExtensions
DTO DictionaryInput DictionaryTypeInput
-->
<script setup lang="ts">
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import type { FieldFilter } from '@/api/Common/admin'
import { matchesLocalFields, queryField } from '@/components/Common/Resource/resource'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { modules } from '@/modules/navigation'
import { dictionaryTypes } from '@/api/Common/admin'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import { t } from '@/i18n'
interface Definition { isSystem?: boolean; code: string; name: string; remark: string; enabled: boolean; category: string }
interface Item { isSystem?: boolean; type: string; code: string; name: string; sort: number; enabled: boolean; remark: string }
const auth = useAuthStore(), { busy, error, run, confirm } = useIntegrationPage()
const single = computed(() => selectedOrganizationIds.value.length === 1)
const can = (action: string) => single.value && auth.can('dictionary:' + action) && (action==='read' || !/^(sys_|personal_|couple_|generator_)/.test(selected.value) || auth.can('organizations:update'))
const definitions = ref<Definition[]>([]), selected = ref(''), rows = ref<Item[]>([])
const category = ref('')
const categories = computed(() => [...new Set(['公共', ...modules.flatMap(item => [item.group, ...(item.parent ? [item.parent] : [])]), ...definitions.value.map(item => item.category || '公共')])])
const typeSearch = ref(''), itemFilters = ref<FieldFilter[]>([]), page = ref(1)
const typeDialog = ref(false), itemDialog = ref(false), existingType = ref(false), existingItem = ref(false)
const typeDraft = reactive<Definition>({ code: '', name: '', remark: '', enabled: true, category: '公共' })
const itemDraft = reactive({ code: '', name: '', sort: 0, enabled: true, remark: '' })
const typePage=ref(1),pageSize=ref(20)
const preview = ref(''), previewKey = ref(0)
const current = computed(() => definitions.value.find(item => item.code === selected.value))
const types = computed(() => definitions.value.filter(item => (!category.value || (item.category || '公共') === category.value) && `${item.name} ${item.code}`.toLowerCase().includes(typeSearch.value.toLowerCase())))
const visibleTypes=computed(()=>types.value.slice((typePage.value-1)*20,typePage.value*20))
watch([typeSearch, category],()=>{typePage.value=1})
watch(()=>types.value.length,()=>{typePage.value=Math.max(1,Math.min(typePage.value,Math.ceil(types.value.length/20)))})
const itemFields = [
  queryField('name', '显示名称'),
  queryField('code', '业务值'),
  queryField('enabled', '启用状态', 'boolean'),
]
const filtered = computed(() => rows.value.filter(item => matchesLocalFields(item, itemFilters.value, itemFields)))
function searchItems(value: FieldFilter[]) { itemFilters.value = value; page.value = 1 }
const items = computed(() => filtered.value.slice((page.value - 1) * pageSize.value, page.value * pageSize.value))
// 校验业务编码后转换为路径参数
function code(value: string) {
  if (!/^[a-zA-Z0-9_:-]{1,100}$/.test(value)) throw new Error(t('编码仅允许字母、数字、下划线、冒号和短横线，最多 100 字符'))
  return encodeURIComponent(value)
}
// 读取当前字典类型的选项
async function loadItems() { rows.value = selected.value ? await request<Item[]>('/system/dictionaries/' + encodeURIComponent(selected.value) + '?includeDisabled=true') : []; previewKey.value++ }
// 读取当前功能数据并更新加载状态
async function load() {
  if (!single.value) return
  definitions.value = await request<Definition[]>('/system/dictionary-definitions')
  if (!definitions.value.some(item => item.code === selected.value)) selected.value = definitions.value[0]?.code || ''
  await loadItems()
}
// 读取并校验用户选择的文件或类型
async function choose(value: string) { selected.value = value; page.value = 1; preview.value = ''; await loadItems() }
// 初始化字典类型的编辑内容
function openType(row?: Definition) { existingType.value = !!row; Object.assign(typeDraft, row || { code: '', name: '', remark: '', enabled: true }); typeDialog.value = true }
// 校验并保存字典类型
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
// 确认删除字典类型并刷新目录
async function removeType() {
  if (!current.value) return
  await confirm(t('确认删除「{0}」？', [current.value.name]))
  await request('/system/dictionary-definitions/' + encodeURIComponent(selected.value), { method: 'DELETE' }); await load()
}
// 初始化字典选项的编辑内容
function openItem(row?: Item) { existingItem.value = !!row; Object.assign(itemDraft, row || { code: '', name: '', sort: 0, enabled: true, remark: '' }); itemDialog.value = true }
// 校验并保存当前字典选项
async function saveItem() {
  if (!can('update') || !selected.value) return
  itemDraft.code = itemDraft.code.trim(); itemDraft.name = itemDraft.name.trim()
  const encoded = existingItem.value ? encodeURIComponent(itemDraft.code) : code(itemDraft.code)
  if (!itemDraft.name) throw new Error(t('请填写名称'))
  if (!existingItem.value && rows.value.some(item => item.code === itemDraft.code)) throw new Error(t('编码已存在，请编辑已有记录'))
  await request('/system/dictionaries/' + encodeURIComponent(selected.value) + '/' + encoded, { method: 'PUT', body: itemDraft })
  itemDialog.value = false; await loadItems()
}
// 删除字典选项并修正分页位置
async function removeItem(row: Item) {
  await confirm(t('确认删除「{0}」？', [row.name]))
  await request('/system/dictionaries/' + encodeURIComponent(selected.value) + '/' + encodeURIComponent(row.code), { method: 'DELETE' }); await loadItems()
  page.value = Math.max(1, Math.min(page.value, Math.ceil(filtered.value.length / pageSize.value)))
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
        <div class="dictionary-toolbar"><strong>{{ t('字典类型') }}</strong><el-button class="action-create" v-if="can('update')" type="success" size="small" :disabled="busy" @click="openType()"><AppIcon name="plus" :size="16" />{{ t('新增类型') }}</el-button></div>
        <el-select v-model="category" clearable :placeholder="t('全部分类')"><el-option v-for="value in categories" :key="value" :value="value" :label="t(value)" /></el-select>
        <el-input v-model="typeSearch" clearable :placeholder="t('搜索类型名称或编码')" />
        <button v-for="definition in visibleTypes" :key="definition.code" class="dictionary-type" :class="{ active: selected === definition.code }" :disabled="busy" @click="run(() => choose(definition.code))"><strong>{{ definition.name }}</strong><el-tag v-if="definition.isSystem" size="small">{{ t('系统字典') }}</el-tag><span>{{ definition.code }}</span><small v-if="!definition.enabled">{{ t('已停用') }}</small></button>
        <el-pagination class="dictionary-type-pagination" v-model:current-page="typePage" :total="types.length" :page-size="20" layout="total, prev, pager, next" :pager-count="5" small />
        <el-empty v-if="!types.length" :description="t('暂无字典类型')" />
      </aside>
      <div class="content-card dictionary-items" v-loading="busy">
        <template v-if="current">
          <div class="dictionary-toolbar"><div><h3>{{ current.name }}</h3><el-tag size="small">{{ t(current.category || '公共') }}</el-tag> <code>{{ current.code }}</code></div><div><el-button class="action-edit" v-if="can('update')" @click="openType(current)"><AppIcon name="edit" :size="16" />{{ t('编辑类型') }}</el-button><el-button class="action-delete" v-if="can('delete') && !current.isSystem && current.code !== dictionaryTypes.notificationCategory" type="danger" plain @click="run(removeType, '删除成功')"><AppIcon name="delete" :size="16" />{{ t('删除类型') }}</el-button></div></div>
          <p class="dictionary-description">{{ current.remark || t('尚未填写用途说明，请编辑类型补充。') }}</p>
          <el-alert v-if="!current.enabled" :title="t('此类型已停用，业务表单不会显示其选项。')" type="warning" :closable="false" />
          <FieldQuery :fields="itemFields" :available-fields="itemFields" :initial-filters="itemFilters" @search="searchItems">
            <template #after-query><el-button class="action-create" v-if="can('update')" type="success" @click="openItem()"><AppIcon name="plus" :size="16" />{{ t('新增选项') }}</el-button></template>
            <template #actions><RefreshButton class="action-refresh" :loading="busy" @click="run(load)" label="刷新" /></template>
          </FieldQuery>
          <el-table :data="items" border max-height="520">
            <el-table-column :label="t('来源')" width="100"><template #default="{ row }"><el-tag v-if="row.isSystem" size="small">{{ t('系统字典') }}</el-tag><span v-else>{{ t('自定义') }}</span></template></el-table-column><el-table-column prop="name" :label="t('显示名称')" min-width="150" /><el-table-column prop="code" :label="t('业务值')" min-width="150" /><el-table-column prop="sort" :label="t('排序')" width="85" />
            <el-table-column :label="t('状态')" width="100"><template #default="{ row }"><el-tag :type="row.enabled ? 'success' : 'info'">{{ t(row.enabled ? '启用' : '停用') }}</el-tag></template></el-table-column>
            <el-table-column prop="remark" :label="t('说明')" min-width="180" show-overflow-tooltip /><el-table-column :label="t('操作')" width="150" fixed="right"><template #default="{ row }"><el-button class="action-edit" link type="primary" @click="openItem(row)"><AppIcon name="edit" :size="16" />{{ t(can('update') ? '编辑' : '查看') }}</el-button><el-button class="action-delete" v-if="can('delete') && !row.isSystem" link type="danger" @click="run(() => removeItem(row), '删除成功')"><AppIcon name="delete" :size="16" />{{ t('删除') }}</el-button></template></el-table-column>
          </el-table><el-pagination v-model:current-page="page" v-model:page-size="pageSize" :page-sizes="[20,50,100]" :total="filtered.length" layout="total, sizes, prev, pager, next, jumper" @size-change="page=1" />
          <div class="dictionary-preview"><strong>{{ t('业务下拉框效果') }}</strong><p>{{ t('只展示启用类型中的启用选项，按排序值排列。选择后可看到系统实际保存的值。') }}</p><DictionarySelect :key="selected" v-model="preview" :type="selected" :refresh-key="previewKey" /><p>{{ t('保存的业务值') }}：<code>{{ preview || '—' }}</code></p></div>
        </template><el-empty v-else :description="t('请在左侧选择或新增一个字典类型')" />
      </div>
    </div>
    <el-dialog v-model="typeDialog" :title="t(existingType ? '编辑类型' : '新增类型')" width="min(560px, 94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form label-position="top" :disabled="busy || !can('update')"><el-form-item :label="t('类型名称')" required><el-input v-model="typeDraft.name" maxlength="100" :placeholder="t('例如：订单状态')" /></el-form-item><el-form-item :label="t('类型编码')" required><el-input v-model="typeDraft.code" :disabled="existingType" maxlength="100" placeholder="order_status" /></el-form-item><el-form-item :label="t('分类')" required><el-select v-model="typeDraft.category" filterable allow-create default-first-option><el-option v-for="value in categories" :key="value" :value="value" :label="t(value)" /></el-select></el-form-item><el-form-item :label="t('用途说明')"><el-input v-model="typeDraft.remark" type="textarea" maxlength="1000" :placeholder="t('例如：用于订单编辑页和订单查询条件中的状态选项')" /></el-form-item><el-form-item :label="t('启用状态')"><el-switch v-model="typeDraft.enabled" /></el-form-item></el-form>
      <template #footer><el-button class="action-close" @click="typeDialog = false"><AppIcon name="close" :size="16" />{{ t('关闭') }}</el-button><el-button class="action-save" v-if="can('update')" type="primary" :loading="busy" @click="run(saveType, '保存成功')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button></template>
    </el-dialog>
    <el-dialog v-model="itemDialog" :title="t(existingItem ? '选项详情' : '新增选项')" width="min(560px, 94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" /><p>{{ t('所属类型') }}：{{ current?.name }}</p>
      <el-form label-position="top" :disabled="busy || !can('update')"><el-form-item :label="t('显示名称')" required><el-input v-model="itemDraft.name" maxlength="100" :placeholder="t('例如：待处理')" /></el-form-item><el-form-item :label="t('业务值')" required><el-input v-model="itemDraft.code" :disabled="existingItem" maxlength="100" placeholder="pending" /><small>{{ t('系统保存的固定值，创建后不能修改；修改显示名称不影响已有业务数据。') }}</small></el-form-item><el-form-item :label="t('排序')"><el-input-number v-model="itemDraft.sort" :min="-2147483648" :max="2147483647" :precision="0" /></el-form-item><el-form-item :label="t('启用状态')"><el-switch v-model="itemDraft.enabled" /></el-form-item><el-form-item :label="t('说明')"><el-input v-model="itemDraft.remark" type="textarea" maxlength="1000" /></el-form-item></el-form>
      <template #footer><el-button class="action-close" @click="itemDialog = false"><AppIcon name="close" :size="16" />{{ t('关闭') }}</el-button><el-button class="action-save" v-if="can('update')" type="primary" :loading="busy" @click="run(saveItem, '保存成功')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.dictionary-intro,.dictionary-types,.dictionary-items{padding:22px}.dictionary-intro{margin-bottom:18px}.dictionary-intro p,.dictionary-description,.dictionary-preview p{font-size:13px;line-height:1.8;color:var(--el-text-color-secondary)}.dictionary-layout{display:grid;grid-template-columns:250px minmax(0,1fr);gap:18px;align-items:start}.dictionary-toolbar{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin-bottom:16px}.dictionary-toolbar h3{margin:0 0 6px}.dictionary-type{display:flex;flex-direction:column;align-items:flex-start;width:100%;gap:5px;margin-top:10px;padding:14px;border:1px solid var(--el-border-color-lighter);border-radius:8px;background:transparent;text-align:left;color:var(--el-text-color-primary);cursor:pointer}.dictionary-type.active{background:var(--el-color-primary-light-9);border-color:var(--el-color-primary)}.dictionary-type span{font-size:12px;color:var(--el-text-color-secondary)}.dictionary-preview{background:var(--el-fill-color-light);border-radius:8px;padding:18px;margin-top:22px}.dictionary-preview .el-select{max-width:360px}.el-pagination{margin-top:16px}small{color:var(--el-text-color-secondary)}@media(max-width:1000px){.dictionary-layout{grid-template-columns:1fr}.dictionary-types{display:flex;flex-wrap:wrap;gap:8px}.dictionary-types>.dictionary-toolbar,.dictionary-types>.el-input{width:100%}.dictionary-type{width:auto;min-width:180px}}
.dictionary-types{max-height:calc(100dvh - 260px);overflow-y:auto;scrollbar-gutter:stable}.dictionary-types>.dictionary-toolbar{position:sticky;top:-22px;background:var(--el-bg-color);z-index:1;padding:8px 0}.dictionary-items{min-width:0}.dictionary-preview{margin-top:18px;padding:14px}.dictionary-preview p{margin:7px 0}@media(max-width:1000px){.dictionary-types{max-height:300px}}
.dictionary-type-pagination{position:sticky;bottom:-22px;z-index:1;background:var(--el-bg-color);padding:12px 0;display:flex;justify-content:center;flex-wrap:wrap;gap:6px}.dictionary-items>.el-pagination{display:flex;flex-wrap:wrap;gap:8px;padding:12px 0}
</style>
