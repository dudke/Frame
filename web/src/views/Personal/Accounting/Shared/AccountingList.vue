<!--
页面路由 /personal/accounting/entries
页面路由 /personal/accounting/accounts
-->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, h, ref, watch } from 'vue'
import { ElButton, ElMessage } from 'element-plus'
import ImportDialog from '@/components/Common/Resource/ImportDialog.vue'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row, FieldFilter } from '@/api/Common/admin'
import { accountingApi, type Entry, type EntryContext } from '@/api/Personal/Accounting/accounting'
import { accountingOrganizationIds as selectedOrganizationIds } from '@/api/Personal/Accounting/scope'
import { saveBlob } from '@/components/Common/Files/download'
import { canPersonal, personalOwners, personalReadOnly } from '@/api/Personal/Shared/personal-access'
import { currencyMoney } from './currency'
import { t, language } from '@/i18n'
import AccountingSharingPanel from './AccountingSharingPanel.vue'
import AccountingEditor from './AccountingEditor.vue'
import AccountingDetail from './AccountingDetail.vue'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
const can=(permission:string)=>canPersonal('accounting',permission)
const props=defineProps<{section:string}>()
const displayCurrency=ref('CNY')
const selectedLedgerAccount=ref('')
const fromDay=ref<string|null>(null), toDay=ref<string|null>(null)
function localBoundary(day:string|null, nextDay=false){
  if(!day)return undefined
  const date=new Date(day+'T00:00:00')
  if(nextDay)date.setDate(date.getDate()+1)
  return date.toISOString()
}
const dates=computed(()=>({from:localBoundary(fromDay.value),until:localBoundary(toDay.value,true)}))
function resetDates(){fromDay.value=null;toDay.value=null}
const afterEnd=(day:Date)=>!!toDay.value&&day>new Date(toDay.value+'T00:00:00')
const beforeStart=(day:Date)=>!!fromDay.value&&day<new Date(fromDay.value+'T00:00:00')
function changeDates(){
  if(fromDay.value&&toDay.value&&fromDay.value>toDay.value){
    ElMessage.warning(t('开始日期不能晚于结束日期'))
    return
  }
  state.search()
}

const summaryMoney=(value:number)=>currencyMoney(value/(context.value.currencies?.find(c=>c.code===displayCurrency.value)?.exchangeRate||1),displayCurrency.value)
const emit=defineEmits<{saved:[]}>()
const ledger=props.section==='entries'
const sharingPanel=ref<InstanceType<typeof AccountingSharingPanel>>()
const organization=computed(()=>selectedOrganizationIds.value.length===1?selectedOrganizationIds.value[0]!:null)
const context=ref<EntryContext>({accounts:[],categories:[],maxUploadMB:0}),totals=ref<{kind:string;amount:number}[]>([]),duplicate=ref(false)
let contextScope=''
let useDefaultAccount=true
const viewerScope=computed(()=>JSON.stringify([organization.value,personalOwners.accounting.value]))
const kindChoices=[{label:'支出',value:'expense'},{label:'收入',value:'income'},...(ledger?[{label:'转账',value:'transfer'}]:[])]
const module:Module={resource:ledger?'accounting':'accounting-'+props.section,title:ledger?'记账流水':'我的账户',description:'',group:'个人空间',importable:ledger,
  queryFields:ledger?[{key:'kind'},{key:'tags'}]:[{key:'name'},{key:'openingBalance'},{key:'createdAt'}],
  fields:ledger?[{key:'kind',label:'收支类型',choices:kindChoices},{key:'tags',label:'标签'},{key:'amount',label:'金额',type:'number'},{key:'occurredAt',label:'发生时间',type:'date'}]:[{key:'name',label:'账户名称',required:true,maxLength:80},{key:'openingBalance',label:'期初余额',type:'number',default:0}],
  columns:ledger?[{key:'kind',label:'收支类型',width:100},{key:'creatorName',label:'记账人',width:130},{key:'categoryName',label:'分类',width:200},{key:'amount',label:'金额',width:150},{key:'currency',label:'币种',width:90},{key:'occurredAt',label:'发生时间',format:'date',width:190},{key:'tags',label:'标签',width:180},{key:'photoCount',label:'照片',width:80}]:[{key:'name',label:'账户名称',width:180},{key:'defaultLabel',label:'默认账本',width:110},{key:'sharing',label:'共享状态',width:110},{key:'openingBalance',label:'期初余额',width:150},{key:'balance',label:'当前余额',width:150},{key:'createdAt',label:'创建时间',format:'date',width:190}]}
