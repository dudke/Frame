<!--
页面路由 /personal/accounting/accounts
页面路由 /personal/accounting/categories
页面路由 /personal/accounting/currencies
页面路由 /personal/accounting/entries
页面路由 /personal/accounting/overview
页面路由 /personal/accounting/templates
-->
<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { ElProgress } from 'element-plus'
import { accountingApi, type Workspace } from '@/api/Personal/Accounting/accounting'
import { accountingOrganizationIds as selectedOrganizationIds } from '@/api/Personal/Accounting/scope'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import AccountPicker from '@/views/Personal/Accounting/Shared/AccountPicker.vue'
import AccountingCategories from '@/views/Personal/Accounting/Shared/AccountingCategories.vue'
import AccountingCurrencies from '@/views/Personal/Accounting/Shared/AccountingCurrencies.vue'
import AccountingTemplates from '@/views/Personal/Accounting/Shared/AccountingTemplates.vue'
import AccountingList from '@/views/Personal/Accounting/Shared/AccountingList.vue'
import { currencyMoney } from '@/views/Personal/Accounting/Shared/currency'
import type { CurrencyOption, Entry, OverviewRecent } from '@/api/Personal/Accounting/accounting'
import AccountingEditor from './AccountingEditor.vue'
import AccountingDetail from './AccountingDetail.vue'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import { personalOwners, canPersonal } from '@/api/Personal/Shared/personal-access'
import { t,language } from '@/i18n'
const props=defineProps<{section:string}>()
const can=(permission:string)=>canPersonal('accounting',permission)
const categoryTab=ref('categories')
const owner=personalOwners.accounting
const ownerKey=computed(()=>organization.value+':'+(owner.value||'self'))
const single=computed(()=>selectedOrganizationIds.value.length===1),organization=computed(()=>single.value?selectedOrganizationIds.value[0]:undefined)
const sectionTitles:Record<string,string>={overview:'收支概览',entries:'记账流水',accounts:'我的账户',categories:'分类与预算',templates:'快捷模板',currencies:'汇率维护'}
const shortcuts = [
  { page: 'overview', icon: 'accounting', permission: 'accounting-overview:read' },
  { page: 'entries', icon: 'logs', permission: 'accounting:read' },
  { page: 'accounts', icon: 'accounting-group', permission: 'accounting-accounts:read' },
  { page: 'categories', icon: 'menus', permission: 'accounting-categories:read' },
  { page: 'templates', icon: 'settings', permission: 'accounting-templates:read' },
  { page: 'currencies', icon: 'transfer', permission: 'accounting-currencies:read' },
]
const entryEditorOpen = ref(false), detailOpen = ref(false), detailError = ref('')
const recentDetail = ref<Entry|null>(null), recentCategory = ref('')
const activeCategory = ref<string|null>(null)
let detailRevision = 0

