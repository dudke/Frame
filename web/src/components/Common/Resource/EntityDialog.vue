<!-- 通用字段编辑表单及主子表输入。 -->
<script setup lang="ts">
import { phonePattern, emailPattern } from '@/components/Common/Form/contact-validation'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

import { computed, reactive, ref, watch, toRaw } from 'vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { type Row } from '@/api/Common/admin'
import type { Module } from '@/components/Common/Resource/resource'
import { isMultiline } from '@/components/Common/Resource/resource'
import { useAuthStore } from '@/stores/auth'
import ReferenceSelect from '@/components/Common/Resource/ReferenceSelect.vue'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
import DetailEditor from '@/components/Common/Resource/DetailEditor.vue'

const props = defineProps<{
  saveRecord: (record: Row | null, body: Record<string, unknown>) => Promise<unknown>
  module: Module
  record: Row | null
  defaults?: Record<string, unknown>
}>()
const auth = useAuthStore()
const visible = defineModel<boolean>({ default: false })
const emit = defineEmits<{ saved: [] }>()
const formRef = ref<FormInstance>()
const form = reactive<Record<string, unknown>>({})
const saving = ref(false)
const pendingFields = reactive(new Set<string>())
// 字段异步处理期间阻止保存和关闭 防止头像尚未完成就提交
function setFieldPending(key:string,pending:boolean){if(pending)pendingFields.add(key);else pendingFields.delete(key)}
const details = ref<Record<string, unknown>[]>([])
const error = ref('')
const editing = computed(() => props.record !== null)
const fields = computed(() =>
  props.module.fields.filter(
    (field) =>
      field.key !== 'organizationId' &&
      (!editing.value || !field.createOnly) &&
      (editing.value || !field.editOnly) &&
      (!field.adminOnly || auth.profile?.isAdministrator),
  ),
)
const rules = computed<FormRules>(() =>
  Object.fromEntries(
    fields.value.map((field) => {
      const checks = []
      if (field.required)
        checks.push({ required: true, message: t('请填写{0}', [t(field.label)]), trigger: 'blur' })
      if (field.maxLength)
        checks.push({
          max: field.maxLength,
          message: t('{0}最多 {1} 个字符', [t(field.label), field.maxLength]),
          trigger: 'blur',
        })
      if (field.validation)
        checks.push({pattern:field.validation==='phone'?phonePattern:emailPattern,message:t(field.validation==='phone'?'手机号格式不正确':'邮箱格式不正确'),trigger:'blur'})
      if (field.type === 'password')
        checks.push({
          min: auth.settings?.passwordMinLength,
          message: t('密码至少 {0} 位', [auth.settings?.passwordMinLength]),
          trigger: 'blur',
        })
      return [field.key, checks]
    }),
  ),
)
watch(visible, (value) => {
  if (!value) return
  error.value = ''
  pendingFields.clear()
  details.value = structuredClone(toRaw((props.record?.details as Record<string, unknown>[]) || []))
  Object.keys(form).forEach((key) => delete form[key])
  for (const field of fields.value)
    form[field.key] =
      props.record?.[field.key] ??
      props.defaults?.[field.key] ??
      (field.key === 'organizationId' ? auth.profile?.organizationId : undefined) ??
      field.default ??
      (['reference', 'dorp', 'date', 'number'].includes(field.type || '')
        ? null
        : field.type === 'switch'
          ? false
          : '')
  formRef.value?.clearValidate()
})
// 提交当前编辑内容并处理保存结果
async function save() {
  if (pendingFields.size || saving.value) return
  if (!(await formRef.value?.validate().catch(() => false))) return
  saving.value = true
  error.value = ''
  try {
    const body = {
      updatedAt: props.record?.updatedAt ?? null,
      ...Object.fromEntries(
        Object.entries(props.defaults || {}).filter(([key]) => key !== 'organizationId'),
      ),
      ...(props.module.detail ? { details: details.value } : {}),
      ...Object.fromEntries(fields.value.map((field) => [field.key, form[field.key]])),
    }
    await props.saveRecord(props.record, body)
    ElMessage.success(editing.value ? t('修改已保存') : t('新增成功'))
    visible.value = false
    emit('saved')
  } catch (cause) {
    error.value = cause instanceof Error ? cause.message : t('保存失败')
  } finally {
    saving.value = false
  }
}
</script>
<template>
  <el-dialog draggable
    v-model="visible"
    :title="t(t('{0}{1}', [editing ? t('编辑') : t('新增'), t(module.title.replace(/(?:管理|维护)$/, ''))]))"
    :width="
      module.detail
        ? 'min(1200px, 95vw)'
        : fields.length > 4
          ? 'min(900px, 95vw)'
          : 'min(560px, 95vw)'
    "
    :close-on-click-modal="false"
    :close-on-press-escape="!saving && !pendingFields.size"
    :show-close="!saving && !pendingFields.size"
    destroy-on-close
  >
    <el-alert
      v-if="error"
      :title="t(error)"
      type="error"
      :closable="false"
      show-icon
      class="dialog-alert"
    />
    <el-form
      ref="formRef"
      :model="form"
      :rules="rules"
      :class="{ 'two-columns': fields.length > 4 }"
      class="entity-form"
      label-position="right"
      label-width="120px"
      @submit.prevent="save"
    >
      <el-form-item
        v-for="field in fields"
        :key="field.key"
        :label="t(field.label)"
        :prop="field.key"
        :class="{ 'form-wide': field.wide || isMultiline(field), 'has-hint': !!field.hint }"
      >
        <slot :name="`field-${field.key}`" :form="form" :editing="editing" :saving="saving" :set-pending="(pending:boolean) => setFieldPending(field.key,pending)">
        <DorpSelect
          v-if="field.type === 'dorp'"
          :model-value="form[field.key] == null ? null : String(form[field.key])"
          @update:model-value="
            form[field.key] = field.numeric && $event !== null ? Number($event) : $event
          "
          :resource="field.dorp!"
          :value-mode="field.valueMode"
          :consumer="module.generated || module.resource === 'users' ? module.resource : undefined"
          :action="editing ? 'update' : 'create'"
          :disabled="saving"
        />
        <ReferenceSelect
          v-else-if="field.type === 'reference'"
          v-model="form[field.key] as string | null"
          :resource="field.reference!"
          :label-key="field.referenceLabelKey"
          :exclude-id="field.key === 'parentId' ? record?.id : undefined"
          :disabled="saving"
        />
        <el-switch
          v-else-if="field.type === 'switch'"
          v-model="form[field.key] as boolean"
          :disabled="saving"
          :active-text="t(field.activeText || '启用')"
          :inactive-text="t(field.inactiveText || '停用')"
        />
        <el-select
          v-else-if="field.type === 'select'"
          v-model="form[field.key] as string | number"
          :disabled="saving"
          style="width: 100%"
        >
          <el-option
            v-for="choice in field.choices"
            :key="choice.value"
            :label="t(choice.label)"
            :value="choice.value"
          />
        </el-select>
        <el-date-picker
          v-else-if="field.type === 'date'"
          v-model="form[field.key] as string"
          type="datetime"
          value-format="YYYY-MM-DDTHH:mm:ss.SSSZ"
          :disabled="saving"
        />
        <el-input-number
          v-else-if="field.type === 'number'"
          v-model="form[field.key] as number"
          :disabled="saving"
          :min="-2147483648"
          :max="2147483647"
        />
        <el-input
          v-else
          v-model="form[field.key] as string"
          :type="isMultiline(field) ? 'textarea' : field.type === 'password' ? 'password' : 'text'"
          :autosize="isMultiline(field) ? { minRows: 3, maxRows: 6 } : false"
          :show-password="field.type === 'password'"
          :maxlength="field.maxLength"
          :disabled="saving || (editing && field.immutable)"
          :autocomplete="field.type === 'password' ? 'new-password' : 'off'"
        />
        </slot>
        <p v-if="field.hint" class="field-hint">{{ t(field.hint) }}</p>
      </el-form-item>
    </el-form>
    <DetailEditor
      v-if="module.detail"
      v-model="details"
      :fields="module.detail.fields"
      :consumer="module.generated ? module.resource : undefined"
      :action="editing ? 'update' : 'create'"
      :disabled="saving"
      :max-rows="auth.settings?.maxTreeNodes || 10000"
    />
    <template #footer
      ><el-button class="action-close" :disabled="saving || !!pendingFields.size" @click="visible = false"
        ><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button
      ><el-button class="action-save" type="primary" :loading="saving" :disabled="!!pendingFields.size" @click="save"
        ><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button
      ></template
    >
  </el-dialog>
</template>
