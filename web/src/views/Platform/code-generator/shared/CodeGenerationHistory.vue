<!-- 生成历史查询与源码展示；状态、查询配置和请求由页面提供。 -->
<script setup lang="ts">
import { reactive, toRefs } from 'vue'
import { t, language } from '@/i18n'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import CodePreview from '@/views/platform/code-generator/shared/CodePreview.vue'
import FieldQuery from '@/components/common/resource/FieldQuery.vue'
const emit = defineEmits<{ add: [] }>()
import type { Ref } from 'vue'
import { useAuthStore } from '@/stores/auth'
import type { FieldDefinition, FieldFilter } from '@/api/common/admin'
import type { GeneratedFile } from '@/views/platform/code-generator/shared/CodePreview.vue'
interface HistoryRecord {
  id: string
  tableName: string
  description: string
  action: string
  status: string
  createMenu: boolean
  createdAt: string
  createdByUserId: string
  error: string
}
interface HistoryDetail {
  record: HistoryRecord
  input: Record<string, unknown>
  files: GeneratedFile[]
}
interface HistoryState {
  auth: ReturnType<typeof useAuthStore>
  records: Ref<HistoryRecord[]>
  page: Ref<number>
  total: Ref<number>
  pageSize: number
  loading: Ref<boolean>
  selected: Ref<Set<string>>
  queryFields: FieldDefinition[]
  search: (filters: FieldFilter[]) => void
  select: (id: string, checked: boolean) => void
  error: Ref<string>
  visible: Ref<boolean>
  detail: Ref<HistoryDetail | null>
  detailLoading: Ref<boolean>
  detailError: Ref<string>
  label: (value: string) => string
  load: () => Promise<void>
  reload: () => Promise<void>
  remove: (record: HistoryRecord) => Promise<void>
  open: (record: HistoryRecord) => Promise<void>
}
const props = defineProps<{ state: HistoryState }>()
const {
  auth,
  records,
  page,
  total,
  pageSize,
  loading,
  selected,
  queryFields,
  search,
  select,
  error,
  visible,
  detail,
  detailLoading,
  detailError,
  label,
  load,
  reload,
  open,
  remove,
} = toRefs(reactive(props.state))
</script>
<template>
  <section class="page-list-inner">
    <FieldQuery
      :fields="queryFields.slice(0, 3)"
      :available-fields="queryFields"
      :preference-key="`frame.query.fields:${auth.profile?.user.id}:${auth.profile?.organizationId}:code-generator`"
      @search="search"
    >
      <template #after-query
        ><el-button class="action-create" type="success" @click="emit('add')"
          ><AppIcon name="plus" :size="16" />{{ t('添加') }}</el-button
        ></template
      >
      <template #actions
        ><el-button class="action-refresh" type="info" :loading="loading" @click="load"
          ><AppIcon name="refresh" :size="16" />{{ t('刷新列表') }}</el-button
        ></template
      >
    </FieldQuery>
    <div class="content-card generator-history-list">
      <h3>{{ t('预览与生成历史') }}</h3>
      <el-alert v-if="error" :title="t(error)" type="error" :closable="false" />
      <div v-loading="loading" class="schema-scroll">
        <table v-resizable-columns="'generation-history'" class="schema-table history-table">
          <thead>
            <tr>
              <th>
                <el-checkbox
                  :model-value="!!records.length && selected.size === records.length"
                  :indeterminate="selected.size > 0 && selected.size < records.length"
                  :aria-label="t('全选当前页')"
                  @update:model-value="
                    selected = new Set($event ? records.map((record) => record.id) : [])
                  "
                />
              </th>
              <th>{{ t('序号') }}</th>
              <th>{{ t('操作时间') }}</th>
              <th>{{ t('表名称') }}</th>
              <th>{{ t('中文名称') }}</th>
              <th>{{ t('操作') }}</th>
              <th>{{ t('状态') }}</th>
              <th>{{ t('生成菜单') }}</th>
              <th>{{ t('操作') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(record, index) in records" :key="record.id">
              <td>
                <el-checkbox
                  :model-value="selected.has(record.id)"
                  :aria-label="t('选择记录')"
                  @update:model-value="select(record.id, Boolean($event))"
                />
              </td>
              <td>{{ (page - 1) * pageSize + index + 1 }}</td>
              <td>{{ new Date(record.createdAt).toLocaleString(language, { hour12: false }) }}</td>
              <td>{{ record.tableName || '—' }}</td>
              <td>{{ record.description || '—' }}</td>
              <td>{{ label(record.action) }}</td>
              <td>{{ label(record.status) }}</td>
              <td>{{ t(record.createMenu ? '是' : '否') }}</td>
              <td>
                <el-button class="action-view" link type="success" @click="open(record)"
                  ><AppIcon name="search" :size="16" />{{ t('查看代码') }}</el-button
                ><el-button class="action-delete" link type="danger" :disabled="loading || record.status==='running'" @click="remove(record)">{{t('删除')}}</el-button>
              </td>
            </tr>
            <tr v-if="!records.length && !loading">
              <td colspan="9">{{ t('暂无历史记录') }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <el-pagination
        v-model:current-page="page"
        :page-size="pageSize"
        :total="total"
        layout="total, prev, pager, next"
        @current-change="load"
      />
    </div>
  <el-dialog draggable
    v-model="visible"
    :title="t('历史代码详情')"
    width="95%"
    top="4vh"
  >
    <div v-loading="detailLoading">
      <el-alert v-if="detailError" :title="t(detailError)" type="error" :closable="false" />
      <template v-if="detail">
        <p>
          {{ detail.record.description }} · {{ detail.record.tableName }} ·
          {{ label(detail.record.action) }} · {{ label(detail.record.status) }}
        </p>
        <el-alert
          v-if="detail.record.error"
          :title="t(detail.record.error)"
          type="error"
          :closable="false"
        />
        <CodePreview :files="detail.files" />
        <details>
          <summary>{{ t('操作时的表结构') }}</summary>
          <pre class="code-preview">{{ JSON.stringify(detail.input, null, 2) }}</pre>
        </details>
      </template>
    </div>
  </el-dialog>
  </section>
</template>