const overview=ref<Workspace|null>(null),previous=ref<Pick<Workspace,'income'|'expense'>|null>(null),compareError=ref('')
const period=ref<'month'|'quarter'|'year'>('month'), comparing=ref(true)
const selectedAccount=ref(''), selectedContributor=ref('')
const month=ref(new Date()),loading=ref(false),error=ref('')
const displayCurrency=ref('CNY'),currencies=ref<CurrencyOption[]>([{code:'CNY',name:'人民币',decimals:2,exchangeRate:1}])
const colors=['#4f8d7a','#dc9a60','#7285b5','#c57b83','#a2ad71','#8d80aa','#68a8b0','#ba9a76']
const money=(value:number)=>currencyMoney(value/(currencies.value.find(c=>c.code===displayCurrency.value)?.exchangeRate||1),displayCurrency.value)
const monthlyIncome=computed(()=>overview.value?.income||0),monthlyExpense=computed(()=>overview.value?.expense||0),netAssets=computed(()=>overview.value?.netAssets||0)
const budgetRows=computed(()=>(overview.value?.budget.items||[]).map(c=>({...c,monthlyBudget:c.amount})))
const budgetTotal=computed(()=>overview.value?.budget.total||0),budgetSpent=computed(()=>overview.value?.budget.spent||0)
const spending=computed(()=>(overview.value?.spending||[]).map((s,index)=>({...s,color:colors[index%colors.length],percent:monthlyExpense.value?s.amount/monthlyExpense.value*100:0})))
const selectedSpending = computed(() => spending.value.find(item => item.categoryId === activeCategory.value))
const donut=computed(()=>{let offset=0;return spending.value.length?'conic-gradient('+spending.value.map(s=>{const start=offset;offset+=s.percent;const color=selectedSpending.value&&s.categoryId!==activeCategory.value?s.color+'55':s.color;return color+' '+start+'% '+offset+'%'}).join(',')+')':'var(--el-fill-color-light)'})
function selectSpending(id: string) {
  activeCategory.value = activeCategory.value === id ? null : id
}
function selectSlice(event: MouseEvent) {
  if (!(event.currentTarget instanceof HTMLElement)) return
  const rect = event.currentTarget.getBoundingClientRect()
  const x = event.clientX - rect.left - rect.width / 2, y = event.clientY - rect.top - rect.height / 2
  const radius = Math.hypot(x, y)
  if (radius > rect.width / 2) return
  if (radius < rect.width / 2 - 17) { activeCategory.value = null; return }
  const position = ((Math.atan2(x, -y) * 180 / Math.PI + 360) % 360) / 3.6
  let end = 0
  const item = spending.value.find(slice => { end += slice.percent; return position < end })
  if (item) selectSpending(item.categoryId)
}
async function openRecent(row: OverviewRecent) {
  const version = ++detailRevision
  detailError.value = ''
  try {
    const entry = await accountingApi.detail(row.id)
    if (version !== detailRevision) return
    recentDetail.value = entry
    recentCategory.value = row.categoryName
    detailOpen.value = true
  } catch (cause) {
    if (version === detailRevision) detailError.value = cause instanceof Error ? cause.message : t('读取失败')
  }
}
const monthLabel=computed(()=>period.value==='year'?`${month.value.getFullYear()}年`:period.value==='quarter'?`${month.value.getFullYear()}年第${Math.floor(month.value.getMonth()/3)+1}季度`:month.value.toLocaleDateString(language.value,{year:'numeric',month:'long'}))
function periodRange(offset=0){const span=period.value==='year'?12:period.value==='quarter'?3:1;const startMonth=period.value==='year'?0:period.value==='quarter'?Math.floor(month.value.getMonth()/3)*3:month.value.getMonth();const start=new Date(month.value.getFullYear(),startMonth+offset*span,1),end=new Date(start.getFullYear(),start.getMonth()+span,1);return {from:start.toISOString(),until:end.toISOString()}}
function changeText(now:number,before:number){if(!before)return now?t('上期为零'):t('与上期持平');const rate=Math.round((now-before)/Math.abs(before)*100);return rate===0?t('与上期持平'):t(rate>0?'较上期增加 {0}%':'较上期减少 {0}%',[Math.abs(rate)])}
let revision=0,abort:AbortController|undefined
// 概览只读取合并工作区 其他列表交给标准资源组件
async function load(){abort?.abort();const version=++revision;if(!single.value||props.section!=='overview')return;abort=new AbortController();const signal=abort.signal;loading.value=true;error.value='';compareError.value='';overview.value=null;previous.value=null;try{const current=periodRange(),prior=periodRange(-1);const result=await accountingApi.workspace(current.from,current.until,signal,selectedAccount.value||undefined,selectedContributor.value||undefined,period.value==='month');if(version!==revision)return;currencies.value=result.currencies;overview.value=result;if(comparing.value){try{const comparison=await accountingApi.summary(prior.from,prior.until,signal,selectedAccount.value||undefined,selectedContributor.value||undefined);if(version===revision)previous.value=comparison}catch(cause){if(version===revision&&!signal.aborted)compareError.value=cause instanceof Error?cause.message:t('对比数据读取失败')}}}catch(cause){if(version===revision&&!signal.aborted){overview.value=null;error.value=cause instanceof Error?cause.message:t('读取失败')}}finally{if(version===revision)loading.value=false}}
// 保存后同时刷新概览数据
async function saved(){await load()}
// 切换查看月份
function shiftMonth(offset:number){const span=period.value==='year'?12:period.value==='quarter'?3:1;month.value=new Date(month.value.getFullYear(),month.value.getMonth()+offset*span,1)}
watch(()=>[organization.value,props.section,owner.value],()=>{revision++;detailRevision++;detailOpen.value=false;entryEditorOpen.value=false;detailError.value='';abort?.abort();loading.value=false;overview.value=null;previous.value=null;void load()},{immediate:true})
watch(selectedAccount,()=>{selectedContributor.value=''})
watch([month,period,comparing,selectedAccount,selectedContributor],()=>{activeCategory.value=null;void load()})
onBeforeUnmount(()=>{revision++;detailRevision++;abort?.abort()})
</script>
<template>
  <main class="accounting-workspace" :class="{'page-list-layout':['entries','accounts','templates','currencies'].includes(section)}" v-loading="loading">
    <header class="workspace-header"><div><div class="workspace-eyebrow"><span class="tiny-line"/>{{t('个人记账')}}<span>/</span>{{t(sectionTitles[section])}}</div><h1>{{t(sectionTitles[section])}}</h1></div><div class="header-controls"><el-select v-if="section==='overview'" v-model="displayCurrency" style="width:125px"><el-option v-for="currency in currencies" :key="currency.code" :value="currency.code" :label="t(currency.name)"/></el-select><el-radio-group v-if="section==='overview'" v-model="period" size="small"><el-radio-button value="month">{{t('月')}}</el-radio-button><el-radio-button value="quarter">{{t('季度')}}</el-radio-button><el-radio-button value="year">{{t('年')}}</el-radio-button></el-radio-group><div v-if="['overview'].includes(section)" class="month-switch"><button :aria-label="t('上一周期')" @click="shiftMonth(-1)">‹</button><el-date-picker v-model="month" :type="period==='year'?'year':'month'" :clearable="false"/><span v-if="period==='quarter'">{{monthLabel}}</span><button :aria-label="t('下一周期')" @click="shiftMonth(1)">›</button></div><PersonalViewer v-if="section==='overview'" resource="accounting" /></div></header>
    <nav v-if="single" class="accounting-shortcuts" :aria-label="t('个人记账')">
      <template v-for="item in shortcuts" :key="item.page">
        <RouterLink v-if="can(item.permission)" :to="'/personal/accounting/'+item.page" :class="{current:section===item.page}">
          <AppIcon :name="item.icon" :size="16"/>{{t(sectionTitles[item.page])}}
        </RouterLink>
      </template>
      <el-button v-if="section==='overview'&&can('accounting:create')" class="action-create overview-create" type="success" @click="entryEditorOpen=true">
        <AppIcon name="plus" :size="16"/>{{t('记一笔')}}
      </el-button>
    </nav>
    <el-alert v-if="!single" :title="t('请先选择一个组织再执行此操作')" type="warning" :closable="false"/><el-alert v-if="error" :title="error" type="error" :closable="false"/>


    <template v-if="section==='overview'">
      <div class="header-controls"><el-switch v-model="comparing" :active-text="t('对比上一周期')"/><AccountPicker v-model="selectedAccount" :accounts="[{id:'',name:t('全部账本')},...(overview?.accounts||[]).map(a=>({id:a.id,name:a.name+(a.sharedSpaceId?' · '+t('多人共享'):'')}))]"/><el-select v-model="selectedContributor" clearable :placeholder="t('全部记账人')" style="width:180px"><el-option v-for="person in overview?.contributorOptions||[]" :key="person.userId" :value="person.userId" :label="person.name"/></el-select></div>
      <el-alert v-if="compareError" :title="compareError" type="warning" :closable="false"/><section v-if="previous" class="paper-panel period-comparison"><div class="panel-heading"><h2>{{t('上一周期对比')}}</h2></div><div>{{t('收入')}}：{{money(previous.income)}} → {{money(monthlyIncome)}} · {{changeText(monthlyIncome,previous.income)}}</div><div>{{t('支出')}}：{{money(previous.expense)}} → {{money(monthlyExpense)}} · {{changeText(monthlyExpense,previous.expense)}}</div></section>
      <section class="paper-panel"><div class="panel-heading"><h2>{{t('多人记账统计')}}</h2><small>{{t('按流水创建人统计，金额折合当前显示币种')}}</small></div><el-table :data="overview?.contributors||[]"><el-table-column prop="name" :label="t('记账人')"/><el-table-column prop="count" :label="t('笔数')" width="90"/><el-table-column :label="t('收入')"><template #default="{row}">{{money(row.income)}}</template></el-table-column><el-table-column :label="t('支出')"><template #default="{row}">{{money(row.expense)}}</template></el-table-column><el-table-column :label="t('转账')"><template #default="{row}">{{money(row.transfer)}}</template></el-table-column></el-table></section>
      <div class="overview-ranking">      <div class="overview-top"><article class="balance-hero"><div class="balance-heading"><span>{{t('账本总余额')}}</span><AppIcon name="accounting" :size="23"/></div><strong>{{money(netAssets)}}</strong><p>{{t('个人与共享账本完整余额')}}<span>{{overview?.accountCount||0}} {{t('个账户')}}</span></p><div class="hero-watermark">¥</div><div class="hero-divider"/><div class="hero-bottom"><span>{{monthLabel}}</span><span>{{displayCurrency}}</span></div></article><div class="overview-metrics"><article><div class="metric-icon income"><AppIcon name="arrow-down"/></div><span>{{t('本期收入')}}</span><strong>{{money(monthlyIncome)}}</strong><small>{{monthLabel}}</small></article><article><div class="metric-icon expense"><AppIcon name="arrow-up"/></div><span>{{t('本期支出')}}</span><strong>{{money(monthlyExpense)}}</strong><small>{{monthLabel}}</small></article><article><div class="metric-icon surplus"><AppIcon name="accounting"/></div><span>{{t('本期结余')}}</span><strong>{{money(monthlyIncome-monthlyExpense)}}</strong><small>{{t('收入减去支出')}}</small></article></div></div>      <section class="paper-panel"><div class="panel-heading"><h2>{{t('分类支出排行')}}</h2><small>{{monthLabel}}</small></div><div v-for="(item,index) in spending" :key="item.categoryId||index" class="ranking-row"><span class="ranking-index">{{String(index+1).padStart(2,'0')}}</span><div><div class="ranking-label"><span>{{item.name}}</span><strong>{{money(item.amount)}}</strong></div><div class="ranking-track"><span :style="{width:item.percent+'%',background:item.color}"/></div></div></div><el-empty v-if="!spending.length" :description="t('本期还没有支出')"/></section></div>
      <div class="overview-columns" :class="{'single-chart':period!=='month'}"><section class="paper-panel"><div class="panel-heading"><div><span class="small-label">{{monthLabel}}</span><h2>{{t('支出去向')}}</h2></div></div><div class="spending-visual">
          <div class="expense-donut" :style="{background:donut}" @click="selectSlice">
            <div aria-live="polite"><small>{{selectedSpending?.name||t('本期支出')}}</small><strong>{{money(selectedSpending?.amount??monthlyExpense)}}</strong><small v-if="selectedSpending">{{selectedSpending.percent.toFixed(1)}}%</small></div>
          </div>
          <div class="chart-legend">
            <el-empty v-if="!spending.length" :description="t('本期还没有支出')" :image-size="60"/>
            <button v-for="item in spending" :key="item.categoryId" type="button" :aria-pressed="activeCategory===item.categoryId" @click="selectSpending(item.categoryId)">
              <span class="legend-dot" :style="{background:item.color}"/><span>{{item.name}}</span><b>{{item.percent.toFixed(1)}}%</b>
            </button>
          </div>
        </div></section><section v-if="period==='month'" class="paper-panel"><div class="panel-heading"><div><span class="small-label">{{t('让花钱更有计划')}}</span><h2>{{t('预算进度')}}</h2></div><RouterLink v-if="can('accounting-categories:read')" to="/personal/accounting/categories">{{t('管理预算')}} ↗</RouterLink></div><div class="budget-summary"><strong>{{money(budgetSpent)}}</strong><span>/ {{money(budgetTotal)}}</span></div><el-progress :percentage="budgetTotal?Math.min(100,Math.round(budgetSpent/budgetTotal*100)):0" :show-text="false" :stroke-width="9" color="#508b78"/><p class="muted-text">{{t('已设预算分类的本月支出')}}</p><div class="budget-mini" v-for="budget in budgetRows.filter(c=>c.monthlyBudget>0).slice(0,3)" :key="budget.id"><div><span>{{budget.name}}</span><small :class="{'over-budget':budget.spent>budget.monthlyBudget}">{{money(budget.spent)}} / {{money(budget.monthlyBudget)}}</small></div><el-progress :percentage="Math.min(100,Math.round(budget.spent/budget.monthlyBudget*100))" :show-text="false" :stroke-width="4" :color="budget.spent>budget.monthlyBudget?'#cc7d68':'#88aa96'"/></div><el-empty v-if="!budgetTotal" :description="t('设置分类预算 开始有计划地花钱')" :image-size="50"/></section></div>
      <section v-if="can('accounting:read')" class="paper-panel recent-panel">
        <div class="panel-heading"><h2>{{t('最近流水')}}</h2><RouterLink to="/personal/accounting/entries">{{t('查看全部')}} <AppIcon name="arrow" :size="13"/></RouterLink></div>
        <el-alert v-if="detailError" :title="detailError" type="error" :closable="false"/>
        <button v-for="row in overview?.recent||[]" :key="row.id" type="button" class="recent-row" @click="openRecent(row)">
          <span class="transaction-icon" :class="row.kind"><AppIcon :name="row.kind==='income'?'arrow-down':row.kind==='expense'?'arrow-up':'accounting'" :size="17"/></span>
          <span class="recent-description"><strong>{{row.categoryName||(row.kind==='transfer'?t('转账'):t('流水详情'))}}</strong><small>{{[new Date(row.occurredAt).toLocaleString(language),row.accountName].filter(Boolean).join(' · ')}}</small></span>
          <b class="transaction-amount" :class="row.kind">{{row.kind==='expense'?'−':row.kind==='income'?'+':''}}{{currencyMoney(row.amount,row.currency)}}</b>
        </button>
        <el-empty v-if="overview&&!overview.recent.length" :description="t('还没有流水')" :image-size="45"/>
      </section>
      <AccountingEditor v-if="entryEditorOpen&&organization" v-model="entryEditorOpen" :initial="null" :organization-id="organization" @saved="saved"/>
      <AccountingDetail v-model="detailOpen" :entry="recentDetail" :category-name="recentCategory" :can-delete="can('accounting:delete')" @deleted="saved"/>
    </template>

    <AccountingList v-else-if="['entries','accounts'].includes(section)" :key="section+':'+ownerKey" :section="section" @saved="saved" />

    <AccountingCategories v-model:tab="categoryTab" v-else-if="section==='categories'&&single" :key="ownerKey" :organization-id="organization!"/>
    <AccountingTemplates v-else-if="section==='templates'&&single" :key="ownerKey"/>

    <AccountingCurrencies v-else-if="section==='currencies'&&single" :key="ownerKey"/>
  </main>
