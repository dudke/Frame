<script setup lang="ts">
import { h, ref, watch, computed, onBeforeUnmount } from 'vue'
import { ElButton, ElMessage, ElMessageBox } from 'element-plus'
import { t } from '@/i18n'
import { useAuthStore } from '@/stores/auth'
import { coupleApi, allCoupleRecords, newCoupleContent, type CoupleRecord, type CoupleContent } from '@/api/Personal/couple'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import type { Module } from '@/components/common/resource/resource'
import type { Row } from '@/api/common/admin'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
import CoupleMemories from './CoupleMemories.vue'
import CouplePicker from './CouplePicker.vue'

const props=defineProps<{kind:string;title:string}>(), emit=defineEmits<{changed:[]}>(),auth=useAuthStore()
const draft=ref<CoupleContent>(newCoupleContent(props.kind)),editing=ref<CoupleRecord|null>(null),saving=ref(false),savedRecord=ref<string>()
const uploadFiles=ref<{file:File;key:string}[]>([]),previews=ref<{id:string;url:string}[]>([]),detail=ref<CoupleRecord|null>(null)
const stats=ref<{count:number;intervals:number[];average:number|null;estimatedDate:string}|null>(null),calendarMonth=ref(new Date())
const calendarRows=ref<CoupleRecord[]>([])
const v2=['event','timeline','mood','candidate','gift','capsule','question','checklist','album'].includes(props.kind)
const filterDates=ref<string[]>([]),filterTag=ref(''),questions=ref<string[]>([]),referenceOptions=ref<{id:string;title:string;kind:string}[]>([]),referencePage=ref(1),referenceMore=ref(false),referenceKeyword=ref(''),referenceLoading=ref(false)
// 关联选项保留已选值 搜索和加载更多均通过业务权限过滤
async function references(keyword='',more=false){if(referenceLoading.value)return;referenceLoading.value=true;try{referenceKeyword.value=keyword;referencePage.value=more?referencePage.value+1:1;const result=await coupleApi.references(keyword,referencePage.value,draft.value.visibility,draft.value.relatedId);referenceOptions.value=more?[...new Map([...referenceOptions.value,...result.items].map(item=>[item.id,item])).values()]:result.items;referenceMore.value=result.hasMore}catch(e){ElMessage.error(String(e))}finally{referenceLoading.value=false}}
// 时间控件按浏览器本地时间输入 传输前明确转换为 UTC
function utc(value:unknown){return value?new Date(String(value)).toISOString():null}
// 月度和年度范围仍保存纯日期文本
function albumRange(value:unknown,unit:string){if(!value)return;const date=value instanceof Date?value:new Date(String(value));const year=date.getFullYear(),month=unit==='year'?0:date.getMonth();const end=new Date(year,unit==='year'?12:month+1,0);draft.value.date=`${year}-${String(month+1).padStart(2,'0')}-01`;draft.value.endDate=`${year}-${String(end.getMonth()+1).padStart(2,'0')}-${String(end.getDate()).padStart(2,'0')}`}
if(props.kind==='question')void coupleApi.questions().then(values=>questions.value=values).catch(e=>ElMessage.error(String(e)))
// 撤销分享时同步关闭伴侣提醒 避免私密开关与旧提醒状态冲突
watch(()=>draft.value.visibility,value=>{if(['private','none'].includes(value))draft.value.remindBoth=false})
const config:Module={resource:'couple',title:props.title,description:'',group:'个人空间',fields:[],importable:false,
  queryFields:[{key:'title'}],columns:[{key:'title',label:'标题',width:220},{key:'date',label:'日期',width:130},
    {key:'nextDate',label:'下一次日期',width:130},{key:'remainingDays',label:'剩余天数',width:100},{key:'visibility',label:'可见范围',width:140},{key:'status',label:'状态',width:120}]}
