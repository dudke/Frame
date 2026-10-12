<!-- 代码生成页面 集中维护历史查询 表结构 预览与生成请求 -->
<script setup lang="ts">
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
import { language, t } from '@/i18n'
import { request } from '@/api/client'
import type { Page, FieldDefinition, FieldFilter } from '@/api/admin'
import { useAuthStore } from '@/stores/auth'
import { ElMessage } from 'element-plus'
import type { GeneratedFile } from '@/components/PlatformManagement/CodeGenerator/CodePreview.vue'
import type { SchemaField } from '@/components/PlatformManagement/CodeGenerator/SchemaFields.vue'
import CodeGenerationHistory from '@/components/PlatformManagement/CodeGenerator/CodeGenerationHistory.vue'
import CodeGeneratorForm from '@/components/PlatformManagement/CodeGenerator/CodeGeneratorForm.vue'
const adding = ref(false)
const historyState = createHistory()
const formState = shallowRef<ReturnType<typeof createGeneratorForm> | null>(null)
let formScope: EffectScope | undefined
watch(adding, (value) => {
  formScope?.stop()
  if (value) {
    formScope = effectScope()
    formState.value = formScope.run(() =>
      createGeneratorForm(() => {
        void historyState.reload()
      }),
    )!
  }
})
onBeforeUnmount(() => formScope?.stop())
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
      choices: [
        { label: '进行中', value: 'running' },
        { label: '成功', value: 'success' },
        { label: '失败', value: 'failed' },
      ],
    },
    {
      key: 'action',
      label: '操作类型',
      type: 'text',
      searchable: true,
      importable: false,
      choices: [
        { label: '预览', value: 'preview' },
        { label: '生成代码', value: 'generate' },
      ],
    },
    { key: 'createMenu', label: '生成菜单', type: 'boolean', searchable: true, importable: false },
    { key: 'createdAt', label: '操作时间', type: 'date', searchable: true, importable: false },
  ]
  function search(value: FieldFilter[]) {
    filters.value = value
    page.value = 1
    void load()
  }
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
  async function reload() {
    page.value = 1
    await load()
  }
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
  }
}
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
      await auth.loadProfile().catch(() => ElMessage.warning(t('代码已生成，请刷新权限以更新菜单')))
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
  <section class="resource-page">
    <CodeGenerationHistory :state="historyState" @add="adding = true" />
    <el-dialog draggable
      v-model="adding"
      :title="t('添加代码生成')"
      width="95%"
      top="3vh"
      destroy-on-close
      :close-on-click-modal="false"
      :close-on-press-escape="!(formState?.busy.value || formState?.parsing.value)"
      :show-close="!(formState?.busy.value || formState?.parsing.value)"
    >
      <CodeGeneratorForm v-if="formState" :state="formState" />
    </el-dialog>
  </section>
</template>
