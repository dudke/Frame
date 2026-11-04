<!-- 页面路由 /logs/exception-logs
后端目录 api/Domains/Logs/Exception-logs
数据表 log_exception
实体 ExceptionLog
-->
<!-- 异常日志查询和确认操作沿用统一列表与组织数据范围 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, h, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElButton, ElMessage } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { request } from '@/api/Common/client'
import type { Page, Row, FieldDefinition, FieldFilter } from '@/api/Common/admin'
import {
  organizationOptions,
  selectedOrganizationIds,
  rowOrganizations,
} from '@/api/Common/management-context'
import { t } from '@/i18n'
import type { Module } from '@/components/Common/Resource/resource'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import { formatLogValue } from '@/views/Logs/Shared/log-labels'
const auth = useAuthStore()
const route = useRoute()
const module = {
  resource: 'exception-logs',
  title: '异常日志',
  description: '确认表示已知晓异常 原日志和定位链路继续保留',
  group: '日志审计',
  readonly: true,
  fields: [],
  queryFields: [
    { key: 'confirmationState' },
    { key: 'userName' },
    { key: 'path' },
    { key: 'exceptionType' },
    { key: 'statusCode' },
    { key: 'createdAt' },
  ],
  columns: [
    { key: 'userName', label: '操作账号' },
    { key: 'isAcknowledged', label: '确认状态', width: 110 },
    { key: 'exceptionType', label: '异常类型', width: 220 },
    { key: 'summary', label: '异常说明', width: 270 },
    { key: 'httpMethod', label: '请求方法', width: 100 },
    { key: 'path', label: '请求路径', width: 220 },
    { key: 'statusCode', label: '状态码', width: 210 },
    { key: 'elapsedMilliseconds', label: '耗时', format: 'duration', width: 100 },
    { key: 'clientIp', label: '客户端地址', width: 160 },
    { key: 'createdAt', label: '发生时间', format: 'date', width: 190 },
    { key: 'acknowledgedAt', label: '确认时间', format: 'date', width: 190 },
  ],
} satisfies Module
// 使用记录原属组织确认 多组织列表不能把操作发往第一个组织
function organizationOf(row: Row) {
  return String(
    row.queryOrganizationId ||
      rowOrganizations.get(row.id) ||
      row.organizationId ||
      selectedOrganizationIds.value[0] ||
      auth.profile?.organizationId ||
      '',
  )
}
function canAcknowledge(row: Row) {
  if (auth.profile?.isAdministrator) return true
  const organization = organizationOptions.value.find((item) => item.id === organizationOf(row))
  return !!organization?.permissions.includes('exception-logs:acknowledge')
}
// 后端保留确认时间和确认人 已确认记录不再重复提交
async function acknowledge(row: Row) {
  if (row.acknowledgedAt || !canAcknowledge(row)) return
  await state.run('acknowledge:' + row.id, async () => {
    const confirmed = await request<Row>('/exception-logs/' + row.id + '/acknowledge', {
      method: 'POST',
      headers: { 'X-Organization-Id': organizationOf(row) },
    })
    Object.assign(row, confirmed)
    if (state.detailRecord.value?.id === row.id) Object.assign(state.detailRecord.value, confirmed)
    ElMessage.success(t('异常已确认'))
    await state.load()
  })
}
const shortcutFilters = (): FieldFilter[] =>
  route.query.status === 'pending' || route.query.status === 'confirmed'
    ? [{ field: 'confirmationState', operator: 'eq', values: [String(route.query.status)] }]
    : []
