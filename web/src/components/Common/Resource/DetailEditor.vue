<!-- 主子表明细行编辑。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

// 主子表公共明细编辑器 明细归属由后端绑定
import type { Field } from '@/components/Common/Resource/resource'
import { isMultiline } from '@/components/Common/Resource/resource'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
const props = defineProps<{ fields: Field[]; disabled?: boolean; maxRows: number; consumer?: string; action?: 'create' | 'update' }>()
const rows = defineModel<Record<string, unknown>[]>({ required: true })
// 追加一行并填充字段默认值
function add() {
  rows.value.push(
    Object.fromEntries([
      ['id', '0'],
      ...props.fields.map((field) => [
        field.key,
        field.default ?? (field.type === 'switch' ? false : null),
      ]),
    ]),
  )
}
// 判断当前字段是否允许编辑
function editable(row: Record<string, unknown>, field: Field) {
  const editing = !!row.id && row.id !== '0'
  return !props.disabled && (editing ? !field.createOnly : !field.editOnly)
}
</script>
<template>
  <div class="detail-editor">
    <div class="generator-actions">
      <strong>{{ t('明细') }}</strong
      ><el-button class="action-create" type="primary" :disabled="disabled || rows.length >= maxRows" @click="add"
        ><AppIcon name="plus" :size="16" />{{ t('添加明细') }}</el-button
      ><span>{{ t(rows.length) }} / {{ t(maxRows) }}</span>
    </div>
    <div class="schema-scroll">
      <table
        v-resizable-columns="`detail-editor:${fields.map((field) => field.key).join(',')}`"
        class="schema-table"
      >
        <thead>
          <tr>
            <th>{{ t('序号') }}</th>
            <th v-for="field in fields" :key="field.key">
              {{ t(field.label) }}<span v-if="field.required" class="required-mark"> *</span>
            </th>
            <th>{{ t('操作') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="(row, index) in rows" :key="index">
            <td>{{ t(index + 1) }}</td>
            <td v-for="field in fields" :key="field.key">
              <DorpSelect
                v-if="field.type === 'dorp'"
                v-model="row[field.key] as string | null"
                :resource="field.dorp!"
                :consumer="consumer" :action="action"
                :disabled="!editable(row, field)"
              />
              <el-date-picker
                v-else-if="field.type === 'date'"
                v-model="row[field.key] as string"
                type="datetime"
                value-format="YYYY-MM-DDTHH:mm:ss.SSSZ"
                :disabled="!editable(row, field)"
              />
              <el-switch
                v-else-if="field.type === 'switch'"
                v-model="row[field.key] as boolean"
                :disabled="!editable(row, field)"
              />
              <el-input-number
                v-else-if="field.type === 'number'"
                v-model="row[field.key] as number"
                :disabled="!editable(row, field)"
              />
              <el-input
                v-else
                v-model="row[field.key] as string"
                :disabled="!editable(row, field)"
                :type="isMultiline(field) ? 'textarea' : 'text'"
                :autosize="isMultiline(field) ? { minRows: 2, maxRows: 6 } : false"
                :maxlength="field.maxLength"
              />
            </td>
            <td>
              <el-button class="action-delete" link type="danger" :disabled="disabled" @click="rows.splice(index, 1)"
                ><AppIcon name="delete" :size="16" />{{ t('移除明细') }}</el-button
              >
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
