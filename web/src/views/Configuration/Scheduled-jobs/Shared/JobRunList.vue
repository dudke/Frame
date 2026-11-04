<!-- 任务日志公共列表 供独立日志页和任务详情弹窗共同使用 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, watch } from 'vue'
import { integrations as api, type JobLog } from '@/api/Configuration/Shared/integrations'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/Common/admin'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { jobLogFields } from '@/views/Configuration/Scheduled-jobs/Shared/query-fields'
// 单任务日志和独立日志页面共用字段查询 jobId 固定条件始终保留
const filters=ref<FieldFilter[]>([])
const props=defineProps<{jobId?:string}>()
const {busy,error,run,date}=useIntegrationPage()
const rows=ref<JobLog[]>([]),page=ref(1),size=ref(20),total=ref(0)
const visible=ref(false),record=ref<JobLog>()
// 统一加载单任务或当前组织全部任务的运行记录
// 读取当前页面授权范围内的数据
async function load() {const result=await api.jobLogs(page.value,size.value,'','',props.jobId,JSON.stringify(filters.value));rows.value=result.items;total.value=result.total}
// 重置页码并刷新 固定任务范围由组件参数提供
// 清空编辑状态或重置列表页码
function reset(){page.value=1;void run(load)}
// 应用公共查询组件提交的条件 翻页时继续使用
// 保存查询条件并刷新第一页
function searchFields(value:FieldFilter[]){filters.value=value;reset()}
watch(()=>props.jobId,reset,{immediate:true})
watch(()=>selectedOrganizationIds.value.join(','),reset)
const statusText=(value:string)=>t(({Running:'运行中',Success:'成功',Failed:'失败'} as Record<string,string>)[value]||value)
</script>
<template>
  <div class="integration-page page-list-inner">
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <FieldQuery :default-count="6" :fields="jobLogFields.slice(0,6)" :available-fields="jobLogFields" preference-key="query:job-logs" @search="searchFields">
      <template #actions><RefreshButton class="action-refresh" :loading="busy" @click="run(load)" label="刷新" /></template>
    </FieldQuery>
    <div class="paged-table"><el-table height="100%" :data="rows" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
      <el-table-column prop="jobName" :label="t('任务名称')" min-width="160"/>
      <el-table-column :label="t('触发方式')" width="110"><template #default="{row}">{{t(row.trigger==='Manual'?'手动执行':'定时执行')}}</template></el-table-column>
      <el-table-column :label="t('运行结果')" width="110"><template #default="{row}"><el-tag :type="row.status==='Success'?'success':row.status==='Failed'?'danger':'info'">{{statusText(row.status)}}</el-tag></template></el-table-column>
      <el-table-column :label="t('开始时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
      <el-table-column :label="t('结束时间')" width="190"><template #default="{row}">{{date(row.completedAt)}}</template></el-table-column>
      <el-table-column :label="t('耗时')" width="110"><template #default="{row}">{{row.elapsedMilliseconds}} ms</template></el-table-column>
      <el-table-column prop="result" :label="t('运行日志')" min-width="260" show-overflow-tooltip/>
      <el-table-column :label="t('操作')" width="90"><template #default="{row}"><el-button class="action-view" link type="primary" @click="record=row;visible=true"><AppIcon name="search" :size="16" />{{t('详情')}}</el-button></template></el-table-column>
    </el-table></div>
    <el-pagination v-model:current-page="page" v-model:page-size="size" :total="total" :page-sizes="[20,50,100]" layout="total,sizes,prev,pager,next,jumper" @change="run(load)"/>
    <el-dialog v-model="visible" draggable :title="t('任务运行日志详情')" width="min(800px,95vw)">
      <el-descriptions v-if="record" :column="2" border>
        <el-descriptions-item :label="t('任务名称')">{{record.jobName}}</el-descriptions-item><el-descriptions-item :label="t('运行结果')">{{statusText(record.status)}}</el-descriptions-item>
        <el-descriptions-item :label="t('开始时间')">{{date(record.createdAt)}}</el-descriptions-item><el-descriptions-item :label="t('结束时间')">{{date(record.completedAt)}}</el-descriptions-item>
        <el-descriptions-item :label="t('运行日志')" :span="2"><pre class="integration-log">{{record.result}}</pre></el-descriptions-item>
      </el-descriptions>
    </el-dialog>
  </div>
</template>
