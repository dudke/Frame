<!-- 通用资源列表布局 提供业务操作及侧栏插槽 -->
<script setup lang="ts">
import { reactive, toRefs } from 'vue'
import { t } from '@/i18n'
import { type Row } from '@/api/Common/admin'
import type { useManagementScope } from '@/components/Common/Resource/useManagementScope'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import EntityDialog from '@/components/Common/Resource/EntityDialog.vue'
import ImportDialog from '@/components/Common/Resource/ImportDialog.vue'
import DetailTable from '@/components/Common/Resource/DetailTable.vue'
const props = withDefaults(
  defineProps<{
    state: ReturnType<typeof useResourceList>
    scope?: ReturnType<typeof useManagementScope>
    createLabel?: string
    fixedQueryFields?: boolean
    openDateRange?: boolean
    appendPages?: boolean
    rowClass?: (context: { rowData: Row; rowIndex: number }) => string
  }>(),
  { createLabel: '新增' },
)
const emit = defineEmits<{ reset: [] }>()
const {
  requests,
  module,
  rows,
  page,
  pageSize,
  selectedIds,
  queryFields,
  availableQueryFields,
  queryPreferenceKey,
  total,
  loading,
  loadError,
  busy,
  editVisible,
  editRecord,
  detailVisible,
  detailRecord,
  importVisible,
  defaults,
  effectiveFilters,
  filters,
  pageSizes,
  detailEntries,
  can,
  create,
  search,
  saved,
  load,
  loadMore,
  run,
  fittedColumns,
  detail,
} = toRefs(reactive(props.state))
</script>
<template>
  <section v-if="module" class="resource-page page-list-layout">
    <slot name="query-bar">
    <FieldQuery
      :default-count="module.group === '日志审计' ? 6 : $slots['query-conditions'] ? 2 : 3"
      :fields="queryFields"
      :available-fields="fixedQueryFields ? undefined : availableQueryFields"
      :preference-key="queryPreferenceKey"
      :initial-filters="filters"
      :open-date-range="openDateRange"
      @search="search"
      @reset="emit('reset')"
      ><template #conditions><slot name="query-conditions" /></template><template #after-query>
        <slot name="before-create" />
        <el-button class="action-create" v-if="!module.readonly && can('create')" type="success" @click="create"
          ><AppIcon name="plus" :size="17" />{{ t(createLabel) }}</el-button
        >
        <slot name="after-query" />
      </template>
      <template #actions>
        <RefreshButton
          class="icon-button action-refresh"
          :aria-label="t('刷新列表')"
          :loading="loading"
          @click="saved"
           />
        <el-button class="action-import"
          v-if="!module.readonly && module.importable !== false && can('import')"
          type="warning"
          :loading="busy === 'import'"
          :disabled="!!busy && busy !== 'import'"
          @click="importVisible = true"
          ><AppIcon name="upload" :size="16" />{{ t('导入') }}</el-button
        >
        <el-button class="action-export"
          v-if="!module.readonly && can('export')"
          type="success"
          :loading="busy === 'export'"
          :disabled="!!busy && busy !== 'export'"
          @click="run('export', () => requests.export(effectiveFilters))"
          ><AppIcon name="download" :size="16" />{{ t('导出') }}</el-button
        >
      </template>
      ></FieldQuery
    >
    </slot>
    <div class="resource-body" :class="{ 'with-tree': !!$slots.aside }">
      <slot name="aside" />
      <div class="content-card resource-table-card">
        <slot name="context" />
        <el-alert
          v-if="loadError"
          :title="t(loadError)"
          type="error"
          show-icon
          :closable="false"
          class="table-alert"
          ><template #default
            ><el-button class="action-refresh" type="warning" link @click="load"
              ><AppIcon name="refresh" :size="16" />{{ t('重新加载') }}</el-button
            ></template
          ></el-alert
        >
        <slot name="records" :rows="rows" :loading="loading">
        <div v-loading="loading" class="virtual-table">
          <el-auto-resizer
            ><template #default="{ width, height }">
              <el-table-v2
                :columns="fittedColumns(width)"
                :data="rows"
                :row-class="props.rowClass"
                :width="width"
                :height="height"
                :row-height="58"
                :header-height="48"
                row-key="__rowKey"
                :row-event-handlers="{
                  onDblclick: ({ rowData, event }: { rowData: Row; event: MouseEvent }) => {
                    if (
                      module?.detail &&
                      can('read') &&
                      !(event.target as HTMLElement).closest('button, input, .el-checkbox')
                    )
                      void detail(rowData as Row)
                  },
                }"
                fixed
                @end-reached="appendPages&&loadMore()"
              >
                <template #empty
                  ><el-empty
                    :description="
                      loadError ? t('数据暂不可用') : t('暂无数据，试试新增或调整查询条件')
                    "
                    :image-size="75"
                /></template>
              </el-table-v2> </template
          ></el-auto-resizer>
        </div>
        </slot>
        <div v-if="!appendPages" class="table-footer">
          <span>{{
            t('共 {0} 条记录 · 已选 {1} 条', [total.toLocaleString(), selectedIds.size])
          }}</span
          ><el-pagination
            v-model:current-page="page"
            v-model:page-size="pageSize"
            :page-sizes="pageSizes"
            :total="total"
            layout="sizes, prev, pager, next, jumper"
            @size-change="() => search()"
            @current-change="load"
          />
        </div>
        <div v-else-if="rows.length<total&&!loadError" class="table-footer"><el-button text :loading="loading" @click="loadMore"><AppIcon name="arrow-down" :size="16"/>{{t('加载更多')}}</el-button></div>
      </div>
    </div>
    <slot name="import-dialog"><ImportDialog v-model="importVisible" :module="module" @saved="saved" /></slot>
    <slot name="editor">
    <EntityDialog
      v-model="editVisible"
      :module="module"
      :save-record="requests.save"
      :record="editRecord"
      :defaults="defaults"
      @saved="saved"
    >
      <template v-for="name in Object.keys($slots).filter(name => name.startsWith('field-'))" #[name]="context">
        <slot :name="name" v-bind="context" />
      </template>
    </EntityDialog>
    </slot>
    <slot name="detail-dialog">
    <el-dialog draggable align-center append-to-body
      v-model="detailVisible"
      :title="t('{0}详情', [t(module.title.replace(/(?:管理|维护)$/, ''))])"
      :width="module.detail ? 'min(1200px, 95vw)' : 'min(900px, 95vw)'"
      destroy-on-close
      ><slot name="detail-header" :record="detailRecord" /><el-descriptions :column="detailEntries.length > 4 ? 2 : 1" border class="entity-details"
        ><el-descriptions-item
          v-for="entry in detailEntries"
          :key="entry.key"
          :label="t(entry.label)"
          :span="entry.multiline && detailEntries.length > 4 ? 2 : 1"
          ><span class="detail-value">{{ t(entry.value) }}</span></el-descriptions-item
        ></el-descriptions
      >
      <DetailTable
        v-if="module.detail && detailVisible && detailRecord"
        :key="detailRecord.id"
        :resource="module.resource"
        :master-id="detailRecord.id"
        :config="module.detail"
      />
    </el-dialog>
    </slot>
  </section>
</template>
