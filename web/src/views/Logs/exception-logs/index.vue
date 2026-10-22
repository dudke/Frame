<!-- 页面路由 /logs/exception-logs
后端目录 api/Domains/logs/exception-logs
数据表 log_exception
实体 ExceptionLog
-->
<!-- 异常日志查询和确认操作沿用统一列表与组织数据范围 -->
<script setup lang="ts">
import { computed, h, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElButton, ElMessage } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { request } from '@/api/common/client'
import type { Page, Row } from '@/api/common/admin'
import { organizationOptions, selectedOrganizationIds, rowOrganizations } from '@/api/common/management-context'
import { t } from '@/i18n'
import type { Module } from '@/components/common/resource/resource'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import { formatLogValue } from '@/views/logs/shared/log-labels'
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
type ConfirmationStatus = 'all'|'pending'|'confirmed'
const status = computed<ConfirmationStatus>({
  get:()=>route.query.status==='pending'?'pending':route.query.status==='confirmed'?'confirmed':'all',
  set:value=>{void router.replace({query:{...route.query,status:value==='all'?undefined:value}})},
})
const module = {
  resource:'exception-logs',title:'异常日志',description:'确认表示已知晓异常 原日志和定位链路继续保留',group:'日志审计',readonly:true,fields:[],
  queryFields:[{key:'userName'},{key:'path'},{key:'exceptionType'},{key:'traceId'},{key:'statusCode'},{key:'createdAt'}],
  columns:[{key:'userName',label:'操作账号'},{key:'isAcknowledged',label:'确认状态',width:110},
    {key:'exceptionType',label:'异常类型',width:220},{key:'summary',label:'异常说明',width:270},
    {key:'httpMethod',label:'请求方法',width:100},{key:'path',label:'请求路径',width:220},{key:'statusCode',label:'状态码',width:210},
    {key:'clientIp',label:'客户端地址',width:160},{key:'createdAt',label:'发生时间',format:'date',width:190},
    {key:'acknowledgedAt',label:'确认时间',format:'date',width:190}],
} satisfies Module
// 使用记录原属组织确认 多组织列表不能把操作发往第一个组织
function organizationOf(row:Row){return String(row.queryOrganizationId || rowOrganizations.get(row.id) || row.organizationId || selectedOrganizationIds.value[0] || auth.profile?.organizationId || '')}
function canAcknowledge(row:Row){
  if(auth.profile?.isAdministrator)return true
  const organization=organizationOptions.value.find(item=>item.id===organizationOf(row))
  return !!organization?.permissions.includes('exception-logs:acknowledge')
}
// 后端保留确认时间和确认人 已确认记录不再重复提交
async function acknowledge(row:Row){
  if(row.acknowledgedAt || !canAcknowledge(row))return
  await state.run('acknowledge:'+row.id,async()=>{
    const confirmed=await request<Row>('/exception-logs/'+row.id+'/acknowledge',{method:'POST',headers:{'X-Organization-Id':organizationOf(row)}})
    Object.assign(row,confirmed)
    if(state.detailRecord.value?.id===row.id)Object.assign(state.detailRecord.value,confirmed)
    ElMessage.success(t('异常已确认'))
    if(status.value==='pending')await router.replace({query:{...route.query,status:'confirmed'}})
    else await state.load()
  })
}
const state:ReturnType<typeof useResourceList> = useResourceList(module,{
  format:formatLogValue,actionWidth:180,
  requests:{page:(query,signal)=>{
    const search=new URLSearchParams({page:String(query.page),pageSize:String(query.pageSize)})
    if(query.filters?.length)search.set('filters',JSON.stringify(query.filters))
    if(status.value!=='all')search.set('acknowledged',String(status.value==='confirmed'))
    return request<Page>('/exception-logs?'+search,{signal})
  }},
  cell:(row,column)=>column.key==='isAcknowledged'?h('span',{class:['status-label',row.acknowledgedAt?'positive':'negative']},[h('i'),t(row.acknowledgedAt?'已确认':'待确认')]):undefined,
  actions:row=>row.acknowledgedAt?[]:[h(ElButton,{
    link:true,class:'action-save',disabled:!!state.busy.value || !canAcknowledge(row),
    title:canAcknowledge(row)?undefined:t('需要确认异常告警权限'),onClick:()=>acknowledge(row),
  },()=>t('确认'))],
})
// 路由中的待确认入口与页面筛选保持一致
watch(()=>route.query.status,()=>state.search())
</script>
<template>
  <ResourceList :state="state">
    <template #context>
      <el-radio-group v-model="status" class="confirmation-filter" :aria-label="t('确认状态')">
        <el-radio-button value="all">{{t('全部')}}</el-radio-button><el-radio-button value="pending">{{t('待确认')}}</el-radio-button><el-radio-button value="confirmed">{{t('已确认')}}</el-radio-button>
      </el-radio-group>
    </template>
    <template #detail-header="{record}">
      <div v-if="record" class="exception-confirmation">
        <span>{{t(record.acknowledgedAt?'已确认':'待确认')}}</span>
        <el-button v-if="!record.acknowledgedAt" class="action-save" :disabled="!!state.busy.value || !canAcknowledge(record)" :title="canAcknowledge(record)?undefined:t('需要确认异常告警权限')" @click="acknowledge(record)">{{t('确认')}}</el-button>
      </div>
    </template>
  </ResourceList>
</template>
<style scoped>
.confirmation-filter{margin:0 0 16px}
.exception-confirmation{display:flex;align-items:center;gap:16px;margin-bottom:16px}
</style>
