<!-- 菜单层级 页面与按钮维护页面 -->
<script setup lang="ts">
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import AppIcon from '@/components/common/ui/AppIcon.vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'menus',
  title: '菜单维护',
  description: '维护导航结构、页面路径与按钮入口',
  queryFields: [{ key: 'name' }, { key: 'kind' }, { key: 'enabled' }],
  group: '系统管理',
  fields: [
    ...identity('菜单'),
    { key: 'parentId', label: '上级菜单', type: 'reference', reference: 'menus', default: null },
    {
      key: 'kind',
      label: '菜单类型',
      type: 'select',
      choices: [
        { label: '目录', value: 'directory' },
        { label: '菜单', value: 'menu' },
        { label: '按钮', value: 'button' },
      ],
      default: 'menu',
    },
    { key: 'path', label: '页面路径', maxLength: 300, hint: '例如 /system/users' },
    { key: 'component', label: '页面组件', maxLength: 300 },
    {
      key: 'permissionCode',
      label: '权限编码',
      maxLength: 100,
      hint: '例如 users:read，按钮须填写对应接口动作编码',
    },
    { key: 'sort', label: '排序', type: 'number', default: 0 },
    enabled,
  ],
  columns: [
    { key: 'name', label: '菜单名称' },
    { key: 'code', label: '菜单编码' },
    { key: 'path', label: '页面路径' },
    { key: 'kind', label: '类型', format: 'kind' },
    { key: 'sort', label: '排序', width: 80 },
    ...commonColumns,
  ],
} satisfies Module

import { computed, nextTick, ref, onBeforeUnmount } from 'vue'
import { ElTreeV2, ElButton } from 'element-plus'
import { h } from 'vue'
import { adminApi, type Row } from '@/api/admin'
import { useAuthStore } from '@/stores/auth'
import { buildTree } from '@/components/common/tree'
import { t } from '@/i18n'
import WidthHandle from '@/components/common/ui/WidthHandle.vue'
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
function expandNode(row: Row) {
  expandedNodes.value.add(row.id)
}
function collapseNode(row: Row) {
  expandedNodes.value.delete(row.id)
}
function selectNode(row: Row | null) {
  selectedNode.value = row
  state.page.value = 1
  void state.load()
}
async function loadTree() {
  const version = ++treeVersion
  const response = await adminApi.page('menus', { page: 1, pageSize: auth.settings!.maxTreeNodes })
  if (version !== treeVersion) return
  if (response.total > auth.settings!.maxTreeNodes)
    throw new Error(t('菜单树超过配置上限，请提高 Framework:MaxTreeNodes'))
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

function createChild(row: Row) {
  state.defaults.value = { parentId: row.id, organizationId: row.organizationId }
  state.editRecord.value = null
  state.editVisible.value = true
}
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

const requests = {
  page: (query: Parameters<typeof adminApi.page>[1], signal?: AbortSignal) =>
    adminApi.page(module.resource, query, signal),
  fields: () => adminApi.fields(module.resource),
  get: (id: string) => adminApi.get(module.resource, id),
  remove: (id: string) => adminApi.remove(module.resource, id),
  save: (record: import('@/api/admin').Row | null, body: Record<string, unknown>) =>
    record
      ? adminApi.update(module.resource, record.id, body)
      : adminApi.create(module.resource, body),
  export: (filters: import('@/api/admin').FieldFilter[]) =>
    adminApi.export(module.resource, module.title, filters),
}

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,
  requests,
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
          storage-key="frame.menu.tree.width"
          :initial="230"
          :minimum="180"
          :maximum="600"
          label="拖动调整菜单层级宽度"
          @change="treeWidth = $event"
        />
        <div class="tree-panel-heading">
          {{ t('菜单层级')
          }}<el-button type="primary" link @click="selectNode(null)">{{ t('根节点') }}</el-button>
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
      ><el-button
        v-if="selectedNode && scope.can('create')"
        type="primary"
        plain
        @click="createSibling"
        >{{ t('添加同级') }}</el-button
      ></template
    ><template #context
      ><div class="table-toolbar">
        {{ t('{0} / 下级菜单', [selectedNode?.name || t('根节点')]) }}
      </div></template
    ></ResourceList
  >
</template>
