<!-- 页面路由 /organization/positions
后端目录 api/Domains/Organization/Positions
数据表 org_position auth_organization_member
实体 Position OrganizationMember
DTO PositionDto
-->
<!-- 岗位字典管理页面 -->
<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()
import { useManagementScope } from '@/components/Common/Resource/useManagementScope'
import type { Module } from '@/components/Common/Resource/resource'
import { identity, enabled, commonColumns } from '@/components/Common/Resource/resource'

import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
const module = {
  resource: 'positions',
  title: '岗位维护',
  description: '维护岗位字典与人员任职信息',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  group: '组织管理',
  fields: [...identity('岗位'), enabled],
  columns: [
    { key: 'name', label: '岗位名称' },
    { key: 'code', label: '岗位编码' },
    ...commonColumns,
  ],
} satisfies Module

const scope = useManagementScope(module.resource, false, async () => {
  await state.reset()
})

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,

})
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
