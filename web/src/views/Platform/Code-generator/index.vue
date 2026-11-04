<!-- 页面路由 /platform/code-generator
后端目录 api/Domains/Platform/Code-generator
数据表 sys_code_generation_history
实体 CodeGenerationHistory
DTO GeneratorField GeneratorInput GeneratedFile GeneratorHistoryDetail
-->
<!-- 代码生成页面 集中维护历史查询 表结构 预览与生成请求 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import {
  computed,
  reactive,
  ref,
  watch,
  onMounted,
  onBeforeUnmount,
  effectScope,
  shallowRef,
  type EffectScope,
} from 'vue'
import { t } from '@/i18n'
import { ElMessageBox } from 'element-plus'
import { request } from '@/api/Common/client'
import type { Page, FieldDefinition, FieldFilter } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import { ElMessage } from 'element-plus'
import type { GeneratedFile } from '@/views/Platform/Code-generator/Shared/CodePreview.vue'
import type { SchemaField } from '@/views/Platform/Code-generator/Shared/SchemaFields.vue'
import CodeGenerationHistory from '@/views/Platform/Code-generator/Shared/CodeGenerationHistory.vue'
import CodeGeneratorForm from '@/views/Platform/Code-generator/Shared/CodeGeneratorForm.vue'
import CodePreview from '@/views/Platform/Code-generator/Shared/CodePreview.vue'
const activeTab=ref('history')
const adding = computed({get:()=>activeTab.value!=='history',set:(value:boolean)=>{activeTab.value=value?'add':'history'}})
const historyState = createHistory()
const formState = shallowRef<ReturnType<typeof createGeneratorForm> | null>(null)
let formScope: EffectScope | undefined
watch(adding, (value) => {
  if (value && !formState.value) {
    formScope = effectScope()
    formState.value = formScope.run(() =>
      createGeneratorForm(() => {
        void historyState.reload()
      }),
    )!
  }
})
onBeforeUnmount(() => formScope?.stop())
// 创建保留查询条件与历史快照的页面状态
function createHistory() {
  // 历史保存在当前组织库 详情展示当时的源码而非当前文件
  interface HistoryRecord {
    id: string
    tableName: string
    description: string
    action: string
    status: string
    createMenu: boolean
    createdAt: string
    createdByUserId: string
    error: string
  }
  interface HistoryDetail {
    record: HistoryRecord
    input: Record<string, unknown>
    files: GeneratedFile[]
  }
  const auth = useAuthStore()
  const records = ref<HistoryRecord[]>([])
  const page = ref(1)
  const total = ref(0)
  const pageSize = Math.min(20, auth.settings?.maxPageSize || 20)
  const loading = ref(false)
  const filters = ref<FieldFilter[]>([])
  const selected = ref<Set<string>>(new Set())
  const queryFields: FieldDefinition[] = [
    { key: 'tableName', label: '表名称', type: 'text', searchable: true, importable: false },
    { key: 'description', label: '中文名称', type: 'text', searchable: true, importable: false },
    {
      key: 'status',
      label: '状态',
      type: 'text',
      searchable: true,
      importable: false,
      dorp: 'dictionary:generator_status',
    },
    {
      key: 'action',
      label: '操作类型',
      type: 'text',
      searchable: true,
      importable: false,
      dorp: 'dictionary:generator_action',
    },
    { key: 'createMenu', label: '生成菜单', type: 'boolean', searchable: true, importable: false },
    { key: 'createdAt', label: '操作时间', type: 'date', searchable: true, importable: false },
  ]
  // 提交查询条件并返回第一页
  function search(value: FieldFilter[]) {
    filters.value = value
    page.value = 1
    void load()
  }
  // 维护当前历史记录选择状态
  function select(id: string, checked: boolean) {
    const next = new Set(selected.value)
    if (checked) next.add(id)
    else next.delete(id)
    selected.value = next
  }
  const error = ref('')
  const visible = ref(false)
  const detail = ref<HistoryDetail | null>(null)
  const detailLoading = ref(false)
  const detailError = ref('')
  let loadVersion = 0
  let detailVersion = 0
  onBeforeUnmount(() => {
    loadVersion++
    detailVersion++
  })
  // 翻译历史记录状态名称
  function label(value: string) {
    return t(
      (
        {
          preview: '预览',
          generate: '生成代码',
          running: '进行中',
          success: '成功',
          failed: '失败',
        } as Record<string, string>
      )[value] || value,
    )
  }
  // 读取当前页面授权范围内的数据
  async function load() {
    const version = ++loadVersion
    loading.value = true
    error.value = ''
    try {
      const params = new URLSearchParams({ page: String(page.value), pageSize: String(pageSize) })
      if (filters.value.length) params.set('filters', JSON.stringify(filters.value))
      const result = await request<Page<HistoryRecord>>('/code-generator/history?' + params)
      if (version !== loadVersion) return
      records.value = result.items
      selected.value = new Set()
      total.value = result.total
    } catch (cause) {
      if (version === loadVersion)
        error.value = cause instanceof Error ? cause.message : t('历史记录读取失败')
    } finally {
      if (version === loadVersion) loading.value = false
    }
  }
  // 刷新历史列表并保留查询条件
  async function reload() {
    page.value = 1
    await load()
  }
  // 读取指定历史记录及当时的源码快照
  async function open(record: HistoryRecord) {
    const version = ++detailVersion
    visible.value = true
    detail.value = null
    detailLoading.value = true
    detailError.value = ''
    try {
      const result = await request<HistoryDetail>('/code-generator/history/' + record.id)
      if (version === detailVersion) detail.value = result
    } catch (cause) {
      if (version === detailVersion)
        detailError.value = cause instanceof Error ? cause.message : t('历史记录读取失败')
    } finally {
      if (version === detailVersion) detailLoading.value = false
    }
  }
  // 确认删除并刷新当前列表
  async function remove(record: HistoryRecord) {
    try { await ElMessageBox.confirm(t('删除此历史记录？已生成的代码和菜单会保留。'),t('删除'),{type:'warning',confirmButtonText:t('删除'),cancelButtonText:t('取消')}) } catch { return }
    error.value=''
    try { await request('/code-generator/history/'+record.id,{method:'DELETE'});if(records.value.length===1&&page.value>1)page.value--;if(detail.value?.record.id===record.id)visible.value=false;await load() }
    catch(cause){error.value=cause instanceof Error?cause.message:t('删除失败')}
  }
  onMounted(load)

  return {
    auth,
    records,
    page,
    total,
    pageSize,
    loading,
    selected,
    queryFields,
    search,
    select,
    error,
    visible,
    detail,
    detailLoading,
    detailError,
    label,
    load,
    reload,
    open,
    remove,
  }
}
// 创建表结构编辑及预览生成状态
function createGeneratorForm(onChanged: () => void) {
  // 系统管理代码生成器 手工结构 预览与一键写入
  const auth = useAuthStore()
  const mode = ref('single')
  // 常用编码名称组合 可以按实际业务增减字段
  const defaultFields = (): SchemaField[] =>
    ['code', 'name'].map((name) => ({
      name,
      type: 'NAME',
      description: name === 'code' ? '编码' : '名称',
      englishName: name === 'code' ? 'Code' : 'Name',
      nullable: false,
      isPrimaryKey: false,
      referenceResource: '',
      defaultValue: null,
      query: true,
      queryType: 'text',
      create: true,
      edit: true,
    }))
  const form = reactive({
    tableName: '',
    isBusinessTable: true,
    description: '',
    englishName: '',
    remark: '',
    parentMenuId: null as string | null,
    createMenu: true,
    fields: defaultFields(),
    indexFields: [] as string[],
    detailTableName: '',
    detailDescription: '',
    detailFields: defaultFields(),
    detailIndexFields: [] as string[],
  })
  const files = ref<GeneratedFile[]>([])
  const previewReady = ref(false)
  const previewSnapshot = ref('')
  const generated = ref<string[]>([])
  const busy = ref(false)
  const parsing = ref(false)
  const error = ref('')
  const payload = computed(() => ({
    ...form,
    parentMenuId: form.createMenu ? form.parentMenuId : null,
    detailTableName: mode.value === 'master' ? form.detailTableName : '',
    detailDescription: mode.value === 'master' ? form.detailDescription : '',
    detailFields: mode.value === 'master' ? form.detailFields : [],
    detailIndexFields: mode.value === 'master' ? form.detailIndexFields : [],
  }))
  // 修改索引只需更新源码预览 修改表结构则重新锁定索引选择
  const previewedSchema = ref('')
  const schemaSnapshot = computed(() =>
    JSON.stringify({
      ...payload.value,
      indexFields: [],
      detailIndexFields: [],
    }),
  )
  const indexesEnabled = computed(() => previewedSchema.value === schemaSnapshot.value)
  const commonIndexFields = [
    { name: 'id', description: '主键' },
    { name: 'organization_id', description: '所属组织' },
    { name: 'created_at', description: '创建时间' },
    { name: 'updated_at', description: '修改时间' },
    { name: 'created_by_user_id', description: '创建用户' },
    { name: 'update_by_user_id', description: '修改用户' },
    { name: 'is_deleted', description: '删除标记' },
  ]
  const mainIndexFields = computed(() => [...form.fields, ...commonIndexFields])
  const detailIndexFields = computed(() => [
    ...form.detailFields,
    ...commonIndexFields,
    { name: 'master_id', description: '主表标识' },
  ])
  watch(
    schemaSnapshot,
    () => {
      previewedSchema.value = ''
      form.indexFields = []
      form.detailIndexFields = []
    },
    { flush: 'sync' },
  )
  watch(
    payload,
    () => {
      files.value = []
      generated.value = []
      previewReady.value = false
    },
    { deep: true },
  )
  // 校验表结构并读取生成源码预览
  async function preview() {
    if (busy.value || parsing.value) return
    busy.value = true
    previewReady.value = false
    files.value = []
    error.value = ''
    generated.value = []
    const snapshot = JSON.stringify(payload.value)
    try {
      const result = await request<GeneratedFile[]>('/code-generator/preview', {
        method: 'POST',
        body: JSON.parse(snapshot),
      })
      if (JSON.stringify(payload.value) !== snapshot) {
        error.value = t('表结构已修改，请重新预览')
        return
      }
      files.value = result
      previewSnapshot.value = snapshot
      previewReady.value = true
      previewedSchema.value = schemaSnapshot.value
    } catch (cause) {
      error.value = cause instanceof Error ? cause.message : t('预览失败')
    } finally {
      busy.value = false
      onChanged()
    }
  }
  // 按已预览结构生成源码并刷新历史
  async function generate() {
    if (busy.value || parsing.value || !previewReady.value || !files.value.length) return
    if (JSON.stringify(payload.value) !== previewSnapshot.value) {
      previewReady.value = false
      error.value = t('表结构已修改，请重新预览')
      return
    }
    busy.value = true
    error.value = ''
    try {
      generated.value = await request('/code-generator/generate', {
        method: 'POST',
        body: JSON.parse(previewSnapshot.value),
      })
      previewReady.value = false
      await auth.loadProfile(true).catch(() => ElMessage.warning(t('代码已生成，请刷新权限以更新菜单')))
      ElMessage.success(t('文件已生成，重新构建并重启后端后生效'))
    } catch (cause) {
      error.value = cause instanceof Error ? cause.message : t('生成失败')
    } finally {
      busy.value = false
      onChanged()
    }
  }

  return {
    auth,
    mode,
    form,
    files,
    previewReady,
    generated,
    busy,
    parsing,
    error,
    indexesEnabled,
    mainIndexFields,
    detailIndexFields,
    preview,
    generate,
  }
}
</script>
<template>
  <section class="resource-page code-generator-page">
    <header class="generator-page-heading">
      <div><h2>{{t('代码生成器')}}</h2><p>{{t('历史记录、结构维护与源码预览集中管理')}}</p></div>
      <span class="generator-safety-note">{{t('生成前请先预览，已有文件不会覆盖')}}</span>
    </header>
    <el-tabs v-model="activeTab" :before-leave="()=>!(formState?.busy.value || formState?.parsing.value)">
      <el-tab-pane name="history" ><template #label><span class="tab-label"><AppIcon name="logs" :size="16"/>{{t('生成历史')}}</span></template></el-tab-pane>
      <el-tab-pane name="add" ><template #label><span class="tab-label"><AppIcon name="plus" :size="16"/>{{t('添加代码生成')}}</span></template></el-tab-pane>
      <el-tab-pane name="preview" ><template #label><span class="tab-label"><AppIcon name="search" :size="16"/>{{t('代码预览')}}</span></template></el-tab-pane>
    </el-tabs>
    <CodeGenerationHistory v-show="activeTab==='history'" class="generator-history-panel" :state="historyState" @add="adding = true" />
    <CodeGeneratorForm v-if="formState" v-show="activeTab==='add'" class="generator-editor-panel" :state="formState" hide-preview @previewed="activeTab='preview'" />
    <div v-if="activeTab==='preview'" class="generator-preview-panel">
      <template v-if="formState?.files.value.length">
        <div class="generator-actions"><el-button class="action-nav" type="info" @click="activeTab='add'"><AppIcon name="back" :size="16" />{{t('返回编辑')}}</el-button><el-button type="primary" :loading="formState.busy.value" :disabled="!formState.previewReady.value" @click="formState.generate"><AppIcon name="arrow" :size="16" />{{t('一键生成前后端')}}</el-button></div>
        <el-alert v-if="formState.error.value" :title="formState.error.value" type="error" :closable="false" />
        <el-alert v-if="formState.generated.value.length" :title="t('生成成功，请重新构建并重启后端，前端构建工具会发现新页面。新建表由后端结构同步创建。')" type="success" :closable="false" />
        <details v-if="formState.generated.value.length" class="generator-generated-files"><summary>{{t('已生成文件')}}</summary><ul><li v-for="file in formState.generated.value" :key="file">{{file}}</li></ul></details>
        <CodePreview :files="formState.files.value" />
      </template>
      <el-empty v-else :description="t('请先填写结构并预览代码')" />
    </div>
  </section>
