<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AvatarPicker from '@/components/Common/Files/AvatarPicker.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, h, ref, watch, onBeforeUnmount } from 'vue'
import { ElButton, ElMessage, ElMessageBox } from 'element-plus'
import { t } from '@/i18n'
import { useAuthStore } from '@/stores/auth'
import { coupleApi, allCoupleRecords, newCoupleContent, type CoupleRecord, type CoupleContent } from '@/api/Personal/Couple/couple'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import DictionarySelect from '@/components/Common/Resource/DictionarySelect.vue'
import { useCoupleDictionaries } from './dictionaries'
import CoupleEntryDetail from './CoupleEntryDetail.vue'
import CoupleMemories from './CoupleMemories.vue'
import CoupleProfileDetail from './CoupleProfileDetail.vue'

const props=defineProps<{kind:string;title:string;kinds?:string[]}>(), emit=defineEmits<{changed:[]}>(),auth=useAuthStore()
const kind=ref(props.kind), selectedId=ref(''), opened=ref<CoupleRecord|null>(null), opening=ref(false)
const hasProfile=ref(false),profileChecked=ref(props.kind!=='profile')
const kindNames:Record<string,string>={anniversary:'纪念日',birthday:'生日',event:'日程',wish:'心愿',gift:'礼物',profile:'个人档案',question:'自由问答',capsule:'时间胶囊'}
const avatarBusy=ref(false)
const rows=computed(()=>state.rows.value.map(row=>records.get(row.id)).filter((row):row is CoupleRecord=>!!row))
let detailVersion=0
async function toggleRecord(row:CoupleRecord){
  const version=++detailVersion
  if(selectedId.value===row.id){if(props.kind==='profile')return;selectedId.value='';opened.value=null;opening.value=false;return}
  selectedId.value=row.id;opened.value=null;opening.value=true
  try{const value=await coupleApi.detail(row.id);if(version===detailVersion)opened.value=value}
  catch(e){if(version===detailVersion)ElMessage.error(String(e))}
  finally{if(version===detailVersion)opening.value=false}
}
function chooseType(value:string){if(editing.value||savedRecord.value)return;kind.value=value;draft.value=newCoupleContent(value)}
const notifications=new Map<string,string>()
async function notify(row:CoupleRecord){if(!row.mine||row.readOnly||row.visibility!=='shared'||!auth.can('couple:respond'))return;await state.run('notify:'+row.id,async()=>{const key=notifications.get(row.id)||createUuid();notifications.set(row.id,key);await coupleApi.notify(row.id,key);notifications.delete(row.id);ElMessage.success(t('已通知对方'))})}
function addEyeRecord(){if((draft.value.eyeRecords?.length||0)>=100)return;(draft.value.eyeRecords??=[]).push({date:new Date().toLocaleDateString('sv-SE'),leftVision:'',rightVision:'',leftAstigmatism:null,rightAstigmatism:null})}
const draft=ref<CoupleContent>(newCoupleContent(props.kind)),editing=ref<CoupleRecord|null>(null),saving=ref(false),savedRecord=ref<string>()
const fileInput=ref<HTMLInputElement>()
const uploadFiles=ref<{file:File;key:string}[]>([]),previews=ref<{id:string;url:string}[]>([]),detail=ref<CoupleRecord|null>(null)
let extrasVersion=0,previewVersion=0
const stats=ref<{count:number;intervals:number[];average:number|null;estimatedDate:string}|null>(null),calendarMonth=ref(new Date())
const calendarRows=ref<CoupleRecord[]>([])
const v2=computed(()=>['event','gift','capsule','question','checklist','album'].includes(kind.value))
const { entries:dictionaryEntries,error:dictionaryError,label:dictionaryLabel }=useCoupleDictionaries()
const selectedQuestion=ref('')
function chooseQuestion(code:string){selectedQuestion.value=code;draft.value.notes=dictionaryLabel('question_preset',code)}
// 时间控件按浏览器本地时间输入 传输前明确转换为 UTC
function utc(value:unknown){return value?new Date(String(value)).toISOString():null}
// 月度和年度范围仍保存纯日期文本
function albumRange(value:unknown,unit:string){if(!value)return;const date=value instanceof Date?value:new Date(String(value));const year=date.getFullYear(),month=unit==='year'?0:date.getMonth();const end=new Date(year,unit==='year'?12:month+1,0);draft.value.date=`${year}-${String(month+1).padStart(2,'0')}-01`;draft.value.endDate=`${year}-${String(end.getMonth()+1).padStart(2,'0')}-${String(end.getDate()).padStart(2,'0')}`}
// 撤销分享时同步关闭伴侣提醒 避免私密开关与旧提醒状态冲突
watch(()=>draft.value.visibility,value=>{if(['private','none'].includes(value))draft.value.remindBoth=false})
const config:Module={resource:'couple-'+props.kind,title:props.title,description:'',group:'个人空间',fields:[],importable:false,
  queryFields:[...(props.kind==='profile'?[]:[{key:'title'}]),...(['profile','capsule'].includes(props.kind)?[]:[{key:'date'}]),...(props.kind==='question'?[{key:'creator'}]:[])],columns:[{key:'title',label:'标题',width:220},{key:'date',label:'日期',width:130},
    {key:'nextDate',label:'下一次日期',width:130},{key:'remainingDays',label:'剩余天数',width:100},{key:'visibility',label:'可见范围',width:140},{key:'status',label:'状态',width:120}]}
