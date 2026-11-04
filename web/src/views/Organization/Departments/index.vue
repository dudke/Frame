<!-- 页面路由 /organization/departments
后端目录 api/Domains/Organization/Departments
数据表 sys_department auth_organization_member
实体 Department OrganizationMember
DTO DepartmentDto
-->
<!-- 部门层级 页面与按钮维护页面 -->
<script setup lang="ts">
import { referenceNames as resolveReferenceNames } from '@/components/Common/Resource/reference-names'
import { useManagementScope } from '@/components/Common/Resource/useManagementScope'
import type { Module } from '@/components/Common/Resource/resource'
import { identity, enabled, commonColumns } from '@/components/Common/Resource/resource'

import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
const module = {
  resource: 'departments',
  title: '部门维护',
  description: '维护组织内部部门层级与账号归属',
  group: '组织管理',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  fields: [
    ...identity('部门'),
    {
      key: 'parentId',
      label: '上级部门',
      type: 'reference',
      reference: 'departments',
      default: null,
    },
    { key: 'sort', label: '排序', type: 'number', default: 0 },
    enabled,
  ],
  columns: [
    { key: 'name', label: '部门名称' },
    { key: 'code', label: '部门编码' },
    { key: 'parentId', label: '上级部门', format: 'department' },
    { key: 'sort', label: '排序' },
    ...commonColumns,
  ],
} satisfies Module

import { computed, nextTick, ref, onBeforeUnmount } from 'vue'
import { ElTreeV2, ElButton } from 'element-plus'
import { h } from 'vue'
import { adminApi, type Row } from '@/api/Common/admin'
import { useAuthStore } from '@/stores/auth'
import { buildTree } from '@/components/Common/tree'
import { t } from '@/i18n'
import WidthHandle from '@/components/Common/Ui/WidthHandle.vue'
const auth = useAuthStore()
const treeWidth = ref(230)
const menuRows = ref<Row[]>([])
const treeNodes = computed(() => buildTree(menuRows.value))
const selectedNode = ref<Row | null>(null)
const menuTree = ref<InstanceType<typeof ElTreeV2>>()
const expandedNodes = ref<Set<string>>(new Set())
let treeVersion = 0
onBeforeUnmount(() => {
  treeVersion++
})
// 记录当前树节点的展开状态
function expandNode(row: Row) {
  expandedNodes.value.add(row.id)
}
// 记录当前树节点的收起状态
function collapseNode(row: Row) {
  expandedNodes.value.delete(row.id)
}
// 切换树节点并刷新对应下级列表
function selectNode(row: Row | null) {
  selectedNode.value = row
  state.page.value = 1
  void state.load()
}
// 加载当前模块的树形目录
async function loadTree() {
  const version = ++treeVersion
  const response = await adminApi.page('departments', {
    page: 1,
    pageSize: auth.settings!.maxTreeNodes,
  })
  if (version !== treeVersion) return
  if (response.total > auth.settings!.maxTreeNodes)
    throw new Error(t('部门树超过配置上限，请提高 Framework:MaxTreeNodes'))
  // 数据替换后恢复选中节点及展开路径 选中节点删除时回退最近有效上级
  const previous = new Map(menuRows.value.map((row) => [row.id, row]))
  const available = new Map(response.items.map((row) => [row.id, row]))
  let selected = selectedNode.value
  const visited = new Set<string>()
  while (selected && !available.has(selected.id) && !visited.has(selected.id)) {
    visited.add(selected.id)
    selected = previous.get(String(selected.parentId || '')) || null
  }
  selectedNode.value = selected ? available.get(selected.id) || null : null
  expandedNodes.value = new Set([...expandedNodes.value].filter((id) => available.has(id)))
  let ancestor = selectedNode.value
  visited.clear()
  while (ancestor?.parentId && !visited.has(ancestor.id)) {
    visited.add(ancestor.id)
    expandedNodes.value.add(String(ancestor.parentId))
    ancestor = available.get(String(ancestor.parentId)) || null
  }
  menuRows.value = response.items
  await nextTick()
  if (version !== treeVersion) return
  menuTree.value?.setExpandedKeys([...expandedNodes.value])
  if (selectedNode.value) menuTree.value?.setCurrentKey(selectedNode.value.id)
}

// 以当前节点为上级初始化新增记录
function createChild(row: Row) {
  state.defaults.value = { parentId: row.id, organizationId: row.organizationId }
  state.editRecord.value = null
  state.editVisible.value = true
}
// 按当前节点的上级初始化同级记录
function createSibling() {
  state.defaults.value = {
    parentId: selectedNode.value?.parentId || null,
    organizationId: selectedNode.value?.organizationId || auth.profile?.organizationId,
  }
  state.editRecord.value = null
  state.editVisible.value = true
}

const scope = useManagementScope(module.resource, false, async () => {
  selectedNode.value = null
  treeVersion++
  expandedNodes.value = new Set()
  menuRows.value = []
  await state.reset()
})

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  referenceNames: (rows) =>
    resolveReferenceNames(
      rows,
      [{ resource: 'departments', key: 'parentId' }],
      scope.canPermission,
    ),
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,

  beforeReload: loadTree,
  defaults: () => ({
    parentId: selectedNode.value?.id || null,
    organizationId: selectedNode.value?.organizationId || auth.profile?.organizationId,
  }),
  filters: () => [
    {
      field: 'parentId',
      operator: selectedNode.value ? 'eq' : 'isNull',
      values: selectedNode.value ? [selectedNode.value.id] : [],
    },
  ],
  actionWidth: 90,
  actions: (row) =>
    row.kind !== 'button' && scope.can('create')
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'primary',
              disabled: !!state.busy.value,
              onClick: () => createChild(row),
            },
            () => [h(AppIcon, { name: 'plus', size: 15 }), t('添加子级')],
          ),
        ]
      : [],
})
</script>
<template>
  <ResourceList :scope="scope" :state="state" create-label="添加子级"
    ><template #aside
      ><aside class="menu-tree-panel content-card" :style="{ '--tree-width': `${treeWidth}px` }">
        <WidthHandle
          storage-key="frame.department.tree.width"
          :initial="230"
          :minimum="180"
          :maximum="600"
          label="拖动调整部门层级宽度"
          @change="treeWidth = $event"
        />
        <div class="tree-panel-heading">
          {{ t('部门层级')
          }}<el-button type="primary" link @click="selectNode(null)"><AppIcon name="arrow" :size="16" />{{ t('根节点') }}</el-button>
        </div>
        <el-tree-v2
          ref="menuTree"
          :data="treeNodes"
          :props="{ value: 'id', label: 'label', children: 'children' }"
          :height="520"
          highlight-current
          :current-node-key="selectedNode?.id"
          @node-click="selectNode($event as Row)"
          @node-expand="expandNode($event as Row)"
          @node-collapse="collapseNode($event as Row)"
        />
      </aside> </template
    ><template #after-query
      ><el-button class="action-create"
        v-if="selectedNode && scope.can('create')"
        type="success"
        plain
        @click="createSibling"
        ><AppIcon name="plus" :size="16" />{{ t('添加同级') }}</el-button
      ></template
    ><template #context
      ><div class="table-toolbar">
        {{ t('{0} / 下级部门', [selectedNode?.name || t('根节点')]) }}
      </div></template
    ></ResourceList
  >
</template>