const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  initialFilters: shortcutFilters,
  queryPreferenceVersion: 'confirmation-v2',
  format: formatLogValue,
  actionWidth: 180,
  requests: {
    fields: async () => [
      ...(await request<FieldDefinition[]>('/exception-logs/fields')),
      {
        key: 'confirmationState',
        label: '确认状态',
        type: 'text',
        searchable: true,
        importable: false,
        choices: [
          { label: t('待确认'), value: 'pending' },
          { label: t('已确认'), value: 'confirmed' },
        ],
      },
    ],
    page: (query, signal) => {
      const search = new URLSearchParams({
        page: String(query.page),
        pageSize: String(query.pageSize),
      })
      const filters = query.filters || []
      const ordinary = filters.filter((f) => f.field !== 'confirmationState')
      if (ordinary.length) search.set('filters', JSON.stringify(ordinary))
      const confirmation = filters.find((f) => f.field === 'confirmationState')
      if (confirmation?.values.length === 1)
        search.set('acknowledged', String(confirmation.values[0] === 'confirmed'))
      return request<Page>('/exception-logs?' + search, { signal })
    },
  },
  cell: (row, column) =>
    column.key === 'isAcknowledged'
      ? h('span', { class: ['status-label', row.acknowledgedAt ? 'positive' : 'negative'] }, [
          h('i'),
          t(row.acknowledgedAt ? '已确认' : '待确认'),
        ])
      : undefined,
  actions: (row) =>
    row.acknowledgedAt
      ? []
      : [
          h(
            ElButton,
            {
              link: true,
              class: 'action-save',
              disabled: !!state.busy.value || !canAcknowledge(row),
              title: canAcknowledge(row) ? undefined : t('需要确认异常告警权限'),
              onClick: () => acknowledge(row),
            },
            () => [h(AppIcon,{name:'settings',size:15}),t('确认')],
          ),
        ],
})
const selectedPending = computed(() =>
  state.rows.value.filter((row) => state.selectedIds.value.has(row.id) && !row.acknowledgedAt),
)
const canConfirmSelected = computed(
  () => selectedPending.value.length > 0 && selectedPending.value.every(canAcknowledge),
)
async function acknowledgeSelected() {
  const selected = [...selectedPending.value]
  if (!canConfirmSelected.value) return
  await state.run('acknowledge-selected', async () => {
    let confirmed = 0
    try {
      const groups = new Map<string, Row[]>()
      for (const row of selected) {
        const org = organizationOf(row)
        groups.set(org, [...(groups.get(org) || []), row])
      }
      for (const [organization, rows] of groups)
        for (let start = 0; start < rows.length; start += 200) {
          const batch = rows.slice(start, start + 200)
          const result = await request<{ confirmed: number }>('/exception-logs/acknowledge', {
            method: 'POST',
            headers: { 'X-Organization-Id': organization },
            body: { ids: batch.map((row) => row.id) },
          })
          confirmed += result.confirmed
          for (const row of batch) state.selectedIds.value.delete(row.id)
        }
      ElMessage.success(t('已确认 {0} 条异常', [confirmed]))
    } catch (cause) {
      throw new Error(
        t('已确认 {0} 条，其余确认失败：{1}', [
          confirmed,
          cause instanceof Error ? cause.message : String(cause),
        ]),
      )
    } finally {
      await state.load()
    }
  })
}
// 路由中的待确认入口与页面筛选保持一致
watch(
  () => route.query.status,
  () => state.search(shortcutFilters()),
)
</script>
<template>
  <ResourceList :state="state"
    ><template #after-query
      ><el-button class="action-save"
        v-if="auth.can('exception-logs:acknowledge')"
        type="success"
        :disabled="!canConfirmSelected || !!state.busy.value"
        :loading="state.busy.value === 'acknowledge-selected'"
        @click="acknowledgeSelected"
        ><AppIcon name="check" :size="16" />{{ t('批量确认')
        }}<span v-if="selectedPending.length">（{{ selectedPending.length }}）</span></el-button
      ></template
    >
    <template #detail-header="{ record }">
      <div v-if="record" class="exception-confirmation">
        <span>{{ t(record.acknowledgedAt ? '已确认' : '待确认') }}</span>
        <el-button
          v-if="!record.acknowledgedAt"
          class="action-save"
          :disabled="!!state.busy.value || !canAcknowledge(record)"
          :title="canAcknowledge(record) ? undefined : t('需要确认异常告警权限')"
          @click="acknowledge(record)"
          ><AppIcon name="check" :size="16" />{{ t('确认') }}</el-button
        >
      </div>
    </template>
  </ResourceList>
</template>
<style scoped>
.exception-confirmation {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-bottom: 16px;
}
</style>