// 标准查询直接传递字段过滤数组 不在页面重写查询运算符
function query(filters:FieldFilter[]){
  const params=new URLSearchParams({filters:JSON.stringify(filters)})
  if(ledger){
    if(selectedLedgerAccount.value)params.set('accountId',selectedLedgerAccount.value)
    if(dates.value.from)params.set('from',dates.value.from)
    if(dates.value.until)params.set('until',dates.value.until)
  }
  return params
}
// 按大类和子分类展示名称
function categoryName(id:unknown){const child=context.value.categories.find(c=>c.id===id);if(!child)return t('转账');const parent=context.value.categories.find(c=>c.id===child.parentId);return parent?parent.name+' / '+child.name:child.name}
// 刷新名称上下文时拒绝使用其他组织的响应
async function names() {
  const scope = viewerScope.value
  if (!organization.value || contextScope === scope) return
  const result = await accountingApi.context()
  if (scope !== viewerScope.value) return
  context.value = { ...context.value, ...result }
  contextScope = scope
  if (useDefaultAccount) selectedLedgerAccount.value = result.selectedAccountId || ''
  else if (!result.accounts.some(account => account.id === selectedLedgerAccount.value)) selectedLedgerAccount.value = ''
}
const state=useResourceList(module,{
  organizationScope:false,
  canRow:(action,row)=>action==='detail'||!row.readOnly,
  can:action=>!!organization.value&&can(module.resource+':'+action),
  requests:{fields:()=>accountingApi.fields(props.section),page:async(query,signal)=>{if(!organization.value)return{items:[],total:0,page:query.page,pageSize:query.pageSize};if(ledger)await names();const response=await accountingApi.page(props.section,query,signal,ledger?selectedLedgerAccount.value:undefined,ledger?dates.value:undefined);if(!signal?.aborted)totals.value=response.totals||[];return{...response,items:response.items.map(row=>({...row,defaultLabel:row.isDefault?t('默认账本'):'',sharing:row.readOnly?t('只读历史'):t(row.sharedSpaceId?'多人共享':'个人'),__rowKey:row.id,...(ledger?{categoryName:categoryName(row.categoryId),photoCount:(row.attachments as {fileName:string}[]||[]).filter(f=>/\.(jpe?g|png|webp|gif|bmp)$/i.test(f.fileName)).length}:{} )}))}},
    get:async id=>ledger?await accountingApi.detail(id) as unknown as Row:await accountingApi.accountDetail(id),
    save:(row,body)=>accountingApi.saveSetting(props.section,{...body,version:row?.updatedAt},row?.id),
    remove:async id=>{const row=state.rows.value.find(row=>row.id===id);if(!row)throw new Error(t('请刷新后重试'));return accountingApi.remove(props.section,id,String(row.updatedAt))},
    export:async filters=>{saveBlob(await accountingApi.export(query(filters)),`${t('个人记账')}.xlsx`)}},
  beforeReload:async()=>{if(ledger&&organization.value)await names()},
  format:(value,column)=>column.key==='kind'?t(({expense:'支出',income:'收入',transfer:'转账'} as Record<string,string>)[String(value)]||String(value)):['amount','monthlyBudget','spent','openingBalance','balance'].includes(column.key)?new Intl.NumberFormat(language.value,{style:'currency',currency:'CNY'}).format(Number(value)):undefined,
  cell:ledger?(row,column)=>column.key==='kind'&&row.transferDirection?h('span',t(row.transferDirection==='in'?'转入':row.transferDirection==='out'?'转出':'转账')):column.key==='amount'?h('span',currencyMoney(Number(row.amount),String(row.currency||'CNY'))):undefined:(row,column)=>column.key==='defaultLabel'?(row.isDefault?h('span',t('默认账本')):(!row.readOnly&&!personalReadOnly('accounting')&&can('accounting-accounts:update')?h(ElButton,{link:true,type:'success',onClick:()=>state.run('default-account',async()=>{await accountingApi.defaultAccount(String(row.id));await saved()})},()=>[h(AppIcon,{name:'check',size:15}),t('设为默认')]):undefined)):undefined,
  actions:ledger?row=>!row.readOnly&&can('accounting:create')?[h(ElButton,{link:true,type:'success',class:'action-create',onClick:()=>{duplicate.value=true;state.editRecord.value=row;state.editVisible.value=true}},()=>[h(AppIcon,{name:'settings',size:15}),t('再记一笔')])]:[]:row=>personalReadOnly('accounting')?[]:[h(ElButton,{link:true,type:'primary',onClick:()=>sharingPanel.value?.open({id:String(row.id),name:String(row.name)})},()=>[h(AppIcon,{name:'settings',size:15}),t('共享成员')])],
  actionWidth:ledger?90:260
})
const selectedEntry=computed(()=>state.editRecord.value as unknown as Entry|null)
const detailEntry=computed(()=>state.detailRecord.value as unknown as Entry|null)
// 完成业务保存后复用标准列表刷新
async function saved(){contextScope='';await state.saved();emit('saved')}
function changeLedgerAccount(){useDefaultAccount=false;state.page.value=1;void state.load()}
// 新增或标准编辑时不沿用复制标记
watch(state.editVisible,value=>{if(!value)duplicate.value=false})
watch(viewerScope,()=>{resetDates();contextScope='';useDefaultAccount=true;selectedLedgerAccount.value='';context.value={accounts:[],categories:[],maxUploadMB:0};totals.value=[];void state.reset()})
// 标准导入入口使用记账工作簿的业务校验
async function importFile(file:File){const result=await accountingApi.import(file);ElMessage.success(t('新增 {0} 条 跳过 {1} 条',[result.inserted,result.skipped]))}
// 下载本功能工作簿模板
async function template(){await state.run('template',async()=>saveBlob(await accountingApi.template(),t('{0}导入模板.xlsx',[t('个人记账')])))}
</script>
<template>
  <ResourceList :state="state" :fixed-query-fields="ledger" :create-label="ledger?'记一笔':'新增'" @reset="personalOwners.accounting.value=null;selectedLedgerAccount='';resetDates()">
    <template #query-conditions><PersonalViewer resource="accounting" /><el-select v-if="ledger" v-model="selectedLedgerAccount" :aria-label="t('账本')" :placeholder="t('全部账本')" @change="changeLedgerAccount"><el-option :label="t('全部账本')" value=""/><el-option v-for="account in context.accounts" :key="account.id" :label="account.name" :value="account.id"/></el-select></template>
    <template v-if="!ledger&&!personalReadOnly('accounting')" #context><AccountingSharingPanel ref="sharingPanel" @changed="saved"/></template>
    <template v-if="ledger" #context>
      <div class="ledger-dates" role="group" :aria-label="t('发生时间')">
        <span>{{t('发生时间')}}</span>
        <el-date-picker v-model="fromDay" type="date" :editable="false" value-format="YYYY-MM-DD" :aria-label="t('开始日期')" :placeholder="t('开始日期')" :disabled-date="afterEnd" @change="changeDates" />
        <el-date-picker v-model="toDay" type="date" :editable="false" value-format="YYYY-MM-DD" :aria-label="t('结束日期')" :placeholder="t('结束日期')" :disabled-date="beforeStart" @change="changeDates" />
        <el-button v-if="fromDay||toDay" class="action-reset" plain @click="resetDates();changeDates()"><AppIcon name="reset" :size="15" />{{t('清除日期')}}</el-button>
      </div>
      <div class="ledger-summary"><el-select v-model="displayCurrency" size="small" style="width:115px"><el-option v-for="currency in context.currencies||[]" :key="currency.code" :value="currency.code" :label="t(currency.name)"/></el-select><span>{{t('筛选收入')}} <b>{{summaryMoney(totals.find(x=>x.kind==='income')?.amount||0)}}</b></span><span>{{t('筛选支出')}} <b>{{summaryMoney(totals.find(x=>x.kind==='expense')?.amount||0)}}</b></span></div></template>
    <template v-if="ledger" #editor><AccountingEditor v-if="state.editVisible.value&&organization" v-model="state.editVisible.value" :initial="selectedEntry" :duplicate="duplicate" :organization-id="organization" @saved="saved"/></template>
    <template v-if="ledger" #detail-dialog><AccountingDetail v-model="state.detailVisible.value" :entry="detailEntry" :categories="context.categories" :can-delete="can('accounting:delete')" @deleted="saved"/></template>
    <template v-if="ledger" #import-dialog><ImportDialog v-model="state.importVisible.value" :module="module" :download-template="template" :import-file="importFile" hint="" @saved="saved"/></template>
  </ResourceList>
</template>
<style scoped>.ledger-summary{display:flex;gap:30px;padding:15px 20px;border-bottom:1px solid var(--el-border-color-lighter);font-size:12px;color:var(--el-text-color-secondary)}.ledger-summary b{margin-left:8px;font-weight:500;color:var(--el-text-color-primary)}
.ledger-dates{display:flex;align-items:center;gap:10px;flex-wrap:wrap;padding:14px 20px;color:var(--el-text-color-secondary);font-size:13px;border-bottom:1px solid var(--el-border-color-lighter)}
.ledger-dates :deep(.el-date-editor){width:146px}
.ledger-dates :deep(.el-input__wrapper){border-radius:8px;background:var(--el-fill-color-light)}
</style>
