<!-- 页面路由 /platform/organizations
后端目录 api/Domains/platform/organizations
数据表 org_organization
实体 Organization
DTO OrganizationDto CatalogDatabaseDto
-->
<!-- 平台组织目录与独立数据库管理页面 仅平台管理员可访问 -->
<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { request } from '@/api/common/client'
import { t } from '@/i18n'
import type { Module } from '@/components/common/resource/resource'
import { identity, enabled, commonColumns } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'organizations',
  importable: false,
  title: '组织维护',
  description: '维护组织层级与数据归属',
  queryFields: [{ key: 'name' }, { key: 'code' }, { key: 'enabled' }],
  group: '平台管理',
  adminOnly: true,
  fields: [
    ...identity('组织').map((field) =>
      field.key === 'code'
        ? {
            ...field,
            immutable: true,
            maxLength: 32,
            hint: '2–32 位小写字母数字或下划线，决定数据库名，创建后不可更改',
          }
        : field,
    ),
    {
      key: 'parentId',
      label: '上级组织',
      type: 'reference',
      reference: 'organizations',
      default: null,
    },
    enabled,
  ],
  columns: [
    { key: 'name', label: '组织名称' },
    { key: 'code', label: '组织编码' },
    { key: 'databaseName', label: '数据库' },
    { key: 'databaseSizeBytes', label: '数据库占用大小', format: 'bytes' },
    { key: 'tableCount', label: '表数量' },
    { key: 'parentId', label: '上级组织', format: 'organization' },
    ...commonColumns,
  ],
} satisfies Module

import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore()

import { adminApi } from '@/api/common/admin'
// 读取引用记录名称用于列表回显
async function referenceNames() {
  const names: Record<string, string> = {}
  for (const resource of ['organizations', 'positions']) {
    if (!auth.can(resource + ':read')) continue
    try {
      const response = await adminApi.page(resource, {
        page: 1,
        pageSize: Math.min(1000, auth.settings!.maxPageSize),
      })
      for (const row of response.items) names[row.id] = String(row.name || row.id)
    } catch {
      /* 保留原始值 */
    }
  }
  return names
}

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  can: (action) => action !== 'delete' && auth.can(module.resource + ':' + action),

  referenceNames,
})
const catalog=ref<{databaseName:string;databaseSizeBytes:string|null;tableCount:number|null}>()
const catalogError=ref('')
// 读取主库只读统计并保留独立错误提示
async function loadCatalog(){try{catalog.value=await request('/organizations/catalog');catalogError.value=''}catch(cause){catalogError.value=cause instanceof Error?cause.message:t('数据读取失败')}}
onMounted(loadCatalog)
</script>
<template><ResourceList :state="state"><template #context><el-alert v-if="catalogError" :title="catalogError" type="error" :closable="false" /><div v-if="catalog" class="catalog-record"><el-tag>{{t('主库')}}</el-tag><strong>{{catalog.databaseName}}</strong><span>{{t('数据库占用大小')}} {{catalog.databaseSizeBytes===null?'—':(Number(catalog.databaseSizeBytes)/1048576).toFixed(2)+' MB'}}</span><span>{{t('表数量')}} {{catalog.tableCount??'—'}}</span><small>{{t('只读')}}</small></div></template></ResourceList></template>
<style scoped>.catalog-record{display:flex;align-items:center;gap:18px;flex-wrap:wrap;padding:14px 18px;background:var(--el-fill-color-light);border-bottom:1px solid var(--el-border-color-lighter);font-size:12px}.catalog-record strong{font-weight:500}.catalog-record span,.catalog-record small{color:var(--el-text-color-secondary)}.catalog-record small{margin-left:auto}</style>
