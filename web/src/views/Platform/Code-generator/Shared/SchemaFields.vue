<!-- 生成字段、默认值及索引编辑。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

// 手工表结构编辑器 仅解析字段表格 解析错误不修改已有字段
import { ref, watch } from 'vue'
import { parseSchemaTable } from '@/views/Platform/Code-generator/Shared/schema-parser'
import { modules } from '@/modules/navigation'
import { ElMessage } from 'element-plus'
export interface SchemaField {
  name: string
  type: string
  description: string
  englishName: string
  nullable: boolean
  isPrimaryKey: boolean
  referenceResource: string
  defaultValue: string | null
  query: boolean
  queryType: string
  create: boolean
  edit: boolean
}
const fields = defineModel<SchemaField[]>({ required: true })
const mustInput = (field: SchemaField) => !field.nullable && field.defaultValue === null
watch(fields, values => { for (const field of values) if (mustInput(field)) { field.create = true; field.edit = true } }, {deep:true,immediate:true})
const pasted = ref('')
const parsing = ref(false)
const emit = defineEmits<{ parsing: [value: boolean] }>()
// 下载代码生成器的字段模板
function downloadTemplate() {
  const anchor = document.createElement('a')
  anchor.href = import.meta.env.BASE_URL + 'templates/code-generator.md'
  anchor.download = '代码生成字段模板.md'
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
}
const queryType: Record<string, string> = {
  NAME: 'text',
  DATE: 'date',
  INT: 'number',
  DECIMAL: 'number',
  BOOL: 'boolean',
}
// 切换字段类型并清理不兼容的引用
function changeType(field: SchemaField) {
  field.queryType = queryType[field.type]!
  if (field.type !== 'NAME') field.referenceResource = ''
}
// 追加一行并填充字段默认值
function add() {
  fields.value.push({
    name: '',
    type: 'NAME',
    description: '',
    englishName: '',
    nullable: false,
    isPrimaryKey: false,
    referenceResource: '',
    defaultValue: null,
    query: false,
    queryType: 'text',
    create: true,
    edit: true,
  })
}
// 解析输入的字段定义并更新编辑列表
async function parse() {
  if (parsing.value) return
  parsing.value = true
  emit('parsing', true)
  try {
    const result = parseSchemaTable(pasted.value)
    if (!result.length) throw new Error(t('没有可解析的字段'))
    if (
      new Set([...fields.value, ...result].map((field) => field.name)).size !==
      fields.value.length + result.length
    )
      throw new Error(t('字段名称重复'))
    fields.value.push(...result)
    pasted.value = ''
  } catch (error) {
    ElMessage.error(error instanceof Error ? t(error.message) : t('解析失败'))
  } finally {
    parsing.value = false
    emit('parsing', false)
  }
}
</script>
<template>
  <div class="schema-editor" :inert="parsing">
    <el-input
      v-model="pasted"
      type="textarea"
      :rows="3"
      :placeholder="t('粘贴字段表格：字段名称、字段类型、字段描述、是否为空、默认值')"
    />
    <div class="generator-actions">
      <el-button type="success" @click="parse"
        ><AppIcon name="upload" :size="16" />{{ t('解析并追加字段') }}</el-button
      ><el-button class="action-create" type="primary" @click="add"
        ><AppIcon name="plus" :size="16" />{{ t('添加字段') }}</el-button
      ><el-button class="action-export" type="info" @click="downloadTemplate"
        ><AppIcon name="download" :size="16" />{{ t('下载字段模板') }}</el-button
      >
      <span>{{ t('公共字段和主表关联字段自动生成，无需手工添加') }}</span>
      <span>{{ t('非空且无默认值时，新增和编辑必须勾选') }}</span>
    </div>
    <div class="schema-scroll">
      <table v-resizable-columns="'schema-fields-v2'" class="schema-table">
        <thead>
          <tr>
            <th><span class="required-mark">*</span> {{ t('字段名称') }}</th>
            <th><span class="required-mark">*</span> {{ t('存储类型') }}</th>
            <th><span class="required-mark">*</span> {{ t('中文描述') }}</th>
            <th>{{ t('英文名称') }}</th>
            <th>{{ t('可空') }}</th>
            <th>{{ t('主键') }}</th>
            <th>{{ t('默认值') }}</th>
            <th>{{ t('编码来源') }}</th>
            <th>{{ t('查询') }}</th>
            <th>{{ t('查询类型') }}</th>
            <th>{{ t('新增') }}</th>
            <th>{{ t('编辑') }}</th>
            <th>{{ t('操作') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr class="schema-public-row">
            <td>id</td>
            <td>BIGINT</td>
            <td>{{ t('主键') }}</td>
            <td>ID</td>
            <td><el-checkbox :model-value="false" disabled /></td>
            <td><el-checkbox :model-value="true" disabled /></td>
            <td>{{ t('雪花 ID') }}</td>
            <td>—</td>
            <td colspan="5">{{ t('框架自动维护') }}</td>
          </tr>
          <tr v-for="(field, index) in fields" :key="index">
            <td>
              <el-input
                v-model="field.name"
                :aria-label="t('字段名称')"
                aria-required="true"
              />
            </td>
            <td>
              <el-select v-model="field.type" @change="changeType(field)">
                <el-option :label="t('文本 NAME')" value="NAME" /><el-option
                  :label="t('日期 DATE')"
                  value="DATE"
                /><el-option :label="t('整数 INT')" value="INT" /><el-option
                  :label="t('小数 DECIMAL')"
                  value="DECIMAL"
                /><el-option :label="t('布尔 BOOL')" value="BOOL" />
              </el-select>
            </td>
            <td>
              <el-input
                v-model="field.description"
                :aria-label="t('中文描述')"
                aria-required="true"
              />
            </td>
            <td><el-input v-model="field.englishName" /></td>
            <td>
              <span v-if="!field.nullable" class="required-mark" :aria-label="t('必填')">*</span>
              <el-checkbox v-model="field.nullable" :aria-label="t('允许为空')" />
            </td>
            <td><el-checkbox :model-value="false" disabled :aria-label="t('主键固定为 id')" /></td>

            <td>
              <el-checkbox
                :model-value="field.defaultValue !== null"
                :aria-label="t('设置默认值')"
                @change="field.defaultValue = $event ? '' : null"
              />
              <el-input
                v-if="field.defaultValue !== null"
                v-model="field.defaultValue"
                :placeholder="t('填写常量，不填写 SQL 表达式')"
              />
            </td>
            <td>
              <el-select
                v-model="field.referenceResource"
                :disabled="field.type !== 'NAME'"
                clearable
                filterable
                :placeholder="t('无关联')"
                ><el-option
                  v-for="item in modules.filter(
                    (item) =>
                      ['users', 'roles', 'menus', 'organizations', 'positions'].includes(
                        item.resource,
                      ) || item.generated,
                  )"
                  :key="item.resource"
                  :label="t(item.title)"
                  :value="item.resource"
              /></el-select>
            </td>
            <td><el-checkbox v-model="field.query" :aria-label="t('作为查询条件')" /></td>
            <td>
              <el-select v-model="field.queryType"
                ><el-option :label="t(queryType[field.type])" :value="queryType[field.type]!"
              /></el-select>
            </td>
            <td>
              <el-checkbox v-model="field.create" :disabled="mustInput(field)" :aria-label="t('新增可填写')" />
            </td>
            <td>
              <el-checkbox v-model="field.edit" :disabled="mustInput(field)" :aria-label="t('编辑可填写')" />
            </td>
            <td>
              <el-button class="action-delete" link type="danger" @click="fields.splice(index, 1)"
                ><AppIcon name="delete" :size="16" />{{ t('移除字段') }}</el-button
              >
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
