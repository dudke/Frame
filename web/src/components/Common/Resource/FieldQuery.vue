<!-- 通用字段选择、匹配方式及查询条件输入。 -->
<script setup lang="ts">
// 常用查询位置可切换业务字段 匹配方式按字段类型提供 服务端继续校验白名单
import { computed, ref, watch } from 'vue'
import { t } from '@/i18n'
import type { FieldDefinition, FieldFilter } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import { selectableQueryFields } from '@/components/Common/Resource/resource'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
const props = defineProps<{
  defaultCount?: number
  openDateRange?: boolean
  fields: FieldDefinition[]
  availableFields?: FieldDefinition[]
  preferenceKey?: string
  initialFilters?: FieldFilter[]
  refreshKey?: string
  consumer?: string
  action?: 'read' | 'create' | 'update' | 'move'
}>()
const emit = defineEmits<{ search: [filters: FieldFilter[]]; reset: [] }>()
const auth = useAuthStore()
type Value = string | string[] | Date[] | null
interface Condition {
  key: string
  operator: string
  value: Value
}
const conditions = ref<Condition[]>([])
const switchable = computed(() => props.availableFields !== undefined)
const available = computed(() =>
  switchable.value
    ? selectableQueryFields(props.availableFields || [])
    : props.fields.filter((field) => field.searchable),
)
const defaults = computed(() => {
  const keys = new Set(available.value.map((field) => field.key))
  const configured = props.fields.filter(
    (field, index, list) =>
      keys.has(field.key) && list.findIndex((item) => item.key === field.key) === index,
  )
  const ordered = [...configured, ...available.value.filter(field => !configured.some(item => item.key === field.key))]
  return ordered.slice(0, props.defaultCount || 3)
})
// 查找当前查询字段的配置
function fieldFor(key: string) {
  return available.value.find((field) => field.key === key)
}
// 根据字段类型选择默认匹配方式
function defaultOperator(field?: FieldDefinition) {
  if (field?.dorp || field?.choices) return 'eq'
  return field?.type === 'text' ? 'contains' : field?.type === 'date' ? 'range' : 'eq'
}
// 恢复查询字段偏好并保留有效条件
function restore(useSaved = true) {
  let saved: unknown = null
  if (useSaved && props.preferenceKey) {
    try {
      saved = JSON.parse(localStorage.getItem(props.preferenceKey) || 'null')
    } catch {
      /* 存储不可用时使用默认字段 */
    }
  }
  const used = new Set<string>()
  const slots = Array.isArray(saved) && saved.length > defaults.value.length
    ? [...defaults.value, ...saved.slice(defaults.value.length).map(key => fieldFor(String(key))).filter((field): field is FieldDefinition => !!field)]
    : defaults.value
  conditions.value = slots.slice(0, available.value.length).map((fallback, index) => {
    const preferred =
      Array.isArray(saved) && typeof saved[index] === 'string' ? fieldFor(saved[index]) : undefined
    const field =
      preferred && !used.has(preferred.key)
        ? preferred
        : [fieldFor(fallback.key)!, ...available.value].find((item) => !used.has(item.key))!
    used.add(field.key)
    return initialCondition(field)
  })
  // 外部快捷筛选必须在查询栏可见 不因用户字段偏好而隐藏生效条件
  for(const filter of props.initialFilters||[]){
    const field=fieldFor(filter.field)
    if(field&&!conditions.value.some(item=>item.key===field.key))conditions.value.push(initialCondition(field))
  }
}
// 将已提交条件还原为公共查询组件的输入值
function initialCondition(field:FieldDefinition):Condition{
  const filter=props.initialFilters?.find(item=>item.field===field.key)
  let value:Value=null
  if(filter?.operator==='range'&&filter.values.length===2){
    const end=new Date(filter.values[1]!);end.setDate(end.getDate()-1)
    value=[new Date(filter.values[0]!),end]
  }else if(filter && props.openDateRange && field.type==='date' && filter.values[0]){
    const day = new Date(filter.values[0])
    if(filter.operator==='lt') day.setDate(day.getDate()-1)
    if(Number.isFinite(day.getTime())) value=[day]
  }else if(filter)value=filter.operator==='in'?[...filter.values]:filter.values[0]||null
  return {key:field.key,operator:field.dorp||field.choices?'eq':filter?.operator||defaultOperator(field),value}
}
// 比较字段签名 避免虚拟表头重新创建相同属性时清空输入
watch(
  () =>
    JSON.stringify([
      props.fields.map((field) => [field.key, field.type, field.dorp, field.choices]),
      available.value.map((field) => [field.key, field.type, field.dorp, field.choices]),
      props.preferenceKey,
      props.refreshKey,
      props.initialFilters || [],
    ]),
  () => restore(),
  { immediate: true },
)
// 保存当前查询字段的排列偏好
function remember() {
  if (!props.preferenceKey) return
  try {
    localStorage.setItem(
      props.preferenceKey,
      JSON.stringify(conditions.value.map((item) => item.key)),
    )
  } catch {
    /* 浏览器禁止存储时仍可正常查询 */
  }
}
// 追加尚未使用的查询字段并遵守数量限制
function addCondition() {
  if (conditions.value.length >= (auth.settings?.maxFilterCount || 100)) return
  const field = available.value.find(field => !conditions.value.some(item => item.key === field.key))
  if (field) { conditions.value.push({key:field.key,operator:defaultOperator(field),value:null}); remember() }
}
// 移除追加的查询条件并保存偏好
function removeCondition(index: number) { conditions.value.splice(index,1); remember() }
// 读取当前条件可用的选项
function options(index: number) {
  return available.value.filter(
    (field) => !conditions.value.some((item, other) => other !== index && item.key === field.key),
  )
}
// 切换查询字段并重置对应的值
function changeField(index: number, key: string) {
  const field = fieldFor(key)
  if (!field || conditions.value.some((item, other) => other !== index && item.key === key)) return
  conditions.value[index] = { key, operator: defaultOperator(field), value: null }
  remember()
}
const textOperators = [
  { value: 'contains', label: '模糊查询', icon: 'search' },
  { value: 'eq', label: '精确查询', icon: 'equals' },
  { value: 'notContains', label: '不包含', icon: 'excludes' },
  { value: 'in', label: '多选', icon: 'multiple' },
]
// 按字段类型返回允许的匹配方式
function operatorChoices(item: Condition) {
  if (fieldFor(item.key)?.dorp || fieldFor(item.key)?.choices)
    return [{ value: 'eq', label: '精确查询', icon: 'equals' }]
  if(fieldFor(item.key)?.type==='number')return [
    {value:'eq',label:'精确查询',icon:'equals'},
    {value:'gte',label:'大于等于',icon:'greater-equal'},
    {value:'lte',label:'小于等于',icon:'less-equal'},
  ]
  if(fieldFor(item.key)?.type==='date' && props.openDateRange) return [
    {value:'range',label:'日期范围',icon:'calendar'},
    {value:'gte',label:'开始日期',icon:'greater-equal'},
    {value:'lt',label:'结束日期',icon:'less-equal'},
  ]
  return fieldFor(item.key)?.type === 'text'
    ? textOperators
    : fieldFor(item.key)?.type === 'date'
      ? [{ value: 'range', label: '日期范围', icon: 'calendar' }]
      : [{ value: 'eq', label: '精确查询', icon: 'equals' }]
}
// 取得当前生效的匹配方式
function activeOperator(item: Condition) {
  return (
    operatorChoices(item).find((option) => option.value === item.operator) ||
    operatorChoices(item)[0]!
  )
}
// 切换匹配方式并清理不兼容的输入
function changeOperator(item: Condition, operator: string) {
  if (!operatorChoices(item).some((option) => option.value === operator)) return
  if (fieldFor(item.key)?.type === 'date' || (item.operator === 'in') !== (operator === 'in')) item.value = null
  item.operator = operator
}
// 计算常用日期范围的起止边界
function range(period: string): [Date, Date] {
  const now = new Date(),
    start = new Date(now.getFullYear(), now.getMonth(), now.getDate())
  const end = new Date(start)
  end.setDate(end.getDate() + 1)
  if (period === 'year') start.setMonth(0, 1)
  if (period === 'quarter') start.setMonth(Math.floor(now.getMonth() / 3) * 3, 1)
  if (period === 'month') start.setDate(1)
  if (period === 'week') start.setDate(start.getDate() - ((start.getDay() + 6) % 7))
  if (period === 'three') start.setDate(start.getDate() - 2)
  return [start, end]
}
const shortcuts = computed(() =>
  [
    ['本年', 'year'],
    ['本季度', 'quarter'],
    ['本月', 'month'],
    ['本周', 'week'],
    ['近三天', 'three'],
    ['当天', 'today'],
  ].map(([text, key]) => ({
    text: t(text),
    value: () => {
      const [start, end] = range(key!)
      end.setMilliseconds(-1)
      return [start, end]
    },
  })),
)
// 应用查询条件并加载匹配数据
function search() {
  const filters: FieldFilter[] = []
  for (const item of conditions.value) {
    const field = fieldFor(item.key),
      value = item.value
    if (!field || value == null || value === '' || (Array.isArray(value) && !value.length)) continue
    if (field.type === 'date') {
      const dates = value as Date[]
      if (props.openDateRange && (item.operator === 'gte' || item.operator === 'lt')) {
        if (!dates[0] || !Number.isFinite(dates[0].getTime())) continue
        const day = new Date(dates[0])
        day.setHours(0, 0, 0, 0)
        if (item.operator === 'lt') day.setDate(day.getDate() + 1)
        filters.push({ field: item.key, operator: item.operator, values: [day.toISOString()] })
        continue
      }
      if (dates.length !== 2 || dates.some((date) => !Number.isFinite(date.getTime()))) continue
      // 本地日期转换为左闭右开的 UTC 区间 列表和导出复用同一条件
      const start = new Date(dates[0]!),
        end = new Date(dates[1]!)
      start.setHours(0, 0, 0, 0)
      end.setHours(0, 0, 0, 0)
      end.setDate(end.getDate() + 1)
      filters.push({
        field: item.key,
        operator: 'range',
        values: [start.toISOString(), end.toISOString()],
      })
    } else
      filters.push({
        field: item.key,
        operator: item.operator,
        values: (Array.isArray(value) ? value : [value]).map(String),
      })
  }
  emit('search', filters)
}
// 清空筛选状态并重新加载数据
function reset() {
  emit('reset')
  for (const item of conditions.value) {
    item.value = null
    item.operator = defaultOperator(fieldFor(item.key))
  }
  emit('search', [])
}
</script>
<template>
  <form class="field-query" @submit.prevent="search">
    <div class="query-grid">
      <slot name="conditions" />
      <div v-for="(item, index) in conditions" :key="index" class="query-field">
        <el-select
          v-if="switchable"
          :model-value="item.key"
          filterable
          class="query-field-picker"
          :aria-label="t('查询字段 {0}', [index + 1])"
          @update:model-value="changeField(index, $event)"
        >
          <el-option
            v-for="field in options(index)"
            :key="field.key"
            :value="field.key"
            :label="t(field.label)"
          />
        </el-select>
        <span v-else class="query-field-label">{{ t(fieldFor(item.key)?.label) }}</span>
        <div class="query-value-row">
          <el-dropdown
            v-if="operatorChoices(item).length > 1"
            trigger="click"
            @command="changeOperator(item, $event)"
          >
            <button
              type="button"
              class="query-operator-trigger"
              :title="t(activeOperator(item).label)"
              :aria-label="t('匹配方式：{0}', [t(activeOperator(item).label)])"
            >
              <AppIcon :name="activeOperator(item).icon" :size="17" /><AppIcon
                name="chevron"
                :size="10"
              />
            </button>
            <template #dropdown
              ><el-dropdown-menu>
                <el-dropdown-item
                  v-for="operator in operatorChoices(item)"
                  :key="operator.value"
                  :command="operator.value"
                >
                  <span class="query-operator-option"
                    ><AppIcon :name="operator.icon" :size="16" />{{ t(operator.label) }}
                    <AppIcon v-if="item.operator === operator.value" name="check" :size="14" />
                  </span>
                </el-dropdown-item> </el-dropdown-menu
            ></template>
          </el-dropdown>
          <span
            v-else-if="!fieldFor(item.key)?.choices && fieldFor(item.key)?.type !== 'boolean'"
            class="query-operator-trigger fixed"
            :title="t(activeOperator(item).label)"
            :aria-label="t(activeOperator(item).label)"
          >
            <AppIcon :name="activeOperator(item).icon" :size="17" />
          </span>
          <DorpSelect
            v-if="fieldFor(item.key)?.dorp"
            :key="item.key"
            v-model="item.value as string | null"
            :resource="fieldFor(item.key)!.dorp!"
            :consumer="consumer"
            :action="action"
          />
          <el-select
            v-else-if="fieldFor(item.key)?.choices"
            v-model="item.value as string"
            clearable
            :placeholder="t('全部')"
          >
            <el-option
              v-for="choice in fieldFor(item.key)?.choices"
              :key="choice.value"
              :value="choice.value"
              :label="t(choice.label)"
            />
          </el-select>
          <el-date-picker
            v-else-if="fieldFor(item.key)?.type === 'date' && item.operator === 'range'"
            v-model="item.value as Date[]"
            type="daterange"
            :shortcuts="shortcuts"
            :start-placeholder="t('开始日期')"
            :end-placeholder="t('结束日期')"
          />
          <el-date-picker
            v-else-if="fieldFor(item.key)?.type === 'date'"
            :model-value="(item.value as Date[] | null)?.[0] ?? null"
            type="date"
            :placeholder="t(activeOperator(item).label)"
            @update:model-value="item.value = $event instanceof Date ? [$event] : null"
          />
          <el-select
            v-else-if="fieldFor(item.key)?.type === 'boolean'"
            v-model="item.value as string"
            clearable
            :placeholder="t('全部')"
          >
            <el-option :label="t('是')" value="true" /><el-option :label="t('否')" value="false" />
          </el-select>
          <el-select
            v-else-if="item.operator === 'in'"
            v-model="item.value as string[]"
            multiple
            filterable
            allow-create
            default-first-option
            clearable
            collapse-tags
            :multiple-limit="auth.settings?.maxFilterValues"
            :placeholder="t('输入值后回车，可多选')"
          />
          <el-input
            v-else
            v-model="item.value as string"
            :maxlength="auth.settings?.maxFilterLength"
            clearable
            :placeholder="t(fieldFor(item.key)?.label)"
          />
        </div>
        <el-button class="action-create" v-if="index === conditions.length - 1 && conditions.length < Math.min(available.length,auth.settings?.maxFilterCount || 100)" circle :title="t('添加查询条件')" :aria-label="t('添加查询条件')" @click="addCondition"><AppIcon name="plus" :size="16" /></el-button>
        <el-button v-if="index >= (defaultCount || 3)" text circle :title="t('移除查询条件')" :aria-label="t('移除查询条件')" @click="removeCondition(index)"><AppIcon name="close" :size="16" /></el-button>
      </div>
    </div>
    <div class="query-actions">

      <el-button class="action-query" type="primary" native-type="submit"
        ><AppIcon name="search" :size="16" />{{ t('查询') }}</el-button
      >
      <slot name="after-query" />
      <el-button class="action-reset" @click="reset"><AppIcon name="reset" :size="16" />{{ t('重置') }}</el-button>
      <slot name="actions" />
    </div>
  </form>
</template>
