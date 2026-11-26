<!-- 授权树选择、独立勾选和回显；请求由业务页面传入。 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'

// 分配菜单按层级选择 父节点与子节点独立授权 回显不会意外勾选未授权按钮
import { nextTick, ref, watch } from 'vue'
import { ElMessage, ElTreeV2 } from 'element-plus'
import { type Row } from '@/api/Common/admin'
import type { Assignment, Module } from '@/components/Common/Resource/resource'
import { useAuthStore } from '@/stores/auth'
import { buildTree, type TreeRow } from '@/components/Common/tree'
const props = defineProps<{
  module: Module
  record: Row | null
  assignment: Assignment | null
  loadOptions: () => Promise<Row[]>
  loadRelations: () => Promise<string[]>
  saveRelations: (ids: string[]) => Promise<unknown>
}>()
const visible = defineModel<boolean>({ default: false })
const emit = defineEmits<{ saved: [] }>()
const auth = useAuthStore()
const tree = ref<InstanceType<typeof ElTreeV2>>()
const options = ref<ReturnType<typeof buildTree>>([])
const keyword = ref(''),
  error = ref('')
const busy = ref(false),
  saving = ref(false),
  ready = ref(false)
let version = 0
watch(visible, async (value) => {
  const current = ++version
  if (!value || !props.record || !props.assignment) return
  busy.value = true
  ready.value = false
  error.value = ''
  keyword.value = ''
  try {
    const [rows, ids] = await Promise.all([props.loadOptions(), props.loadRelations()])
    if (current !== version) return
    options.value = buildTree(rows)
    await nextTick()
    if (current !== version) return
    tree.value?.setCheckedKeys(ids)
    tree.value?.setExpandedKeys(props.module.resource === 'roles' && props.assignment.kind === 'menus' ? [] : rows.map(row => row.id))
    ready.value = true
  } catch (cause) {
    if (current === version) error.value = cause instanceof Error ? cause.message : t('加载失败')
  } finally {
    if (current === version) busy.value = false
  }
})
watch(keyword, (value) => tree.value?.filter(value))
// 按当前关键字筛选记录
function filter(value: string, node: Record<string, unknown>) {
  return (
    String(node.label).toLowerCase().includes(value.toLowerCase()) ||
    String(node.code).toLowerCase().includes(value.toLowerCase())
  )
}
// 切换当前页记录的全选状态
function selectAll(selected: boolean) {
  const collect = (rows: ReturnType<typeof buildTree>): string[] =>
    rows.flatMap((row) => [row.id, ...collect(row.children || [])])
  tree.value?.setCheckedKeys(selected ? collect(options.value) : [])
}
// 仅角色菜单分配在手动勾选时同步子级，回显已有授权不改变其内容。
function checkNode(data: unknown, state: { checkedKeys: (string | number)[] }) {
  if (props.module.resource !== 'roles' || props.assignment?.kind !== 'menus') return
  // 节点来自本组件传给树的 buildTree 结果；事件签名本身使用通用节点类型。
  const node = data as TreeRow
  const checked = new Set(state.checkedKeys.map(String))
  const selected = checked.has(node.id)
  const apply = (children: TreeRow[]) => children.forEach(child => {
    if (selected) checked.add(child.id); else checked.delete(child.id)
    apply(child.children || [])
  })
  apply(node.children || [])
  tree.value?.setCheckedKeys([...checked])
}
// 提交当前编辑内容并处理保存结果
async function save() {
  if (!props.record || !props.assignment) return
  const ids = (tree.value?.getCheckedKeys() || []).map(String)
  if (ids.length > (auth.settings?.maxTreeNodes || 0)) {
    error.value = t('选择数量超过配置上限')
    return
  }
  saving.value = true
  try {
    await props.saveRelations(ids)
    ElMessage.success(t('已保存'))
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
    :title="
      t(t('{0} · {1}', [t(assignment?.label || '分配'), record?.name || record?.displayName || '']))
    "
    width="650px"
    :show-close="!saving"
    :close-on-click-modal="false"
    :close-on-press-escape="!saving"
    destroy-on-close
  >
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
    <div class="assignment-toolbar">
      <el-input v-model="keyword" :placeholder="t('筛选名称或编码')" clearable /><el-button
        type="primary"
        :disabled="!ready || saving"
        @click="selectAll(true)"
        ><AppIcon name="check" :size="16" />{{ t('全选') }}</el-button
      ><el-button :disabled="!ready || saving" @click="selectAll(false)"
        ><AppIcon name="close" :size="16" />{{ t('清空') }}</el-button
      >
    </div>
    <div v-loading="busy" :inert="saving">
      <el-tree-v2
        ref="tree"
        :data="options"
        :props="{ value: 'id', label: 'label', children: 'children' }"
        :height="400"
        show-checkbox
        check-strictly
        @check="checkNode"
        :filter-method="filter"
      />
    </div>
    <slot name="hint" />
    <template #footer
      ><el-button class="action-close" :disabled="saving" @click="visible = false"
        ><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button
      ><el-button class="action-save" type="primary" :disabled="!ready" :loading="saving" @click="save"
        ><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button
      ></template
    >
  </el-dialog>
</template>
