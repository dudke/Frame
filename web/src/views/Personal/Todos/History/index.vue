<script setup lang="ts">
import { h, ref } from 'vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

import { historyApi } from '@/api/Personal/Todos/History'
const module: Module = {
  resource: 'todos-history',
  title: '完成记录',
  description: '',
  group: '个人空间',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'title' }, { key: 'action' }, { key: 'createdAt' }],
  columns: [
    { key: 'title', label: '标题', width: 260 },
    { key: 'action', label: '操作', width: 120 },
    { key: 'listName', label: '所属清单', width: 150 },
    { key: 'priority', label: '优先级', width: 100 },
    { key: 'createdAt', label: '操作时间', format: 'date', width: 190 },
    { key: 'completedAt', label: '完成时间', format: 'date', width: 190 },
    { key: 'notes', label: '备注', width: 260 },
  ],
}
const requests = accountRequests('/personal/todos/history')
const state = useResourceList(module, {
  organizationScope: false,
  detailFromServer: true,
  maxPageSize: 100,
  requests: {
    ...requests,
    fields: async () =>
      (await requests.fields()).map((f) => ({
        ...f,
        choices:
          f.key === 'action'
            ? [
                { label: t('完成'), value: 'complete' },
                { label: t('重新打开'), value: 'reopen' },
              ]
            : f.choices,
      })),
    get: async (id) => {
      const d = await historyApi.detail(id)
      return {
        ...d.history,
        children: d.children.map((x) => (x.completed ? '✓ ' : '○ ') + x.title).join('\n'),
      } as unknown as Row
    },
  },
  format: (value, col) =>
    col.key === 'action'
      ? t(value === 'complete' ? '完成' : '重新打开')
      : col.key === 'priority'
        ? t(['普通', '低', '中', '高'][Number(value)] || '普通')
        : undefined,
})
</script>
<template>
  <ResourceList :state="state"
    ><template #detail-header="{ record }"
      ><div v-if="record?.children" class="children">{{ record.children }}</div></template
    ></ResourceList
  >
</template>
<style scoped>
.children {
  white-space: pre-wrap;
  line-height: 1.8;
  margin-bottom: 16px;
}
</style>
