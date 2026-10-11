<script setup lang="ts">
import AppIcon from '@/components/AppIcon.vue'
import { t } from '@/i18n'

// 系统管理代码生成器 手工结构 预览与一键写入
import { computed, reactive, ref, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { request } from '@/api/client'
import { useAuthStore } from '@/stores/auth'
import ReferenceSelect from '@/components/ReferenceSelect.vue'
import SchemaFields, { type SchemaField } from '@/components/SchemaFields.vue'
import CodePreview, { type GeneratedFile } from '@/components/CodePreview.vue'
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
const emit = defineEmits<{ changed: [] }>()
const previewReady = ref(false)
const previewSnapshot = ref('')
const generated = ref<string[]>([])
const busy = ref(false)
const parsing = ref(false)
defineExpose({ busy: computed(() => busy.value || parsing.value) })
const error = ref('')
const payload = computed(() => ({
  ...form,
  parentMenuId: form.createMenu ? form.parentMenuId : null,
  detailTableName: mode.value === 'master' ? form.detailTableName : '',
  detailDescription: mode.value === 'master' ? form.detailDescription : '',
  detailFields: mode.value === 'master' ? form.detailFields : [],
  detailIndexFields: mode.value === 'master' ? form.detailIndexFields : [],
}))
// 修改索引只需更新源码预览；修改表结构则重新锁定索引选择。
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
    emit('changed')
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
    emit('changed')
  }
}
</script>
<template>
  <section class="generator-page">
    <h2>{{ t('代码生成器') }}</h2>
    <p>
      {{
        t(
          '手工定义表结构，生成实体、契约、验证器、仓储、业务服务、接口及前端页面配置。已有文件和表不会覆盖。',
        )
      }}
    </p>
    <fieldset :disabled="busy || parsing" class="generator-fieldset">
      <el-form label-position="right" label-width="110px" class="generator-form">
        <el-form-item :label="t('生成类型')" required
          ><el-select v-model="mode"
            ><el-option :label="t('单表')" value="single" /><el-option
              :label="t('主子表')"
              value="master" /></el-select
        ></el-form-item>
        <el-form-item :label="t('表名称')" required
          ><el-input v-model="form.tableName" placeholder="mes_torque_test"
        /></el-form-item>
        <el-form-item :label="t('中文名称')" required
          ><el-input v-model="form.description" :placeholder="t('螺丝扭力测试')"
        /></el-form-item>
        <el-form-item :label="t('英文名称')"
          ><el-input v-model="form.englishName" placeholder="Torque tests"
        /></el-form-item>
        <el-form-item :label="t('是否业务表')"
          ><el-switch
            v-model="form.isBusinessTable"
            :active-text="t('组织业务表')"
            :inactive-text="t('主库配置表')"
        /></el-form-item>
        <el-form-item :label="t('生成菜单')"><el-switch v-model="form.createMenu" /></el-form-item>
        <el-form-item v-if="form.createMenu" :label="t('上级菜单')" required
          ><ReferenceSelect v-model="form.parentMenuId" resource="menus" :directories-only="true"
        /></el-form-item>
        <el-form-item :label="t('备注')" class="form-wide"
          ><el-input v-model="form.remark" type="textarea" :autosize="{ minRows: 3, maxRows: 6 }"
        /></el-form-item>
      </el-form>
      <p class="required-hint">
        <span class="required-mark">*</span>
        {{ t('标记为必填，主表和子表至少各填写一个业务字段；英文名称和备注可选。') }}
      </p>
      <h3>{{ t('主表字段') }} <span class="required-mark">*</span></h3>
      <SchemaFields v-model="form.fields" @parsing="parsing = $event" />
      <el-form label-position="right" label-width="110px" class="generator-form">
        <el-form-item :label="t('主表索引')" class="form-wide">
          <el-select
            v-model="form.indexFields"
            multiple
            filterable
            :disabled="!indexesEnabled || busy || parsing"
            :placeholder="t('先预览代码，再选择索引字段')"
          >
            <el-option
              v-for="field in mainIndexFields"
              :key="field.name"
              :label="t(field.description) + ' (' + field.name + ')'"
              :value="field.name"
            />
          </el-select>
          <span v-if="form.indexFields.length">{{ form.indexFields.join(', ') }}</span>
        </el-form-item>
      </el-form>
      <template v-if="mode === 'master'">
        <h3>{{ t('子表') }}</h3>
        <el-form label-position="right" label-width="110px" class="generator-form"
          ><el-form-item :label="t('子表名称')" required
            ><el-input
              v-model="form.detailTableName"
              placeholder="mes_torque_detail" /></el-form-item
          ><el-form-item :label="t('子表中文名称')" required
            ><el-input
              v-model="form.detailDescription"
              :placeholder="t('扭力测试明细')" /></el-form-item
        ></el-form>
        <SchemaFields v-model="form.detailFields" @parsing="parsing = $event" />
        <el-form label-position="right" label-width="110px" class="generator-form">
          <el-form-item :label="t('子表索引')" class="form-wide">
            <el-select
              v-model="form.detailIndexFields"
              multiple
              filterable
              :disabled="!indexesEnabled || busy || parsing"
              :placeholder="t('先预览代码，再选择索引字段')"
            >
              <el-option
                v-for="field in detailIndexFields"
                :key="field.name"
                :label="t(field.description) + ' (' + field.name + ')'"
                :value="field.name"
              />
            </el-select>
            <span v-if="form.detailIndexFields.length">{{
              form.detailIndexFields.join(', ')
            }}</span>
          </el-form-item>
        </el-form>
        <p>
          {{
            t('主子表通过主表弹窗保存明细，保存失败不会保留本次修改。主子表暂不支持 Excel 导入。')
          }}
        </p>
      </template>
      <p>{{ t('所选字段按顺序组成一个普通联合索引，最多三十二个；调整后需重新预览代码。') }}</p>
    </fieldset>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" show-icon />
    <div class="generator-actions">
      <el-button type="info" :loading="busy || parsing" @click="preview"
        ><AppIcon name="search" :size="16" />{{ t('预览代码') }}</el-button
      ><el-button type="primary" :disabled="busy || parsing || !previewReady" @click="generate"
        ><AppIcon name="code" :size="16" />{{ t('一键生成前后端') }}</el-button
      >
    </div>
    <CodePreview v-if="files.length" :files="files" />
    <template v-if="generated.length"
      ><el-alert
        :title="
          t('生成成功，请重新构建并重启后端，前端构建工具会发现新页面。新建表由后端结构同步创建。')
        "
        type="success"
        :closable="false"
      />
      <ul>
        <li v-for="file in generated" :key="file">{{ t(file) }}</li>
      </ul></template
    >
  </section>
</template>
