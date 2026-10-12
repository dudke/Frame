<!-- 平台组织目录与独立数据库管理页面 仅平台管理员可访问 -->
<script setup lang="ts">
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

import { adminApi } from '@/api/admin'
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
  can: (action) => action !== 'delete' && auth.can(module.resource + ':' + action),
  requests,
  referenceNames,
})
</script>
<template><ResourceList :state="state"></ResourceList></template>