if(props.kind!=='wish')config.columns=config.columns.filter(c=>c.key!=='status')
if(['profile','memo'].includes(props.kind))config.columns=config.columns.filter(c=>['title','visibility'].includes(c.key))
if(props.kind==='anniversary')config.columns.splice(3,0,{key:'elapsedDays',label:'在一起天数',width:110})
if(props.kind==='period')config.columns=[{key:'title',label:'标题',width:200},{key:'date',label:'开始日期',width:130},{key:'endDate',label:'结束日期',width:130},{key:'visibility',label:'可见范围',width:180}]
if(v2)config.columns=[{key:'title',label:'标题',width:230},{key:'date',label:'日期',width:140},{key:'category',label:'分类',width:120},{key:'location',label:'地点',width:180},{key:'visibility',label:'可见范围',width:160}]
const records=new Map<string,CoupleRecord>()
// 分享记录只提供查看按钮 本人记录才显示编辑与删除
const state:ReturnType<typeof useResourceList>=useResourceList(config,{
  can:action=>action==='create'&&auth.can('couple:create')||action==='read'&&auth.can('couple:read'),
  requests:{fields:async()=>[{key:'title',label:'标题',type:'text',searchable:true,importable:false}],
    page:async(q,signal)=>{const result=await coupleApi.list(props.kind,q.page,q.pageSize,'',signal,q.filters,{from:filterDates.value?.[0]||'',until:filterDates.value?.[1]||'',tag:filterTag.value});records.clear();result.items.forEach(r=>records.set(r.id,r));
      return{...result,items:result.items.map(r=>({...r,title:r.content.title,date:r.content.date,endDate:r.content.endDate,category:t(r.content.category),location:r.content.location,status:t(r.content.status),visibility:t(r.visibility)})) as unknown as Row[]}},
    get:async id=>await coupleApi.detail(id) as unknown as Row,
  },
  actions:row=>{const record=records.get(row.id);if(!record?.mine)return[];return[
    ...(auth.can('couple:update')&&(record.kind!=='capsule'||record.lifecycle==='draft')?[h(ElButton,{link:true,class:'action-edit',onClick:()=>edit(record)},()=>t('编辑'))]:[]),
    ...(auth.can('couple:delete')?[h(ElButton,{link:true,type:'danger',class:'action-delete',onClick:()=>void remove(record)},()=>t('删除'))]:[])]},actionWidth:130,
})
// 使用公共忙碌状态与同样的删除确认交互
async function remove(record:CoupleRecord){await state.run('delete:'+record.id,async()=>{await ElMessageBox.confirm(t('确定删除“{0}”吗？',[record.content.title]),t('删除确认'),{type:'warning',confirmButtonText:t('删除'),cancelButtonText:t('取消')});await state.requests.remove(record.id);await state.saved()})}
// 复用公共删除确认并携带原修订号
state.requests.remove=async id=>{await coupleApi.remove(records.get(id)!);emit('changed');await refreshExtras()}
// 编辑重新获取版本 避免覆盖其他客户端修改
async function edit(row:CoupleRecord){try{editing.value=await coupleApi.detail(row.id);draft.value={...editing.value.content,revision:editing.value.revision};savedRecord.value=undefined;uploadFiles.value=[];state.editVisible.value=true;if(props.kind==='timeline')await references()}catch(e){ElMessage.error(String(e))}}
// 新建表单生成固定请求标识
watch(state.editVisible,visible=>{if(visible&&!editing.value){draft.value=newCoupleContent(props.kind);savedRecord.value=undefined;uploadFiles.value=[]}if(!visible)editing.value=null})
// 保存成功后逐个上传 图片失败保留已保存标识以便安全重试
async function save(){if(saving.value)return;saving.value=true;try{
  draft.value.date=draft.value.date||'';draft.value.endDate=draft.value.endDate||'';draft.value.relatedId=draft.value.relatedId||''
  let id=savedRecord.value
  if(!id){const result=await coupleApi.save(props.kind,draft.value,editing.value?.id);id=result.id;savedRecord.value=id}
  for(const item of uploadFiles.value)await coupleApi.upload(id,item.file,item.key)
  state.editVisible.value=false;await state.load();await refreshExtras();emit('changed');ElMessage.success(t('保存成功'))
}catch(e){ElMessage.error(String(e))}finally{saving.value=false}}
// 文件仅在保存后通过业务接口上传
function selectFiles(event:Event){const files=(event.target as HTMLInputElement).files;uploadFiles.value=Array.from(files||[]).map(file=>({file,key:crypto.randomUUID()}))}
// 私有附件使用带认证下载 不暴露存储键
async function preview(row:CoupleRecord){clearPreviews();for(const file of row.files){const blob=await coupleApi.file(file.id);previews.value.push({id:file.id,url:URL.createObjectURL(blob)})}}
// 关闭详情释放内存对象
function clearPreviews(){previews.value.forEach(p=>URL.revokeObjectURL(p.url));previews.value=[]}
watch(state.detailRecord,async row=>{detail.value=row as unknown as CoupleRecord|null;if(detail.value&&!v2)try{await preview(detail.value)}catch(e){ElMessage.error(String(e))}})
watch(state.detailVisible,visible=>{if(!visible)clearPreviews()})
onBeforeUnmount(clearPreviews)
// 分页读取经期日历只显示已获授权记录 统计接口仅返回本人数据
async function refreshExtras(){if(props.kind!=='period')return;try{stats.value=await coupleApi.statistics();calendarRows.value=await allCoupleRecords('period',Math.min(100,auth.settings?.maxPageSize||20))}catch(e){ElMessage.error(String(e))}}
void refreshExtras()
// 日历只用日期字符串比较 避免 UTC 转换偏移
function inPeriod(day:string){return calendarRows.value.filter(row=>row.content.date<=day&&(row.content.endDate||new Date().toLocaleDateString('sv-SE'))>=day).map(row=>row.mine?t('本人'):t('伴侣')).join(' ')}
const visibilityChoices=computed(()=>props.kind==='period'?['none','dates','detail']:props.kind==='memo'?['private']:['private','shared'])
const categories=computed(()=>props.kind==='anniversary'?['相识','恋爱','第一次约会','订婚','结婚','自定义']:['想去','想吃','想看','想做','自定义'])
const profileFields:{key:'taste'|'avoid'|'allergies'|'clothing'|'shoe'|'preferences'|'giftClues';label:string;max:number}[]=[{key:'taste',label:'口味',max:300},{key:'avoid',label:'忌口',max:300},{key:'allergies',label:'过敏信息',max:300},{key:'clothing',label:'衣服尺码',max:100},{key:'shoe',label:'鞋码',max:100},{key:'preferences',label:'喜好',max:500},{key:'giftClues',label:'礼物线索',max:500}]
const v2Categories:Record<string,string[]>={event:['约会','旅行','回家','自定义'],candidate:['餐厅','美食','约会活动'],mood:['开心','平静','疲惫','难过','焦虑','自定义'],checklist:['购物','旅行行李','家务','出门准备','自定义']}
</script>
<template>
  <ResourceList :state="state">
    <template #context>
      <el-form v-if="['timeline','mood'].includes(kind)" inline class="date-query"><el-form-item :label="t('日期范围')"><el-date-picker v-model="filterDates" type="daterange" value-format="YYYY-MM-DD"/></el-form-item><el-form-item :label="t('标签')"><el-input v-model="filterTag" maxlength="40" clearable/></el-form-item><el-button class="action-query" type="primary" @click="state.reset()">{{t('查询')}}</el-button><el-button class="action-reset" @click="filterDates=[];filterTag='';state.reset()">{{t('重置')}}</el-button></el-form>
      <CouplePicker v-if="kind==='candidate'"/>
      <el-alert v-if="kind==='profile'" :title="t('本人填写并共享的资料')" :description="t('可记录口味 忌口 过敏 衣服鞋码 喜好和礼物线索 私下备注请使用私密备注页')" :closable="false" />
      <el-alert v-if="kind==='memo'" :title="t('私密备注只有创建者可见')" :closable="false" />
      <template v-if="kind==='period'">
        <el-alert :title="t('估计不构成医疗诊断 不提供安全期判断')" :description="stats?.average?t('平均周期 {0} 天 下次经期估计 {1}',[stats.average,stats.estimatedDate]):t('数据不足或周期不规则 暂不预测')" :closable="false" />
        <el-calendar v-model="calendarMonth"><template #date-cell="{data}"><div class="calendar-day">{{data.day.slice(-2)}}<small>{{inPeriod(data.day)}}</small></div></template></el-calendar>
      </template>
    </template>
    <template #editor>
      <el-dialog v-model="state.editVisible.value" :title="t(title)" width="min(760px, 94vw)" :close-on-click-modal="!saving" :show-close="!saving" :close-on-press-escape="!saving" destroy-on-close>
        <el-form label-position="top" class="couple-form" :disabled="saving||!!savedRecord">
          <el-form-item :label="t(kind==='profile'?'昵称':'标题')"><el-input v-model="draft.title" maxlength="120" /></el-form-item>
          <el-form-item v-if="kind==='question'" :label="t('预设问题')"><el-select v-model="draft.title" filterable allow-create><el-option v-for="question in questions" :key="question" :value="question" :label="t(question)"/></el-select></el-form-item>
          <el-form-item :label="t('可见范围')"><el-select v-model="draft.visibility"><el-option v-for="value in visibilityChoices" :key="value" :value="value" :label="t(value)" /></el-select></el-form-item>
          <template v-if="kind==='profile'"><el-form-item v-for="field in profileFields" :key="field.key" :label="t(field.label)"><el-input v-model="draft[field.key]" :maxlength="field.max" /></el-form-item></template>
          <el-form-item v-if="['anniversary','wish'].includes(kind)" :label="t('分类')"><el-select v-model="draft.category" filterable allow-create><el-option v-for="value in categories" :key="value" :value="value" :label="t(value)" /></el-select></el-form-item>
          <el-form-item v-if="v2Categories[kind]" :label="t('分类')"><el-select v-model="draft.category" filterable allow-create><el-option v-for="value in v2Categories[kind]" :key="value" :value="value" :label="t(value)"/></el-select></el-form-item>
          <el-form-item v-if="kind==='event'" :label="t('全天')"><el-switch v-model="draft.allDay"/></el-form-item>
          <el-form-item v-if="kind==='event'" :label="t('邀请对方确认')"><el-switch v-model="draft.requireConfirmation"/></el-form-item>
          <el-alert v-if="kind==='event'" class="wide" :title="t('修改日程后需要重新确认 定时日程按所选时区显示提醒')" :closable="false"/>
          <el-form-item v-if="kind==='timeline'||kind==='event'&&!draft.allDay" :label="t('记录或开始时间')"><el-date-picker :model-value="draft.startsAtUtc?new Date(draft.startsAtUtc):null" type="datetime" @update:model-value="value=>draft.startsAtUtc=utc(value)"/></el-form-item>
          <el-form-item v-if="kind==='event'&&!draft.allDay" :label="t('结束时间')"><el-date-picker :model-value="draft.endsAtUtc?new Date(draft.endsAtUtc):null" type="datetime" @update:model-value="value=>draft.endsAtUtc=utc(value)"/></el-form-item>
          <el-form-item v-if="['event','timeline','candidate'].includes(kind)" :label="t('地点')"><el-input v-model="draft.location" maxlength="300"/></el-form-item>
          <el-form-item v-if="v2" :label="t('标签')"><el-select v-model="draft.tags" multiple filterable allow-create/></el-form-item>
          <el-form-item v-if="kind==='timeline'" :label="t('关联纪念日 日程或已完成心愿')"><el-select v-model="draft.relatedId" filterable remote clearable :loading="referenceLoading" :remote-method="references" @visible-change="value=>value&&references()"><el-option v-for="option in referenceOptions" :key="option.id" :value="option.id" :label="t(option.kind)+' · '+option.title"/><el-option v-if="referenceMore" value="__more" disabled><el-button link @click.stop="references(referenceKeyword,true)">{{t('加载更多')}}</el-button></el-option></el-select></el-form-item>
          <template v-if="['candidate','gift'].includes(kind)"><el-form-item :label="t('预算下限')"><el-input-number v-model="draft.minimumBudget" :min="0" :max="999999999" :precision="2"/></el-form-item><el-form-item :label="t('预算上限')"><el-input-number v-model="draft.maximumBudget" :min="0" :max="999999999" :precision="2"/></el-form-item><el-form-item :label="t('链接')"><el-input v-model="draft.link" maxlength="1000"/></el-form-item></template>
          <el-form-item v-if="kind==='candidate'" :label="t('收藏')"><el-switch v-model="draft.favorite"/></el-form-item>
          <template v-if="kind==='gift'"><el-alert class="wide" :title="t('未揭晓前仅本人可见 共同可见表示揭晓后的范围 目标日期独立于揭晓时间')" :closable="false"/><el-form-item :label="t('自动揭晓时间 留空则手动')"><el-date-picker :model-value="draft.revealAtUtc?new Date(draft.revealAtUtc):null" type="datetime" clearable @update:model-value="value=>draft.revealAtUtc=utc(value)"/></el-form-item><el-form-item :label="t('状态')"><el-select v-model="draft.status"><el-option v-for="v in ['todo','doing','done']" :key="v" :value="v" :label="t(v)"/></el-select></el-form-item></template>
          <template v-if="kind==='capsule'"><el-alert class="wide" :title="t('先保存草稿并上传图片 再在详情封存 封存后不可修改')" :closable="false"/><el-form-item :label="t('解锁时间')"><el-date-picker :model-value="draft.unlockAtUtc?new Date(draft.unlockAtUtc):null" type="datetime" @update:model-value="value=>draft.unlockAtUtc=utc(value)"/></el-form-item></template>
          <template v-if="kind==='album'"><el-form-item :label="t('按月生成')"><el-date-picker type="month" @update:model-value="value=>albumRange(value,'month')"/></el-form-item><el-form-item :label="t('按年生成')"><el-date-picker type="year" @update:model-value="value=>albumRange(value,'year')"/></el-form-item></template>
          <el-form-item v-if="kind==='birthday'" :label="t('农历生日')"><el-switch v-model="draft.lunar" /></el-form-item>
          <el-alert v-if="kind==='birthday'" class="wide" :title="t('农历转换支持1901至2099年 可选择闰月和特殊日期策略')" :closable="false" />
          <template v-if="kind==='birthday'&&draft.lunar">
            <el-form-item :label="t('农历月')"><el-input-number v-model="draft.month" :min="1" :max="12" /></el-form-item>
            <el-form-item :label="t('农历日')"><el-input-number v-model="draft.day" :min="1" :max="30" /></el-form-item>
            <el-form-item :label="t('闰月生日')"><el-switch v-model="draft.leapMonth" /></el-form-item>
            <el-form-item :label="t('当年没有对应闰月')"><el-select v-model="draft.leapPolicy"><el-option value="normal" :label="t('按普通月')" /><el-option value="skip" :label="t('跳过该年')" /></el-select></el-form-item>
          </template>
          <el-form-item v-if="['anniversary','birthday','period','wish','event','mood','gift','checklist','album'].includes(kind)&&!(kind==='birthday'&&draft.lunar)&&!(kind==='event'&&!draft.allDay)" :label="t(['wish','gift','checklist'].includes(kind)?'目标日期':'日期')"><el-date-picker v-model="draft.date" type="date" value-format="YYYY-MM-DD" /></el-form-item>
          <el-form-item v-if="kind==='period'||kind==='wish'&&draft.status==='done'||kind==='album'||kind==='event'&&draft.allDay" :label="t(kind==='wish'?'完成日期':'结束日期')"><el-date-picker v-model="draft.endDate" type="date" value-format="YYYY-MM-DD" /></el-form-item>
          <template v-if="kind==='anniversary'">
            <el-form-item :label="t('每年重复')"><el-switch v-model="draft.annual" /></el-form-item>
            <el-form-item :label="t('计时方式')"><el-select v-model="draft.counter"><el-option value="countup" :label="t('正计时')"/><el-option value="countdown" :label="t('倒计时')"/></el-select></el-form-item>
            <el-form-item :label="t('百天 千天 周年提醒')"><el-switch v-model="draft.milestones" /></el-form-item>
          </template>
          <el-form-item v-if="kind==='birthday'||kind==='anniversary'" :label="t('当年没有对应日期')"><el-select v-model="draft.shortPolicy"><el-option value="last" :label="t('当月最后一天')"/><el-option value="skip" :label="t('跳过该年')"/></el-select></el-form-item>
          <template v-if="kind==='period'">
            <el-form-item :label="t('经量')"><el-select v-model="draft.flow"><el-option v-for="v in ['light','medium','heavy']" :key="v" :value="v" :label="t(v)" /></el-select></el-form-item>
            <el-form-item :label="t('疼痛程度')"><el-input-number v-model="draft.pain" :min="0" :max="10" /></el-form-item>
            <el-form-item :label="t('心情')"><el-input v-model="draft.mood" maxlength="120" /></el-form-item>
          </template>
          <template v-if="kind==='wish'">
            <el-form-item :label="t('状态')"><el-select v-model="draft.status"><el-option v-for="v in ['todo','doing','done']" :key="v" :value="v" :label="t(v)" /></el-select></el-form-item>
            <el-form-item :label="t('优先级')"><el-input-number v-model="draft.priority" :min="1" :max="3" /></el-form-item>
            <el-form-item :label="t('链接')"><el-input v-model="draft.link" maxlength="1000" /></el-form-item>
          </template>
          <el-form-item class="wide" :label="t('备注')"><el-input v-model="draft.notes" type="textarea" :rows="4" :maxlength="kind==='mood'?300:4000" /></el-form-item>
          <template v-if="['anniversary','birthday','period','wish','event','gift','checklist'].includes(kind)">
            <el-form-item :label="t('启用提醒')"><el-switch v-model="draft.reminder" /></el-form-item>
            <el-form-item :label="t('同时提醒伴侣')"><el-switch v-model="draft.remindBoth" :disabled="kind==='gift'||['private','none'].includes(draft.visibility)" /></el-form-item>
            <el-form-item :label="t('提前天数 含0为当天')"><el-select v-model="draft.aheadDays" multiple filterable allow-create><el-option v-for="v in [0,1,3,7,14,30]" :key="v" :value="v" :label="String(v)" /></el-select></el-form-item>
            <el-form-item :label="t('提醒时间')"><el-time-select v-model="draft.reminderTime" start="00:00" step="00:15" end="23:45" /></el-form-item>
          </template>
          <el-form-item :label="t('时区')"><el-input v-model="draft.timeZone" maxlength="100" /></el-form-item>
          <el-form-item v-if="['wish','profile','timeline','capsule'].includes(kind)" :label="t(kind==='profile'?'头像':'照片')"><input type="file" accept="image/png,image/jpeg" :multiple="kind!=='profile'" @change="selectFiles" /></el-form-item>
          <CoupleMemories v-if="kind==='album'" class="wide" v-model:selected-ids="draft.selectedIds" :from="draft.date" :until="draft.endDate"/>
        </el-form>
        <el-alert v-if="savedRecord" :title="t('记录已保存 图片上传失败可直接重试保存')" type="info" :closable="false" />
        <template #footer><el-button :disabled="saving" @click="state.editVisible.value=false">{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="saving" @click="draft.aheadDays=draft.aheadDays.map(Number);save()">{{t('保存')}}</el-button></template>
      </el-dialog>
    </template>
    <template #detail-dialog>
      <el-dialog v-model="state.detailVisible.value" :title="detail?.content.title" width="min(760px, 94vw)">
        <CoupleEntryDetail v-if="detail&&v2" :key="detail.id" :record="detail" @changed="state.load()"/>
        <template v-if="detail&&!v2"><p>{{t(detail.visibility)}} · {{detail.content.date}} <span v-if="detail.content.endDate">— {{detail.content.endDate}}</span></p>
          <p v-if="detail.kind==='anniversary'">{{t(detail.content.counter==='countup'?'第 {0} 天':'剩余 {0} 天',[detail.content.counter==='countup'?detail.elapsedDays:detail.remainingDays])}}</p>
          <p v-if="detail.nextDate">{{t('下一次日期')}} {{detail.nextDate}} · {{t('剩余 {0} 天',[detail.remainingDays])}}</p>
          <p v-if="detail.kind==='period'&&detail.visibility!=='dates'">{{t('经量')}} {{t(detail.content.flow)}} · {{t('疼痛程度')}} {{detail.content.pain}} · {{detail.content.mood}}</p>
          <p v-if="detail.kind==='wish'">{{t(detail.content.category)}} · {{t(detail.content.status)}} · {{t('优先级')}} {{detail.content.priority}}</p>
          <template v-if="detail.kind==='profile'"><p v-for="field in profileFields" :key="field.key"><strong>{{t(field.label)}} </strong>{{detail.content[field.key]||'—'}}</p></template>
          <p class="notes">{{detail.content.notes}}</p><a v-if="detail.content.link" :href="detail.content.link" target="_blank" rel="noopener noreferrer">{{t('链接')}}</a>
          <div class="photos"><div v-for="photo in previews" :key="photo.id"><img :src="photo.url" :alt="t('照片')"/><el-button v-if="detail.mine&&auth.can('couple:update')" type="danger" link @click="coupleApi.removeFile(photo.id).then(()=>{previews=previews.filter(p=>p.id!==photo.id);emit('changed')}).catch(e=>ElMessage.error(String(e)))">{{t('删除')}}</el-button></div></div>
        </template>
      </el-dialog>
    </template>
  </ResourceList>
</template>
<style scoped>
.couple-form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 20px}.wide{grid-column:1/-1}.couple-form :deep(.el-select),.couple-form :deep(.el-date-editor){width:100%}.notes{white-space:pre-wrap;overflow-wrap:anywhere}.photos{display:flex;gap:12px;flex-wrap:wrap}.photos img{max-width:220px;max-height:220px;object-fit:contain}.calendar-day small{display:block;color:var(--el-color-danger)}:deep(.el-calendar-table .el-calendar-day){height:55px}@media(max-width:600px){.couple-form{grid-template-columns:1fr}.photos img{max-width:100%}}
</style>