if(props.kind!=='wish')config.columns=config.columns.filter(c=>c.key!=='status')
if(props.kind==='profile')config.columns=config.columns.filter(c=>['title','visibility'].includes(c.key))
if(props.kind==='anniversary')config.columns.splice(3,0,{key:'elapsedDays',label:'在一起天数',width:110})
if(props.kind==='period')config.columns=[{key:'title',label:'标题',width:200},{key:'date',label:'开始日期',width:130},{key:'endDate',label:'结束日期',width:130},{key:'visibility',label:'可见范围',width:180}]
if(v2.value)config.columns=[{key:'title',label:'标题',width:230},{key:'date',label:'日期',width:140},{key:'category',label:'分类',width:120},{key:'location',label:'地点',width:180},{key:'visibility',label:'可见范围',width:160}]
if(props.kind==='wish')config.columns.splice(1,0,{key:'category',label:'分类',width:120})
if(props.kind==='question')config.columns=[{key:'title',label:'标题',width:220},{key:'notes',label:'问题内容',width:320},{key:'visibility',label:'可见范围',width:130},{key:'createdAt',label:'创建时间',format:'date',width:170}]
if(props.kind==='capsule')config.columns=[{key:'title',label:'标题',width:240},{key:'unlockAtUtc',label:'解锁时间',format:'date',width:180},{key:'lifecycle',label:'状态',width:120},{key:'visibility',label:'可见范围',width:130}]
if(props.kind==='album')config.columns=[{key:'title',label:'标题',width:240},{key:'date',label:'开始日期',width:140},{key:'endDate',label:'结束日期',width:140},{key:'visibility',label:'可见范围',width:130}]
if(props.kind==='gift')config.columns=[{key:'title',label:'标题',width:240},{key:'date',label:'目标日期',width:140},{key:'status',label:'状态',width:120},{key:'visibility',label:'可见范围',width:130}]
if(props.kind==='checklist')config.columns=config.columns.filter(column=>column.key!=='location')
const records=new Map<string,CoupleRecord>()
// 分享记录只提供查看按钮 本人记录才显示编辑与删除
const state:ReturnType<typeof useResourceList>=useResourceList(config,{
  organizationScope:false,
  appendPages:true,
  cell:(row,column)=>column.key==="category"?h("span",records.get(row.id)?.categoryName||dictionaryLabel(props.kind+"_category",String(row.category))):undefined,
  beforeReload:refreshExtras,
  canPermission:permission=>permission.startsWith('dictionary:couple_')?auth.can('couple:read'):auth.can(permission),
  format:(value,column)=>column.key==='visibility'?dictionaryLabel(props.kind==='period'?'period_visibility':'visibility',String(value)):column.key==='status'?dictionaryLabel('status',String(value)):column.key==='lifecycle'?dictionaryLabel('lifecycle',String(value)):column.key==='category'?dictionaryLabel(props.kind+'_category',String(value)):undefined,
  can:action=>action==='create'&&auth.can('couple:create')&&profileChecked.value&&!(props.kind==='profile'&&hasProfile.value)||action==='read'&&auth.can('couple:read'),
  requests:{fields:async()=>[
    {key:'title',label:'标题',type:'text',searchable:true,importable:false},
    ...(['profile','capsule'].includes(props.kind)?[]:[{key:'date',label:props.kind==='period'?'开始日期':'日期',type:'date' as const,searchable:true,importable:false}]),
    ...(props.kind==='question'?[{key:'creator',label:'创建人',type:'text' as const,searchable:true,importable:false,choices:[{value:'mine',label:'我创建的'},{value:'partner',label:'对方创建的'}]}]:[]),
    {key:'visibility',label:'可见范围',type:'text',dorp:'dictionary:couple_'+(props.kind==='period'?'period_visibility':'visibility'),searchable:true,importable:false},
    ...(['anniversary','wish','event','checklist'].includes(props.kind)?[{key:'category',label:'分类',type:'text' as const,dorp:'dictionary:couple_'+props.kind+'_category',searchable:true,importable:false}]:[]),
    ...(['wish','gift'].includes(props.kind)?[{key:'status',label:'状态',type:'text' as const,dorp:'dictionary:couple_status',searchable:true,importable:false}]:[]),
  ],
    page:async(q,signal)=>{const actor=auth.profile?.user.id;const result=await coupleApi.list(props.kinds?.join(',')||props.kind,q.page,q.pageSize,'',signal,q.filters);signal?.throwIfAborted();if(actor!==auth.profile?.user.id)throw new DOMException('账号已切换','AbortError');if(q.page===1)records.clear();result.items.forEach(r=>records.set(r.id,r));if(props.kind==='profile'){hasProfile.value=result.hasOwnProfile??true;profileChecked.value=true;}if(q.page===1&&opened.value&&!result.items.some(r=>r.id===opened.value?.id)){detailVersion++;opened.value=null;selectedId.value=''}
      return{...result,items:result.items.map(r=>({...r,title:r.content.title,date:r.content.date||(v2.value?(r.content.unlockAtUtc?new Date(r.content.unlockAtUtc).toLocaleDateString():r.createdAt?new Date(r.createdAt).toLocaleDateString():''):''),endDate:r.content.endDate,notes:r.content.notes,unlockAtUtc:r.content.unlockAtUtc,category:r.content.category,location:r.content.location,status:r.content.status,visibility:r.visibility})) as unknown as Row[]}},
    get:async id=>await coupleApi.detail(id) as unknown as Row,
  },
  actions:row=>{const record=records.get(row.id);if(!record||record.readOnly||!record.mine&&!['period','pregnancy'].includes(record.kind))return[];return[
    ...(auth.can('couple:update')&&(record.kind!=='capsule'||record.lifecycle==='draft')?[h(ElButton,{link:true,class:'action-edit',onClick:()=>edit(record)},()=>[h(AppIcon,{name:'edit',size:15}),t('编辑')])]:[]),
    ...(record.kind!=='profile'&&auth.can('couple:delete')?[h(ElButton,{link:true,type:'danger',class:'action-delete',onClick:()=>void remove(record)},()=>[h(AppIcon,{name:'delete',size:15}),t('删除')])]:[])]},actionWidth:130,
})
async function reloadOpened(){const id=selectedId.value,version=++detailVersion;await state.load();if(id&&version===detailVersion){try{const value=await coupleApi.detail(id);if(version===detailVersion)opened.value=value}catch(e){if(version===detailVersion)ElMessage.error(String(e))}}}
// 使用公共忙碌状态与同样的删除确认交互
async function remove(record:CoupleRecord){if(record.readOnly||!record.mine||!auth.can('couple:delete'))return;await state.run('delete:'+record.id,async()=>{await ElMessageBox.confirm(t('确定删除“{0}”吗？',[record.content.title]),t('删除确认'),{type:'warning',confirmButtonText:t('删除'),cancelButtonText:t('取消')});await state.requests.remove(record.id);await state.saved()})}
// 复用公共删除确认并携带原修订号
state.requests.remove=async id=>{await coupleApi.remove(records.get(id)!);emit('changed')}
// 编辑重新获取版本 避免覆盖其他客户端修改
async function edit(row:CoupleRecord){const version=++detailVersion;try{const value=await coupleApi.detail(row.id);if(version!==detailVersion||value.readOnly||!value.mine||!auth.can('couple:update'))return;editing.value=value;kind.value=value.kind;draft.value={...value.content,eyeRecords:value.content.eyeRecords?.map(eye=>({...eye})),revision:value.revision,clientRequestId:createUuid()};savedRecord.value=undefined;uploadFiles.value=[];state.editVisible.value=true}catch(e){if(version===detailVersion)ElMessage.error(String(e))}}
// 新建表单生成固定请求标识
watch(state.editVisible,visible=>{if(visible&&!editing.value){kind.value=props.kind;draft.value=newCoupleContent(kind.value);savedRecord.value=undefined;uploadFiles.value=[]}if(!visible){editing.value=null;selectedQuestion.value=''}})
// 保存成功后逐个上传 图片失败保留已保存标识以便安全重试
async function save(){if(saving.value||avatarBusy.value||!auth.can('couple:'+(editing.value?'update':'create')))return;saving.value=true;try{
  draft.value.aheadDays=draft.value.aheadDays.map(Number);draft.value.date=draft.value.date||'';draft.value.endDate=draft.value.endDate||'';
  let id=savedRecord.value
  if(!id){const result=await coupleApi.save(kind.value,draft.value,editing.value?.id);id=result.id;savedRecord.value=id}
  for(const item of uploadFiles.value)await coupleApi.upload(id,item.file,item.key)
  state.editVisible.value=false;detailVersion++;selectedId.value='';opened.value=null;await state.load();await refreshExtras();emit('changed');ElMessage.success(t('保存成功'))
}catch(e){ElMessage.error(String(e))}finally{saving.value=false}}
// 文件仅在保存后通过业务接口上传
function selectFiles(event:Event){const files=(event.target as HTMLInputElement).files;uploadFiles.value=Array.from(files||[]).map(file=>({file,key:createUuid()}))}
// 私有附件使用带认证下载 不暴露存储键
async function preview(row:CoupleRecord){clearPreviews();const version=previewVersion;for(const file of row.files){const blob=await coupleApi.file(file.id);if(version!==previewVersion)return;previews.value.push({id:file.id,url:URL.createObjectURL(blob)})}}
// 关闭详情释放内存对象
function clearPreviews(){previewVersion++;previews.value.forEach(p=>URL.revokeObjectURL(p.url));previews.value=[]}
watch(state.detailRecord,async row=>{detail.value=row as unknown as CoupleRecord|null;if(detail.value&&!v2.value&&props.kind!=='profile')try{await preview(detail.value)}catch(e){ElMessage.error(String(e))}})
watch(state.detailVisible,visible=>{if(!visible)clearPreviews()})
watch(rows,value=>{if(props.kind==='profile'&&!selectedId.value&&value.length)void toggleRecord(value.find(row=>row.mine)||value[0]!)})
watch(()=>auth.profile?.user.id,()=>{detailVersion++;extrasVersion++;records.clear();selectedId.value='';opened.value=null;editing.value=null;state.editVisible.value=false;hasProfile.value=false;profileChecked.value=props.kind!=='profile';notifications.clear();clearPreviews()})
onBeforeUnmount(()=>{detailVersion++;extrasVersion++;clearPreviews()})
// 分页读取经期日历只显示已获授权记录 统计接口仅返回本人数据
async function refreshExtras(){if(props.kind!=='period')return;const version=++extrasVersion;stats.value=null;calendarRows.value=[];try{const statistics=await coupleApi.statistics();if(version!==extrasVersion)return;const rows=await allCoupleRecords('period',Math.min(100,auth.settings?.maxPageSize||20));if(version!==extrasVersion)return;stats.value=statistics;calendarRows.value=rows}catch(e){if(version===extrasVersion)ElMessage.error(String(e))}}
// 日历只用日期字符串比较 避免 UTC 转换偏移
function inPeriod(day:string){return calendarRows.value.filter(row=>row.content.date<=day&&(row.content.endDate||new Date().toLocaleDateString('sv-SE'))>=day).map(row=>row.mine?t('本人'):t('伴侣')).join(' ')}
const profileFields:{key:'taste'|'avoid'|'allergies'|'clothing'|'shoe'|'preferences'|'giftClues';label:string;max:number}[]=[{key:'taste',label:'口味',max:300},{key:'avoid',label:'忌口',max:300},{key:'allergies',label:'过敏信息',max:300},{key:'clothing',label:'衣服尺码',max:100},{key:'shoe',label:'鞋码',max:100},{key:'preferences',label:'喜好',max:500},{key:'giftClues',label:'礼物线索',max:500}]
</script>
<template>
  <ResourceList :state="state" append-pages class="couple-record-list" :class="{'with-cycle-calendar':kind==='period'}">
    <template #records>
      <div class="space-records" v-loading="state.loading.value">
        <div v-if="props.kind==='profile'" class="record-tabs"><el-button v-for="row in rows" :key="row.id" :type="selectedId===row.id?'primary':'default'" @click="toggleRecord(row)"><AppIcon name="couple-profile" :size="16"/>{{t(row.mine?'我的档案':'对象档案')}}</el-button></div>
        <el-empty v-if="!rows.length&&!state.loading.value" :description="t('暂无记录')"/>
        <article v-for="row in rows" v-show="props.kind!=='profile'||selectedId===row.id||!selectedId" :key="row.id" class="space-record">
          <div class="record-main"><span class="record-symbol"><AppIcon :name="'couple-'+row.kind" :size="24"/></span><button class="record-summary" :aria-expanded="selectedId===row.id" @click="toggleRecord(row)"><strong>{{row.kind==='profile'?row.creatorName:row.content.title}}</strong><small>{{t(kindNames[row.kind]||row.kind)}} · {{row.content.date || (row.createdAt ? new Date(row.createdAt).toLocaleDateString() : '')}} <template v-if="row.remainingDays!==null"> · {{row.remainingDays}} {{t('天')}}</template></small><small v-if="row.kind==='question'">{{t('创建人')}}：{{row.creatorName}} · {{t(row.visibility==='private'?'仅自己':row.mine?'邀请对象回答':'邀请你回答')}}</small></button><AppIcon name="chevron" :size="16"/></div>
          <div class="record-actions"><el-button v-if="row.kind==='question'&&row.mine&&row.visibility==='shared'&&!row.readOnly&&auth.can('couple:respond')" type="primary" plain :disabled="!!state.busy.value" @click="notify(row)"><AppIcon name="mail" :size="15"/>{{t('通知对方回答')}}</el-button><el-button v-if="row.mine&&!row.readOnly&&auth.can('couple:update')&&(row.kind!=='capsule'||row.lifecycle==='draft')" type="warning" plain @click="edit(row)"><AppIcon name="edit" :size="15"/>{{t('编辑')}}</el-button><el-button v-if="row.kind!=='profile'&&row.mine&&!row.readOnly&&auth.can('couple:delete')" type="danger" plain @click="remove(row)"><AppIcon name="delete" :size="15"/>{{t('删除')}}</el-button></div>
          <div v-if="selectedId===row.id" class="record-expanded"><p v-if="opening">{{t('正在加载…')}}</p><CoupleProfileDetail v-else-if="opened?.kind==='profile'" :record="opened"/><CoupleEntryDetail v-else-if="opened" :record="opened" @changed="reloadOpened"/></div>
        </article>
      </div>
    </template>
    <template v-if="kind==='period'" #aside><section class="cycle-calendar"><div class="panel-caption"><span>{{t('生理周期')}}</span><small>{{t('已记录的日期会在月历中标记')}}</small></div><el-calendar v-model="calendarMonth"><template #date-cell="{data}"><div class="calendar-day" :class="{'has-record':inPeriod(data.day)}">{{data.day.slice(-2)}}<small>{{inPeriod(data.day)}}</small></div></template></el-calendar></section></template>
    <template #context>
      <el-alert v-if="dictionaryError" :title="dictionaryError" type="error" :closable="false"/>
      <el-alert v-if="kind==='profile'" :title="t('本人填写并共享的资料')" :description="t('可设置档案头像，记录口味、忌口、过敏、尺码、喜好和礼物线索')" :closable="false" />
      <template v-if="kind==='period'">
        <el-alert :title="t('估计不构成医疗诊断 不提供安全期判断')" :description="stats?.average?t('平均周期 {0} 天 下次经期估计 {1}',[stats.average,stats.estimatedDate]):t('数据不足或周期不规则 暂不预测')" :closable="false" />
      </template>
    </template>
    <template #editor>
      <el-dialog v-model="state.editVisible.value" :title="t(title)" width="min(760px, 94vw)" :close-on-click-modal="!saving" :show-close="!saving" :close-on-press-escape="!saving" destroy-on-close>
        <div v-if="props.kinds && !editing" class="record-tabs"><el-button v-for="option in props.kinds" :key="option" :type="kind===option?'primary':'default'" :disabled="saving||!!savedRecord" @click="chooseType(option)"><AppIcon :name="'couple-'+option" :size="16"/>{{t(kindNames[option]||option)}}</el-button></div>
        <el-form label-position="left" label-width="120px" class="couple-form" :disabled="saving||!!savedRecord">
          <el-form-item v-if="kind!=='profile'" :label="t('标题')"><el-input v-model="draft.title" maxlength="120" /></el-form-item>
          <el-form-item v-if="kind==='question'" :label="t('预设问题')"><DictionarySelect :model-value="selectedQuestion" type="couple_question_preset" @update:model-value="chooseQuestion"/></el-form-item>
          <el-form-item v-if="kind==='question'" :label="t('可见范围')"><DictionarySelect v-model="draft.visibility" type="couple_visibility"/></el-form-item>
          <el-form-item v-if="kind==='profile'" :label="t('头像')"><AvatarPicker :model-value="draft.avatarData || ''" @update:model-value="value=>draft.avatarData=value || ''" @busy="value=>avatarBusy=value" :disabled="saving"/></el-form-item><template v-if="kind==='profile'"><el-form-item v-for="field in profileFields" :key="field.key" :label="t(field.label)"><el-input v-model="draft[field.key]" :maxlength="field.max" /></el-form-item></template>
          <section v-if="kind==='profile'" class="wide eye-history"><h3>{{t('左右眼检查记录')}}</h3><p>{{t('视力按检查单原样填写，散光单位为屈光度 D。')}}</p><div v-for="(eye,index) in draft.eyeRecords" :key="index" class="eye-record"><el-date-picker v-model="eye.date" type="date" value-format="YYYY-MM-DD"/><el-button type="danger" text @click="draft.eyeRecords?.splice(index,1)"><AppIcon name="delete" :size="16"/>{{t('删除检查记录')}}</el-button><div class="eye-grid"><span>{{t('项目')}}</span><span>{{t('左眼')}}</span><span>{{t('右眼')}}</span><span>{{t('视力')}}</span><el-input v-model="eye.leftVision" maxlength="20"/><el-input v-model="eye.rightVision" maxlength="20"/><span>{{t('散光 D')}}</span><el-input-number v-model="eye.leftAstigmatism" :precision="2"/><el-input-number v-model="eye.rightAstigmatism" :precision="2"/></div></div><el-button type="success" plain @click="addEyeRecord"><AppIcon name="plus" :size="16"/>{{t('添加检查记录')}}</el-button></section>
          <el-form-item v-if="['anniversary','wish'].includes(kind)" :label="t('分类')"><DictionarySelect v-model="draft.category" :type="'couple_'+kind+'_category'"/></el-form-item>
          <el-form-item v-if="['event','checklist'].includes(kind)" :label="t('分类')"><DictionarySelect v-model="draft.category" :type="'couple_'+kind+'_category'"/></el-form-item>
          <el-form-item v-if="kind==='event'" :label="t('全天')"><el-switch v-model="draft.allDay"/></el-form-item>
          <el-form-item v-if="kind==='event'" :label="t('邀请对方确认')"><el-switch v-model="draft.requireConfirmation"/></el-form-item>
          <el-alert v-if="kind==='event'" class="wide" :title="t('修改日程后需要重新确认 提醒时间与当前设备时间一致')" :closable="false"/>
          <el-form-item v-if="kind==='event'&&!draft.allDay" :label="t('记录或开始时间')"><el-date-picker :model-value="draft.startsAtUtc?new Date(draft.startsAtUtc):null" type="datetime" @update:model-value="(value: unknown)=>draft.startsAtUtc=utc(value)"/></el-form-item>
          <el-form-item v-if="kind==='event'&&!draft.allDay" :label="t('结束时间')"><el-date-picker :model-value="draft.endsAtUtc?new Date(draft.endsAtUtc):null" type="datetime" @update:model-value="(value: unknown)=>draft.endsAtUtc=utc(value)"/></el-form-item>
          <el-form-item v-if="kind==='event'" :label="t('地点')"><el-input v-model="draft.location" maxlength="300"/></el-form-item>
          <template v-if="kind==='gift'"><el-form-item :label="t('预算下限')"><el-input-number v-model="draft.minimumBudget" :min="0" :max="999999999" :precision="2"/></el-form-item><el-form-item :label="t('预算上限')"><el-input-number v-model="draft.maximumBudget" :min="0" :max="999999999" :precision="2"/></el-form-item><el-form-item :label="t('链接')"><el-input v-model="draft.link" maxlength="1000"/></el-form-item></template>
          <template v-if="kind==='gift'"><el-alert class="wide" :title="t('未揭晓前仅本人可见 共同可见表示揭晓后的范围 目标日期独立于揭晓时间')" :closable="false"/><el-form-item :label="t('自动揭晓时间 留空则手动')"><el-date-picker :model-value="draft.revealAtUtc?new Date(draft.revealAtUtc):null" type="datetime" clearable @update:model-value="(value: unknown)=>draft.revealAtUtc=utc(value)"/></el-form-item><el-form-item :label="t('状态')"><DictionarySelect v-model="draft.status" type="couple_status"/></el-form-item></template>
          <template v-if="kind==='capsule'"><el-alert class="wide" :title="t('先保存草稿并上传图片 再在详情封存 封存后不可修改')" :closable="false"/><el-form-item :label="t('解锁时间')"><el-date-picker :model-value="draft.unlockAtUtc?new Date(draft.unlockAtUtc):null" type="datetime" @update:model-value="(value: unknown)=>draft.unlockAtUtc=utc(value)"/></el-form-item></template>
          <template v-if="kind==='album'"><el-form-item :label="t('按月生成')"><el-date-picker type="month" @update:model-value="(value: unknown)=>albumRange(value,'month')"/></el-form-item><el-form-item :label="t('按年生成')"><el-date-picker type="year" @update:model-value="(value: unknown)=>albumRange(value,'year')"/></el-form-item></template>
          <el-form-item v-if="kind==='birthday'" :label="t('农历生日')"><el-switch v-model="draft.lunar" /></el-form-item>
          <el-alert v-if="kind==='birthday'" class="wide" :title="t('农历转换支持1901至2099年 可选择闰月和特殊日期策略')" :closable="false" />
          <template v-if="kind==='birthday'&&draft.lunar">
            <el-form-item :label="t('农历月')"><el-input-number v-model="draft.month" :min="1" :max="12" /></el-form-item>
            <el-form-item :label="t('农历日')"><el-input-number v-model="draft.day" :min="1" :max="30" /></el-form-item>
            <el-form-item :label="t('闰月生日')"><el-switch v-model="draft.leapMonth" /></el-form-item>
            <el-form-item :label="t('当年没有对应闰月')"><DictionarySelect v-model="draft.leapPolicy" type="couple_leap_policy"/></el-form-item>
          </template>
          <el-form-item v-if="['anniversary','birthday','period','wish','event','gift','checklist','album'].includes(kind)&&!(kind==='birthday'&&draft.lunar)&&!(kind==='event'&&!draft.allDay)" :label="t(['wish','gift','checklist'].includes(kind)?'目标日期':'日期')"><el-date-picker v-model="draft.date" type="date" value-format="YYYY-MM-DD" /></el-form-item>
          <el-form-item v-if="kind==='period'||kind==='wish'&&draft.status==='done'||kind==='album'||kind==='event'&&draft.allDay" :label="t(kind==='wish'?'完成日期':'结束日期')"><el-date-picker v-model="draft.endDate" type="date" value-format="YYYY-MM-DD" /></el-form-item>
          <template v-if="kind==='anniversary'">
            <el-form-item :label="t('每年重复')"><el-switch v-model="draft.annual" /></el-form-item>
            <el-form-item :label="t('计时方式')"><DictionarySelect v-model="draft.counter" type="couple_counter"/></el-form-item>
            <el-form-item :label="t('百天 千天 周年提醒')"><el-switch v-model="draft.milestones" /></el-form-item>
          </template>
          <el-form-item v-if="kind==='birthday'||kind==='anniversary'" :label="t('当年没有对应日期')"><DictionarySelect v-model="draft.shortPolicy" type="couple_short_policy"/></el-form-item>
          <template v-if="kind==='period'">
            <el-form-item :label="t('经量')"><DictionarySelect v-model="draft.flow" type="couple_flow"/></el-form-item>
            <el-form-item :label="t('疼痛程度')"><el-input-number v-model="draft.pain" :min="0" :max="10" /></el-form-item>
            <el-form-item :label="t('心情')"><DictionarySelect v-model="draft.mood" type="couple_mood" /></el-form-item>
          </template>
          <template v-if="kind==='wish'">
            <el-form-item :label="t('状态')"><DictionarySelect v-model="draft.status" type="couple_status"/></el-form-item>
            <el-form-item :label="t('优先级')"><DictionarySelect :model-value="String(draft.priority)" type="couple_priority" @update:model-value="(value: unknown)=>draft.priority=Number(value)"/></el-form-item>
            <el-form-item :label="t('链接')"><el-input v-model="draft.link" maxlength="1000" /></el-form-item>
          </template>
          <el-form-item class="wide" :label="t(kind==='question'?'问题内容':kind==='gift'?'准备事项':kind==='capsule'?'正文':'备注')"><el-input v-model="draft.notes" type="textarea" :rows="kind==='capsule'?12:4" maxlength="4000" /></el-form-item>
          <template v-if="['anniversary','birthday','period','wish','event','gift','checklist'].includes(kind)">
            <el-form-item :label="t('启用提醒')"><el-switch v-model="draft.reminder" /></el-form-item>
            <el-form-item :label="t('同时提醒伴侣')"><el-switch v-model="draft.remindBoth" :disabled="kind==='gift'||['private','none'].includes(draft.visibility)" /></el-form-item>
            <el-form-item :label="t('提前天数 含0为当天')"><el-select v-model="draft.aheadDays" multiple filterable allow-create><el-option v-for="option in dictionaryEntries.reminder_ahead||[]" :key="option.code" :value="Number(option.code)" :label="option.name"/></el-select></el-form-item>
            <el-form-item :label="t('提醒时间')"><el-time-select v-model="draft.reminderTime" start="00:00" step="00:15" end="23:45" /></el-form-item>
          </template>
          <el-form-item v-if="['wish','capsule'].includes(kind)" :label="t('照片')"><div class="photo-picker"><input ref="fileInput" type="file" accept="image/png,image/jpeg" multiple hidden @change="selectFiles"/><el-button @click="fileInput?.click()"><AppIcon name="arrow" :size="16" />{{t('选择照片')}}</el-button><small>{{uploadFiles.map(item=>item.file.name).join('、')||t('尚未选择照片')}}</small></div></el-form-item>
          <CoupleMemories v-if="kind==='album'" class="wide" v-model:selected-ids="draft.selectedIds" :from="draft.date" :until="draft.endDate"/>
        </el-form>
        <el-alert v-if="savedRecord" :title="t('记录已保存 图片上传失败可直接重试保存')" type="info" :closable="false" />
        <template #footer><el-button class="action-close" :disabled="saving" @click="state.editVisible.value=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="saving" :disabled="avatarBusy" @click="save"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template>
      </el-dialog>
    </template>
    <template #detail-dialog>
      <el-dialog v-model="state.detailVisible.value" :title="detail?.content.title" width="min(760px, 94vw)">
        <CoupleEntryDetail v-if="detail&&v2" :key="detail.id" :record="detail" @changed="state.load()"/>
        <template v-if="detail&&!v2"><p>{{dictionaryLabel(kind==='period'?'period_visibility':'visibility',detail.visibility)}} · {{detail.content.date}} <span v-if="detail.content.endDate">— {{detail.content.endDate}}</span></p>
          <p v-if="detail.kind==='anniversary'">{{t(detail.content.counter==='countup'?'第 {0} 天':'剩余 {0} 天',[detail.content.counter==='countup'?detail.elapsedDays:detail.remainingDays])}}</p>
          <p v-if="detail.nextDate">{{t('下一次日期')}} {{detail.nextDate}} · {{t('剩余 {0} 天',[detail.remainingDays])}}</p>
          <p v-if="detail.kind==='period'&&detail.visibility!=='dates'">{{t('经量')}} {{dictionaryLabel('flow',detail.content.flow)}} · {{t('疼痛程度')}} {{detail.content.pain}} · {{dictionaryLabel('mood',detail.content.mood)}}</p>
          <p v-if="detail.kind==='wish'">{{dictionaryLabel(kind+'_category',detail.content.category)}} · {{dictionaryLabel('status',detail.content.status)}} · {{t('优先级')}} {{dictionaryLabel('priority',String(detail.content.priority))}}</p>
          <template v-if="detail.kind==='profile'"><p v-for="field in profileFields" :key="field.key"><strong>{{t(field.label)}} </strong>{{detail.content[field.key]||'—'}}</p></template>
          <p class="notes">{{detail.content.notes}}</p><a v-if="detail.content.link" :href="detail.content.link" target="_blank" rel="noopener noreferrer">{{t('链接')}}</a>
          <div v-if="kind!=='profile'" class="photos"><div v-for="photo in previews" :key="photo.id"><el-image :src="photo.url" :preview-src-list="previews.map(item=>item.url)" preview-teleported fit="contain" style="width:180px;height:150px"/><el-button class="action-delete" v-if="detail.mine&&auth.can('couple:update')" type="danger" link @click="coupleApi.removeFile(photo.id).then(()=>{previews=previews.filter(p=>p.id!==photo.id);emit('changed')}).catch(e=>ElMessage.error(String(e)))"><AppIcon name="delete" :size="16" />{{t('删除')}}</el-button></div></div>
        </template>
      </el-dialog>
    </template>
  </ResourceList>
