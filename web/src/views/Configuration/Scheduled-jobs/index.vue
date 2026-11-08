<!-- 页面路由 /configuration/scheduled-jobs
后端目录 api/Domains/Configuration/Scheduled-jobs
数据表 sys_scheduled_job
实体 ManagedScheduledJob
DTO ManagedJobInput
-->
<!-- 任务维护 统一字段查询 Cron 配置 立即执行及任务日志入口 -->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, reactive, onMounted, watch } from 'vue'
import { integrations as api, type Job, type InternalJob } from '@/api/Configuration/Shared/integrations'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import JobRunList from '@/views/Configuration/Scheduled-jobs/Shared/JobRunList.vue'
import { useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/Common/admin'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { jobFields } from '@/views/Configuration/Scheduled-jobs/Shared/query-fields'
// 仅提交已执行的查询条件 翻页与保存后刷新继续使用同一筛选
const filters=ref<FieldFilter[]>([])
const auth=useAuthStore(),{busy,error,run,confirm,date}=useIntegrationPage()
const rows=ref<Job[]>([]),page=ref(1),size=ref(20),total=ref(0)
const internalJobs=ref<InternalJob[]>([]), internalStarted=ref(false)
async function loadInternal(){const result=await api.internalJobs();internalJobs.value=result.items;internalStarted.value=result.schedulerStarted}
const visible=ref(false),editing=ref<string>(),logId=ref<string>()
const recentVisible=ref(false),recentLogs=ref<import('@/api/Configuration/Shared/integrations').JobLog[]>([]),recentTitle=ref('')
const internalLogVisible=ref(false),internalLogs=ref<{createdAt:string;status:string}[]>([]),internalLogTitle=ref('')
async function showInternalLogs(row:InternalJob){internalLogTitle.value=row.title;internalLogs.value=[];internalLogVisible.value=true;internalLogs.value=await api.internalJobLogs(row.name)}
async function setInternalEnabled(row:InternalJob,enabled:boolean){await api.setInternalJobEnabled(row.name,enabled);await loadInternal()}
async function showRecent(row:Job){recentTitle.value=row.name;recentLogs.value=[];recentVisible.value=true;const result=await api.jobLogs(1,100,'','',row.id);recentLogs.value=result.items}
const route=useRoute()
const activeTab=ref(auth.can('job-logs:read') && (route.query.tab==='logs' || !auth.can('scheduled-jobs:read'))?'logs':'config')
const defaults=()=>({updatedAt:null as string|null,code:'',name:'',cron:'0 */5 * * * ?',timeZone:'+8',taskGroup:'默认任务组',task:'heartbeat',payload:'{}',enabled:true})
const form=reactive(defaults())
const zones=Array.from({length:27},(_,index)=>index-12).map(value=>(value>=0?'+':'')+value)
// 兼容旧 IANA 时区显示 维护输入统一使用 UTC 偏移值
// 将时区转换为页面使用的 UTC 偏移名称
function zoneLabel(value:string){
  if(/^[+-]/.test(value))return value
  try{
    const offset=new Intl.DateTimeFormat('en-US',{timeZone:value,timeZoneName:'longOffset'}).formatToParts(new Date()).find(part=>part.type==='timeZoneName')?.value || 'GMT'
    const match=offset.match(/GMT([+-])(\d+):(\d+)/)
    return match?match[1]+String(Number(match[2])+Number(match[3])/60):'+0'
  }catch{return value}
}
// 从数据库任务接口分页读取 并携带统一字段查询 JSON
// 读取当前页面授权范围内的数据
async function load(){const result=await api.jobs(page.value,size.value,'',JSON.stringify(filters.value));rows.value=result.items;total.value=result.total}
// 编辑时恢复任务字段 新建时使用默认 Cron 与 正八区 时区
// 打开任务新增或编辑表单
function edit(row?:Job){editing.value=row?.id;Object.assign(form,row||defaults());form.timeZone=zoneLabel(form.timeZone);visible.value=true}
// 记录已提交查询条件 查询后回到第一页
// 保存查询条件并刷新第一页
function searchFields(value:FieldFilter[]){filters.value=value;page.value=1;void run(load)}
// 校验必填项与 JSON 任务参数后保存 刷新仍沿用原查询
// 校验输入并保存当前记录
async function save(){if(!form.name.trim()||!form.code.trim()||!form.cron.trim())throw new Error(t('请填写任务编码、名称和Cron'));JSON.parse(form.payload);await api.saveJob(form,editing.value);visible.value=false;await load()}
watch(()=>selectedOrganizationIds.value.join(','),()=>{logId.value=undefined;visible.value=false;rows.value=[];if(auth.can('scheduled-jobs:read'))void run(load)})
watch(activeTab,value=>{if(value==='internal')void run(loadInternal)})
watch(()=>route.query.tab,value=>{if(value==='logs'&&auth.can('job-logs:read'))activeTab.value='logs'})
onMounted(()=>{if(auth.can('scheduled-jobs:read'))run(load)})
</script>
<template>
  <section class="resource-page integration-page page-list-layout">
    <header class="jobs-page-heading"><h2>{{t('定时任务维护')}}</h2><p>{{t('配置执行计划、立即执行任务并查看运行日志')}}</p></header>
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <el-tabs v-model="activeTab"><el-tab-pane v-if="auth.can('scheduled-jobs:read')" name="config"><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>{{t('任务配置')}}</span></template></el-tab-pane><el-tab-pane v-if="auth.can('scheduled-jobs:read')" name="internal"><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>内置任务</span></template></el-tab-pane><el-tab-pane v-if="auth.can('job-logs:read')" name="logs"><template #label><span class="tab-label"><AppIcon name="logs" :size="16"/>{{t('任务运行日志')}}</span></template></el-tab-pane></el-tabs>
    <el-button class="action-history" v-if="activeTab==='logs' && logId" @click="logId=undefined"><AppIcon name="logs" :size="16" />{{t('查看全部任务日志')}}</el-button>
    <JobRunList v-if="activeTab==='logs' && auth.can('job-logs:read')" :job-id="logId" />
    <template v-if="activeTab==='internal'">
      <el-alert title="内置任务由系统配置，显示当前服务实例的 Quartz 调度状态。GitHub 的下次时间是检查时间，不代表一定发起请求。" type="info" :closable="false" show-icon />
      <div class="internal-toolbar"><span>调度器：{{ internalStarted ? '运行中' : '未运行' }}</span><el-button :loading="busy" @click="run(loadInternal)">刷新</el-button></div>
      <div class="paged-table"><el-table height="100%" :data="internalJobs" v-loading="busy" border>
        <el-table-column prop="title" label="任务名称" min-width="180" /><el-table-column prop="name" label="任务编码" min-width="160" />
        <el-table-column prop="interval" label="执行计划" min-width="280" />
        <el-table-column label="状态" width="110"><template #default="{row}"><el-tag :type="row.enabled && internalStarted && row.state === 'Normal' ? 'success' : 'info'">{{ !row.enabled ? '已停用' : row.state === 'Normal' ? (internalStarted ? '运行中' : '未运行') : row.state }}</el-tag></template></el-table-column>
        <el-table-column label="上次触发" min-width="175"><template #default="{row}">{{ row.previousFireAt ? date(row.previousFireAt) : '—' }}</template></el-table-column>
        <el-table-column label="下次触发" min-width="175"><template #default="{row}">{{ row.nextFireAt ? date(row.nextFireAt) : '—' }}</template></el-table-column>
        <el-table-column label="操作" width="200" fixed="right"><template #default="{row}">
          <el-button v-if="auth.profile?.isAdministrator && auth.can('scheduled-jobs:update')" link :type="row.enabled?'warning':'success'" :disabled="busy" @click="run(()=>setInternalEnabled(row,!row.enabled))"><AppIcon :name="row.enabled?'pause':'play'" :size="16"/>{{row.enabled?'停用':'启用'}}</el-button>
          <el-button v-if="auth.can('job-logs:read')" class="action-history" link type="primary" :disabled="busy" @click="run(()=>showInternalLogs(row))"><AppIcon name="logs" :size="16"/>{{t('运行日志')}}</el-button>
        </template></el-table-column>
      </el-table></div>
    </template>
    <template v-if="activeTab==='config'">
    <FieldQuery :fields="jobFields.slice(0,3)" :available-fields="jobFields" preference-key="query:scheduled-jobs" @search="searchFields">
      <template #after-query><el-button class="action-create" v-if="auth.can('scheduled-jobs:update')" type="success" :disabled="busy" @click="edit()"><AppIcon name="plus" :size="16" />{{t('新增')}}</el-button></template>
      <template #actions><RefreshButton class="action-refresh" :loading="busy" @click="run(load)" label="刷新" /></template>
    </FieldQuery>
    <div class="paged-table"><el-table height="100%" :data="rows" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
      <el-table-column prop="code" :label="t('任务编码')" min-width="140"/><el-table-column prop="name" :label="t('任务名称')" min-width="160"/>
      <el-table-column prop="taskGroup" :label="t('任务组')" min-width="140"/>
      <el-table-column prop="cron" label="Cron" min-width="180"/><el-table-column :label="t('时区')" width="100"><template #default="{row}">{{zoneLabel(row.timeZone)}}</template></el-table-column>
      <el-table-column :label="t('处理器')" width="110"><template #default="{row}">{{t(({heartbeat:'心跳事件',email:'发送邮件',webhook:'Webhook'} as Record<string,string>)[row.task])}}</template></el-table-column>
      <el-table-column :label="t('状态')" width="90"><template #default="{row}"><el-tag :type="row.enabled?'success':'info'">{{t(row.enabled?'启用':'停用')}}</el-tag></template></el-table-column>
      <el-table-column :label="t('创建时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
      <el-table-column :label="t('操作')" width="290" fixed="right"><template #default="{row}">
        <el-button class="action-edit" v-if="auth.can('scheduled-jobs:update')" link type="primary" :disabled="busy" @click="edit(row)"><AppIcon name="edit" :size="16" />{{t('编辑')}}</el-button>
        <el-button v-if="auth.can('scheduled-jobs:trigger')" link type="success" :disabled="busy" @click="run(async()=>{await confirm('确定立即执行此任务吗？');await api.triggerJob(row.id)},'任务已提交，请查看运行日志')"><AppIcon name="arrow" :size="16" />{{t('立即执行')}}</el-button>
        <el-button class="action-history" v-if="auth.can('job-logs:read')" link type="primary" @click="run(()=>showRecent(row))"><AppIcon name="logs" :size="16" />{{t('运行日志')}}</el-button>
        <el-button class="action-delete" v-if="auth.can('scheduled-jobs:delete')" link type="danger" :disabled="busy" @click="run(async()=>{await confirm('确定删除此任务吗？');await api.deleteJob(row.id);await load()})"><AppIcon name="delete" :size="16" />{{t('删除')}}</el-button>
      </template></el-table-column>
    </el-table></div>
    <el-pagination v-model:current-page="page" v-model:page-size="size" :total="total" :page-sizes="[20,50,100]" layout="total,sizes,prev,pager,next,jumper" @change="run(load)"/>
    </template>
    <el-dialog v-model="internalLogVisible" draggable :title="internalLogTitle+' · '+t('运行日志')" width="min(700px,95vw)">
      <el-alert v-if="error" :title="error" type="error" :closable="false"/>
      <el-table :data="internalLogs" v-loading="busy" max-height="500" border>
        <el-table-column :label="t('开始时间')" min-width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('运行结果')" min-width="120"><template #default="{row}">{{t(row.status==='Success'?'成功':'失败')}}</template></el-table-column>
      </el-table>
    </el-dialog>
    <el-dialog v-model="recentVisible" draggable :title="recentTitle+' · '+t('运行日志')" width="min(700px,95vw)">
      <el-alert v-if="error" :title="error" type="error" :closable="false"/>
      <el-table :data="recentLogs" v-loading="busy" max-height="500" border>
        <el-table-column :label="t('开始时间')" min-width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('运行结果')" min-width="120"><template #default="{row}">{{t(({Running:'运行中',Success:'成功',Failed:'失败'} as Record<string,string>)[row.status]||row.status)}}</template></el-table-column>
      </el-table>
    </el-dialog>
    <el-dialog v-model="visible" draggable :title="t(editing?'编辑定时任务':'新增定时任务')" width="min(900px,95vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false"/>
      <el-form :model="form" label-width="120px" class="entity-form two-columns" :disabled="busy">
        <el-form-item :label="t('任务编码')" required><el-input v-model="form.code" maxlength="100"/></el-form-item><el-form-item :label="t('任务名称')" required><el-input v-model="form.name" maxlength="100"/></el-form-item>
        <el-form-item label="Cron" required><el-input v-model="form.cron" maxlength="100"/></el-form-item><el-form-item :label="t('时区')" required><el-select v-model="form.timeZone" filterable allow-create><el-option v-for="zone in zones" :key="zone" :label="zone" :value="zone"/></el-select></el-form-item>
        <el-form-item :label="t('任务组')"><el-input v-model="form.taskGroup" maxlength="100"/></el-form-item>
        <el-form-item :label="t('处理器')" required><el-select v-model="form.task"><el-option :label="t('心跳事件')" value="heartbeat"/><el-option :label="t('发送邮件')" value="email"/><el-option label="Webhook" value="webhook"/></el-select></el-form-item>
        <el-form-item :label="t('启用状态')"><el-switch v-model="form.enabled"/></el-form-item>
        <el-form-item :label="t('任务参数JSON')" class="form-wide" required><el-input v-model="form.payload" type="textarea" :rows="8" maxlength="100000"/></el-form-item>
      </el-form>
      <el-alert :title="t('Cron包含秒，例如0 0 2 * * ?表示每天02:00执行')" type="info" :closable="false"/>
      <p v-if="form.task==='email'" class="integration-log">{{t('邮件参数')}}: {"to":"receiver@example.com","subject":"主题","body":"正文","html":false}</p>
      <p v-if="form.task==='webhook'" class="integration-log">Webhook: {"endpoint":"order","payload":{"event":"scheduled"}}</p>
      <template #footer><el-button class="action-close" :disabled="busy" @click="visible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="busy" @click="run(save,'任务已保存')"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.internal-toolbar{display:flex;justify-content:space-between;align-items:center;margin:12px 0;color:var(--el-text-color-secondary);font-size:13px}.jobs-page-heading{flex-shrink:0;margin:0 0 14px}.jobs-page-heading h2{font-size:23px;margin:0 0 7px}.jobs-page-heading p{font-size:13px;color:var(--text-muted);margin:0;line-height:1.7}
</style>
