<!-- 页面路由 /configuration/service-files
后端目录 api/Domains/Configuration/Service-files
数据来源 当前组织本地 storage 文件 无新增数据表
DTO ServiceFileEntry
-->
<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { serviceFilesApi, type ServiceFileEntry } from '@/api/Configuration/Service-files'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import type { FieldFilter } from '@/api/Common/admin'
import { matchesLocalFields, queryField } from '@/components/Common/Resource/resource'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { useAuthStore } from '@/stores/auth'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { ElTable } from 'element-plus'
import { language, t } from '@/i18n'
const auth = useAuthStore(), { busy, error, run } = useIntegrationPage()
const path = ref(''), rows = ref<ServiceFileEntry[]>([]), filters = ref<FieldFilter[]>([]), page = ref(1), pageSize = ref(20)
const loading = ref(false), treeKey = ref(0)
const childRequests = new Set<AbortController>()
type TreeFile = ServiceFileEntry & { hasChildren: boolean }
const treeRows = computed(() => items.value.map(row => ({ ...row, hasChildren: row.isDirectory })))
async function children(row: TreeFile, _tree: unknown, resolve: (rows: TreeFile[]) => void) {
  const controller = new AbortController(), version = treeKey.value
  childRequests.add(controller)
  try {
    const result = await serviceFilesApi.list(row.path, controller.signal)
    if (!disposed && version === treeKey.value) resolve(result.map(item => ({ ...item, hasChildren: item.isDirectory })))
  } catch (cause) {
    if (!controller.signal.aborted && version === treeKey.value) { resolve([]); error.value = cause instanceof Error ? cause.message : t('数据读取失败'); treeKey.value++ }
  } finally { childRequests.delete(controller) }
}
let disposed = false
let abort: AbortController | undefined
const single = computed(() => !!auth.profile?.isAdministrator || selectedOrganizationIds.value.length === 1)
const canDownload = computed(() => auth.can('service-files:download'))
const crumbs = computed(() => path.value.split('/').filter(Boolean).map((name, index, parts) => ({ name, path: parts.slice(0, index + 1).join('/') })))
const queryFields = [
  queryField('name', '名称'),
  queryField('type', '类型'),
]
const filtered = computed(() => rows.value.filter(row => matchesLocalFields(row, filters.value, queryFields)))
const items = computed(() => filtered.value.slice((page.value - 1) * pageSize.value, page.value * pageSize.value))
const totalSize = computed(() => rows.value.reduce((sum, row) => sum + Number(row.size), 0))
function size(value: number | string) {
  const bytes = Number(value)
  if (bytes < 1024) return bytes.toLocaleString(language.value) + ' B'
  const power = Math.min(4, Math.floor(Math.log(bytes) / Math.log(1024)))
  return (bytes / 1024 ** power).toLocaleString(language.value, { maximumFractionDigits: 2 }) + ' ' + ['B', 'KB', 'MB', 'GB', 'TB'][power]
}
// 切换组织或目录后取消旧请求 不让旧层级覆盖当前列表
async function load() {
  abort?.abort()
  childRequests.forEach(request => request.abort()); childRequests.clear(); treeKey.value++
  const controller = new AbortController(); abort = controller
  if (!single.value) { rows.value = []; return }
  loading.value = true
  error.value = ''
  try {
    const result = await serviceFilesApi.list(path.value, controller.signal)
    if (!disposed && !controller.signal.aborted) rows.value = result
  } catch (cause) {
    if (!disposed && !controller.signal.aborted) { rows.value = []; error.value = cause instanceof Error ? cause.message : t('数据读取失败') }
  } finally { if (abort === controller) loading.value = false }
}
async function navigate(value: string) { path.value = value; page.value = 1; filters.value = []; await load() }
watch(() => selectedOrganizationIds.value.join(','), () => { abort?.abort(); loading.value = false; rows.value = []; void navigate('') }, { immediate: true })
function search(value: FieldFilter[]) { page.value = 1; filters.value = value }
watch([filters,page,pageSize],()=>{childRequests.forEach(request=>request.abort());childRequests.clear();treeKey.value++})
onBeforeUnmount(() => { disposed = true; abort?.abort(); childRequests.forEach(request => request.abort()) })
</script>
<template>
  <section class="resource-page service-files">
    <el-alert v-if="!single" :title="t('请选择一个组织维护服务文件')" type="info" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div class="content-card file-panel" v-loading="busy || loading">
      <div class="file-heading"><div><h3>{{ t('服务文件维护') }}</h3><p>{{ t(auth.profile?.isAdministrator ? '平台管理员浏览完整 storage，展开目录查看文件，大小包含所有子层文件' : '当前组织存储文件，可逐层浏览和下载，目录大小包含所有子层文件') }}</p></div><strong>{{ t('当前层空间') }} {{ size(totalSize) }}</strong></div>
      <div class="file-toolbar">
        <el-breadcrumb separator="/"><el-breadcrumb-item><el-button link @click="run(() => navigate(''))"><AppIcon name="arrow" :size="16" />storage</el-button></el-breadcrumb-item><el-breadcrumb-item v-for="item in crumbs" :key="item.path"><el-button link @click="run(() => navigate(item.path))"><AppIcon name="arrow" :size="16" />{{ item.name }}</el-button></el-breadcrumb-item></el-breadcrumb>
        <div><el-button class="action-nav" :disabled="!path || busy" @click="run(() => navigate(crumbs.at(-2)?.path || ''))"><AppIcon name="folder-up" :size="16" />{{ t('返回上级') }}</el-button><RefreshButton :disabled="!single" @click="run(load)" label="刷新" /><el-button class="action-export" v-if="canDownload" type="primary" :disabled="!single || busy" @click="run(() => serviceFilesApi.download(path, (crumbs.at(-1)?.name || 'storage') + '.zip'))"><AppIcon name="download" :size="16" />{{ t('下载当前目录') }}</el-button></div>
      </div>
      <FieldQuery :fields="queryFields" :available-fields="queryFields" :initial-filters="filters" @search="search" />
      <div class="file-table"><el-table :key="treeKey" :data="treeRows" row-key="path" lazy :load="children" :tree-props="{children: 'children', hasChildren: 'hasChildren'}" border height="100%">
        <el-table-column :label="t('名称')" min-width="300"><template #default="{ row }"><el-button v-if="row.isDirectory" link type="primary" @click="run(() => navigate(row.path))"><AppIcon name="folder" :size="16" /> {{ row.name }}</el-button><span v-else>{{ row.name }}</span></template></el-table-column>
        <el-table-column :label="t('类型')" width="130"><template #default="{ row }">{{ row.isDirectory ? t('目录') : row.type || t('其他文件') }}</template></el-table-column>
        <el-table-column :label="t('大小')" width="150" align="right"><template #default="{ row }">{{ size(row.size) }}</template></el-table-column>
        <el-table-column v-if="canDownload" :label="t('操作')" width="120" fixed="right"><template #default="{ row }"><el-button class="action-export" link type="primary" :disabled="busy" @click="run(() => serviceFilesApi.download(row.path, row.name + (row.isDirectory ? '.zip' : '')))"><AppIcon name="download" :size="16" />{{ t('下载') }}</el-button></template></el-table-column>
      </el-table></div>
      <el-pagination v-model:current-page="page" v-model:page-size="pageSize" :page-sizes="[20,50,100]" :total="filtered.length" layout="total, sizes, prev, pager, next" @size-change="page = 1" />
    </div>
  </section>
</template>
<style scoped>
.service-files{height:100%;min-height:0;display:flex;flex-direction:column;gap:12px}.file-panel{padding:20px;flex:1;min-height:0;display:flex;flex-direction:column;gap:16px}.file-heading,.file-toolbar{display:flex;align-items:center;justify-content:space-between;gap:16px;flex-wrap:wrap}.file-heading h3{margin:0 0 6px}.file-heading p{margin:0;color:var(--el-text-color-secondary);font-size:13px}.file-table{flex:1;min-height:280px}
</style>