</template>
<style scoped>
.space-records{overflow:auto;flex:1;min-height:200px;padding:12px;background:#f5f8f5}.space-record{background:var(--el-bg-color);border:1px solid #e4ece6;border-radius:16px;padding:20px;margin-bottom:12px}.record-main{display:flex;align-items:center;gap:14px}.record-symbol{display:grid;place-items:center;width:46px;height:46px;border-radius:14px;background:#edf4ed;color:#5a8065;flex:none}.record-summary{border:0;background:none;display:grid;gap:7px;text-align:left;flex:1;min-width:0;cursor:pointer;color:var(--el-text-color-primary)}.record-summary strong{font-size:16px;overflow-wrap:anywhere}.record-summary small{color:#7c8d81}.record-actions{display:flex;justify-content:flex-end;gap:8px;flex-wrap:wrap;margin-top:14px}.record-actions .el-button{margin:0}.record-expanded{border-top:1px solid #e7eee8;padding-top:18px;margin-top:18px}.record-tabs{display:flex;gap:8px;margin:0 0 16px;flex-wrap:wrap}.eye-record{padding:12px;background:#f5f8f5;border-radius:12px;margin-bottom:12px}.eye-grid{display:grid;grid-template-columns:80px minmax(0,1fr) minmax(0,1fr);gap:10px;align-items:center;margin:12px 0}.eye-grid :deep(.el-input-number){width:100%}.eye-history p{color:#7c8d81;font-size:12px}

.couple-form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 20px}.wide{grid-column:1/-1}.couple-form :deep(.el-select),.couple-form :deep(.el-date-editor){width:100%}.notes{white-space:pre-wrap;overflow-wrap:anywhere}.photos{display:flex;gap:12px;flex-wrap:wrap}.photos img{max-width:220px;max-height:220px;object-fit:contain}.calendar-day small{display:block;color:var(--el-color-danger)}:deep(.el-calendar-table .el-calendar-day){height:55px}

