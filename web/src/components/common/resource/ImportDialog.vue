<!-- 模板下载、文件映射及批量导入。 -->
<script setup lang="ts">
import AppIcon from '@/components/common/ui/AppIcon.vue'
import { t } from '@/i18n'

// 文件解析使用后端已有 MiniExcel 前端只维护一对一映射 不新增 Excel 依赖
import { computed, ref, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { adminApi, type ImportPreview } from '@/api/common/admin'
import type { Module } from '@/components/common/resource/resource'
import { useAuthStore } from '@/stores/auth'
const props = defineProps<{ module: Module }>()
const visible = defineModel<boolean>({ default: false })
const emit = defineEmits<{ saved: [] }>()
const auth = useAuthStore()
const file = ref<File | null>(null)
const preview = ref<ImportPreview | null>(null)
const sources = ref<Record<string, string>>({})
const busy = ref(false),
  error = ref('')
let version = 0
const fields = computed(
  () =>
    preview.value?.fields.filter(
      (field) =>
        !props.module.fields.find((item) => item.key === field.key)?.adminOnly ||
        auth.profile?.isAdministrator,
    ) || [],
)
watch(visible, () => {
  version++
  file.value = null
  preview.value = null
  sources.value = {}
  error.value = ''
})
// 读取并校验用户选择的文件或类型
async function choose(event: Event) {
  const input = event.target as HTMLInputElement,
    selected = input.files?.[0]
  input.value = ''
  if (!selected || !auth.settings) return
  const current = ++version
  preview.value = null
  error.value = ''
  file.value = null
  if (
    !selected.name.toLowerCase().endsWith('.xlsx') ||
    selected.size > auth.settings.maxUploadBytes
  ) {
    error.value = t('请选择不超过 {0} MiB 的 xlsx 文件', [auth.settings.maxUploadBytes / 1048576])
    return
  }
  busy.value = true
  try {
    const result = await adminApi.preview(
      props.module.resource,
      selected,
      auth.settings.importTimeoutSeconds * 1000,
    )
    if (current !== version) return
    preview.value = result
    file.value = selected
    sources.value = {}
    // 唯一同名中文表头自动匹配 其余列由用户手动选择
    for (const field of fields.value) {
      const found = result.columns.filter(
        (column) =>
          column.label === field.label || column.label.toLowerCase() === field.key.toLowerCase(),
      )
      if (found.length === 1) sources.value[field.key] = found[0]!.column
    }
  } catch (cause) {
    if (current === version) error.value = cause instanceof Error ? cause.message : t('解析失败')
  } finally {
    busy.value = false
  }
}
// 下载当前功能的导入模板
async function template() {
  try {
    await adminApi.template(props.module.resource, props.module.title)
  } catch (cause) {
    error.value = String(cause)
  }
}
// 提交当前编辑内容并处理保存结果
async function save() {
  if (!file.value || !auth.settings) return
  const mapping = Object.entries(sources.value)
    .filter(([, source]) => source)
    .map(([targetField, sourceColumn]) => ({ targetField, sourceColumn }))
  if (!mapping.length) {
    error.value = t('请至少匹配一列')
    return
  }
  if (new Set(mapping.map((pair) => pair.sourceColumn)).size !== mapping.length) {
    error.value = t('同一来源列只能匹配一个字段')
    return
  }
  busy.value = true
  error.value = ''
  try {
    const count = await adminApi.import(
      props.module.resource,
      file.value,
      mapping,
      auth.settings.importTimeoutSeconds * 1000,
    )
    ElMessage.success(t('成功导入 {0} 行', [count]))
    visible.value = false
    emit('saved')
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('导入失败')
  } finally {
    busy.value = false
  }
}
</script>
<template>
  <el-dialog draggable
    v-model="visible"
    :title="t('导入数据')"
    width="700px"
    :close-on-click-modal="false"
    :show-close="!busy"
    :close-on-press-escape="!busy"
    destroy-on-close
  >
    <div class="import-top">
      <span
        >{{ t('最多') }}{{ t(auth.settings?.maxImportRows.toLocaleString())
        }}{{ t('行数据') }}</span
      ><el-button link type="primary" :disabled="busy" @click="template"
        ><AppIcon name="download" :size="16" />{{ t('下载导入模板') }}</el-button
      >
    </div>
    <label class="import-file"
      ><span>{{ t(file?.name || t('选择 .xlsx 文件，自动解析列头')) }}</span
      ><input type="file" accept=".xlsx" :disabled="busy" @change="choose"
    /></label>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" class="dialog-alert" />
    <div v-loading="busy" class="import-mapping">
      <template v-if="preview"
        ><div class="mapping-heading">
          <span>{{ t('本页面可导入字段') }}</span
          ><span>{{ t('匹配文件中的列') }}</span>
        </div>
        <div v-for="field in fields" :key="field.key" class="mapping-row">
          <span>{{ t(field.label) }}</span
          ><el-select
            v-model="sources[field.key]"
            clearable
            :placeholder="t('不导入此字段')"
            :disabled="busy"
            ><el-option
              v-for="column in preview.columns"
              :key="column.column"
              :label="t(t('{0} · {1}', [column.column, column.label || t('空表头')]))"
              :value="column.column"
              :disabled="
                Object.entries(sources).some(
                  ([key, source]) => key !== field.key && source === column.column,
                )
              "
          /></el-select>
        </div>
      </template>
    </div>
    <p class="field-hint">
      {{ t('按编码匹配已有记录时更新，否则新增。未匹配的来源列忽略；任意行失败整批回滚。') }}
    </p>
    <template #footer
      ><el-button :disabled="busy" @click="visible = false"
        ><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button
      ><el-button type="primary" :loading="busy" :disabled="!preview" @click="save"
        ><AppIcon name="upload" :size="16" />{{ t('确认导入') }}</el-button
      ></template
    >
  </el-dialog>
</template>