</template>
<style scoped>
.accounting-workspace{--ink:#294b43;--sage:#4f8d7a;display:grid;gap:24px;padding:28px 30px 40px;max-width:1600px;margin:auto;color:var(--el-text-color-primary)}.workspace-header{display:flex;align-items:center;justify-content:space-between;gap:20px;margin-bottom:4px}.workspace-eyebrow{display:flex;align-items:center;gap:10px;color:var(--el-text-color-secondary);font-size:10px;letter-spacing:1px}.tiny-line{width:18px;height:2px;background:var(--sage)}.workspace-header h1{font-size:29px;letter-spacing:1px;font-weight:650;margin:9px 0 8px}.workspace-header p{margin:0;font-size:12px;color:var(--el-text-color-secondary)}.header-controls{display:flex;align-items:center;gap:15px}.capture-button{height:40px;border-radius:10px;padding:0 18px;gap:6px}.month-switch{display:flex;align-items:center;border:1px solid var(--el-border-color-light);border-radius:9px;padding:3px;background:var(--el-bg-color)}.month-switch button{border:0;background:none;cursor:pointer;font-size:21px;color:var(--el-text-color-secondary);padding:3px 10px}.month-switch :deep(.el-input__wrapper){box-shadow:none!important}.month-switch :deep(.el-date-editor){width:126px}.overview-ranking{display:grid;grid-template-columns:1fr 1fr;gap:20px;align-items:start}.overview-top{display:grid;grid-template-columns:1fr;gap:16px}.overview-ranking>.paper-panel{max-height:430px;overflow:auto}.overview-ranking .ranking-row{margin:20px 0}.balance-hero{position:relative;overflow:hidden;isolation:isolate;background:linear-gradient(120deg,#254e46,#3c6d5d);color:#fff;border-radius:17px;padding:25px 28px}.balance-heading{display:flex;justify-content:space-between;color:#d4e5de;font-size:12px}.balance-hero>strong{display:block;font-size:36px;letter-spacing:.5px;font-weight:550;margin:20px 0 12px;font-variant-numeric:tabular-nums}.balance-hero>p{font-size:10px;color:#c4d9cf;display:flex;gap:14px}.hero-divider{height:1px;background:#ffffff25;margin:24px 0 15px}.hero-bottom{display:flex;justify-content:space-between;color:#cbded4;font-size:10px}.hero-watermark{position:absolute;font-size:210px;font-weight:700;right:10px;bottom:-35px;color:#ffffff06;z-index:-1;transform:rotate(-12deg)}.overview-metrics{display:grid;grid-template-columns:repeat(3,1fr);gap:15px}.overview-metrics article{background:var(--el-bg-color);border:1px solid var(--el-border-color-lighter);border-radius:16px;padding:25px 19px;display:flex;flex-direction:column;align-items:flex-start}.metric-icon{width:36px;height:36px;display:flex;align-items:center;justify-content:center;border-radius:11px;margin-bottom:23px;background:#edf5ef}.metric-icon.expense{background:#fcf1e9}.metric-icon.surplus{background:#eef0f7;color:#7583a5}.overview-metrics article>span{font-size:11px;color:var(--el-text-color-secondary)}.overview-metrics article>strong{font-size:23px;white-space:nowrap;margin:12px 0 15px;font-weight:600;font-variant-numeric:tabular-nums}.overview-metrics article>small{font-size:10px;color:var(--el-text-color-placeholder)}.paper-panel{padding:24px;background:var(--el-bg-color);border:1px solid var(--el-border-color-lighter);border-radius:16px;min-width:0}.overview-columns{display:grid;grid-template-columns:1.15fr 1fr;gap:20px}.panel-heading{display:flex;align-items:center;justify-content:space-between;gap:12px;margin-bottom:20px}.panel-heading h2{font-size:15px;margin:4px 0;font-weight:600}.panel-heading a{color:var(--sage);text-decoration:none;font-size:11px}.small-label,.panel-heading>small{font-size:10px;color:var(--el-text-color-secondary)}.spending-visual{display:flex;align-items:center;gap:36px;min-height:215px}.expense-donut{height:176px;width:176px;min-width:176px;border-radius:50%;padding:17px;box-sizing:border-box}.expense-donut>div{height:100%;width:100%;background:var(--el-bg-color);border-radius:50%;display:flex;align-items:center;justify-content:center;flex-direction:column;gap:10px}.expense-donut small{font-size:10px;color:var(--el-text-color-secondary)}.expense-donut strong{font-size:18px}.chart-legend{flex:1;display:grid;gap:14px;min-width:0}.chart-legend>div{display:flex;align-items:center;gap:9px;font-size:11px}.chart-legend b{margin-left:auto;font-weight:500}.legend-dot{display:inline-block;height:7px;width:7px;min-width:7px;border-radius:50%}.budget-summary{display:flex;align-items:baseline;gap:9px;margin:25px 0 18px}.budget-summary strong{font-size:27px;font-weight:550}.budget-summary>span{font-size:12px;color:var(--el-text-color-secondary)}.muted-text{color:var(--el-text-color-secondary);font-size:11px;line-height:1.6}.budget-mini{margin-top:18px}.budget-mini>div:first-child{display:flex;justify-content:space-between;margin-bottom:8px;font-size:11px}.budget-mini small{color:var(--el-text-color-secondary);font-size:10px}.over-budget{color:#c57561!important}.recent-row{display:flex;align-items:center;gap:14px;border-top:1px solid var(--el-border-color-lighter);padding:17px 0}.transaction-icon{display:flex;align-items:center;justify-content:center;width:39px;height:39px;min-width:39px;border-radius:12px;background:#f9efe7;color:#c68b65}.transaction-icon.income{background:#eef5f0}.transaction-icon.transfer{background:#edf0f8;color:#7c88ac}.income,.transaction-amount.income{color:#4d8a72}.expense,.transaction-amount.expense{color:#bb8060}.transaction-amount.transfer{color:var(--el-text-color-regular)}.recent-description{flex:1;min-width:0}.recent-description strong{font-size:12px;font-weight:500;display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.recent-description small{display:block;font-size:10px;margin-top:6px;color:var(--el-text-color-secondary)}.transaction-amount{font-variant-numeric:tabular-nums;font-size:14px;white-space:nowrap}.ranking-row{display:flex;gap:17px;align-items:center;margin:28px 0}.ranking-index{font-size:12px;color:var(--el-text-color-placeholder)}.ranking-row>div{flex:1}.ranking-label{display:flex;justify-content:space-between;font-size:12px;margin-bottom:12px}.ranking-label strong{font-weight:500}.ranking-track{height:7px;background:var(--el-fill-color-light);border-radius:5px;overflow:hidden}.ranking-track>span{display:block;height:100%;border-radius:5px}
@media(min-width:1450px){.overview-metrics article>strong{font-size:28px}}

.accounting-workspace.page-list-layout{max-width:none;margin:0;width:100%;box-sizing:border-box}.accounting-workspace :deep(.resource-page){display:flex;flex-direction:column;flex:1;min-height:0}.workspace-header{flex-shrink:0}
.period-comparison{display:grid;gap:12px;font-size:13px}.period-comparison .panel-heading{margin-bottom:4px}
.overview-columns.single-chart{grid-template-columns:1fr}
.accounting-shortcuts{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
.accounting-shortcuts a{display:inline-flex;align-items:center;gap:6px;padding:8px 12px;border:1px solid var(--el-border-color-lighter);border-radius:10px;background:var(--el-bg-color);color:var(--el-text-color-regular);text-decoration:none;font-size:13px}
.accounting-shortcuts a.current,.accounting-shortcuts a:hover{background:color-mix(in srgb,#54956e 13%,var(--el-bg-color));border-color:color-mix(in srgb,#54956e 28%,var(--el-border-color-lighter));color:var(--el-text-color-primary)}
.overview-create{margin-left:auto}
.expense-donut{cursor:pointer}.expense-donut>div{text-align:center}.expense-donut small{max-width:96%;overflow-wrap:anywhere}
.chart-legend{gap:4px;max-height:285px;overflow-y:auto}
.chart-legend button{display:flex;gap:9px;align-items:center;text-align:left;padding:7px 8px;border:0;border-radius:8px;background:transparent;color:var(--el-text-color-primary);font:inherit;cursor:pointer}
.chart-legend button[aria-pressed=true],.chart-legend button:hover,.recent-row:hover{background:color-mix(in srgb,#54956e 9%,var(--el-bg-color))}
.recent-panel .panel-heading a{display:flex;align-items:center;gap:4px}
.recent-row{width:100%;padding:12px 8px;border:0;border-top:1px solid var(--el-border-color-lighter);background:transparent;text-align:left;color:var(--el-text-color-primary);cursor:pointer}
@media (max-width: 1050px){.workspace-header{align-items:flex-start;flex-direction:column}.header-controls{flex-wrap:wrap}.overview-columns,.overview-ranking{grid-template-columns:minmax(0,1fr)}}
@media (max-width: 590px){.accounting-workspace{padding:14px;gap:14px}.paper-panel,.balance-hero{padding:16px}.overview-metrics{gap:6px}.overview-metrics article{padding:10px 6px;min-width:0}.overview-metrics article>strong{font-size:15px;white-space:normal;overflow-wrap:anywhere}.spending-visual{gap:12px;flex-wrap:wrap}.chart-legend{min-width:130px}.overview-create{margin-left:0}}
</style>