.couple-record-list{flex:1;min-height:0;display:flex;flex-direction:column}.couple-record-list :deep(.resource-body){flex:1;min-height:0}.couple-record-list :deep(.resource-table-card){display:flex;flex-direction:column;min-height:0;overflow:hidden}.couple-record-list :deep(.virtual-table){flex:1;min-height:240px}.couple-record-list :deep(.table-footer){margin-top:auto;flex-shrink:0}.couple-record-list :deep(.el-alert){margin:0 0 14px}.with-cycle-calendar :deep(.resource-body.with-tree){display:grid;grid-template-columns:minmax(420px,.95fr) minmax(480px,1.15fr);gap:20px}.cycle-calendar{background:var(--el-bg-color);border:1px solid var(--el-border-color-light);border-radius:16px;padding:18px;min-height:0;overflow:auto}.panel-caption{display:grid;gap:7px;padding:4px 0 12px}.panel-caption span{font-size:16px;font-weight:600}.panel-caption small{color:var(--el-text-color-secondary)}.cycle-calendar :deep(.el-calendar){--el-calendar-cell-width:58px}.cycle-calendar :deep(.el-calendar-table .el-calendar-day){height:58px}.calendar-day{height:100%;border-radius:8px;padding:3px}.calendar-day.has-record{background:var(--el-color-danger-light-9)}.calendar-day small{font-size:10px;margin-top:5px}.couple-form :deep(.el-form-item__label){font-weight:500}.couple-form :deep(.el-input__wrapper),.couple-form :deep(.el-select__wrapper){border-radius:8px}
.photo-picker{display:flex;align-items:center;gap:12px;min-width:0}.photo-picker small{font-size:12px;color:var(--el-text-color-secondary);overflow-wrap:anywhere}
@media(max-width:1100px){.with-cycle-calendar :deep(.resource-body.with-tree){grid-template-columns:minmax(0,1fr);overflow:auto}.cycle-calendar{min-height:360px}}
@media(max-width:600px){.couple-form{grid-template-columns:minmax(0,1fr)}.photo-picker{flex-wrap:wrap}}
</style>