</template>
<style scoped>
.workspace-main > .code-generator-page{display:flex;flex-direction:column;height:100%;min-height:0;overflow:hidden;gap:0}.generator-page-heading{display:flex;justify-content:space-between;align-items:center;gap:20px;flex-shrink:0;padding:2px 0 18px}.generator-page-heading h2{font-size:23px;line-height:1.4;margin:0 0 7px}.generator-page-heading p{margin:0;font-size:13px;color:var(--text-muted)}.generator-safety-note{font-size:12px;padding:10px 14px;border-radius:9px;background:var(--el-color-primary-light-9);color:var(--el-color-primary);line-height:1.6}.code-generator-page > :deep(.el-tabs){flex-shrink:0}.generator-history-panel{flex:1;min-height:0}.generator-editor-panel,.generator-preview-panel{flex:1;min-height:0;overflow:auto;scrollbar-gutter:stable;padding:2px 8px 24px 0}.generator-preview-panel{padding:20px;border:1px solid var(--el-border-color-light);border-radius:12px;background:var(--el-bg-color)}.generator-preview-panel > .generator-actions{margin:0 0 18px;justify-content:flex-end}.generator-generated-files{font-size:13px;margin:14px 0;color:var(--text-muted)}.generator-generated-files li{line-height:1.8;overflow-wrap:anywhere}@media(max-width:700px){.generator-page-heading{align-items:flex-start;flex-direction:column;gap:10px;padding-bottom:12px}.generator-safety-note{width:100%;box-sizing:border-box}.generator-preview-panel{padding:14px}}
</style>
