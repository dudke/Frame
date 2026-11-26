<!--
页面路由 /personal/couple/album
页面路由 /personal/couple/calendar
页面路由 /personal/couple/calendar
页面路由 /personal/couple/calendar
页面路由 /personal/couple/capsule
页面路由 /personal/couple/plans
页面路由 /personal/couple/calendar
页面路由 /personal/couple/plans
页面路由 /personal/couple/home
页面路由 /personal/couple/profile
页面路由 /personal/couple/period
页面路由 /personal/couple/profile
页面路由 /personal/couple/question
页面路由 /personal/couple/reminders
页面路由 /personal/couple/plans
-->
<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import { coupleApi, allCoupleRecords, type CoupleHome, type CoupleRecord } from '@/api/Personal/Couple/couple'
import AvatarPreview from '@/components/Common/Files/AvatarPreview.vue'
import CoupleRecords from '@/views/Personal/Couple/Shared/CoupleRecords.vue'
import CoupleReminders from '@/views/Personal/Couple/Shared/CoupleReminders.vue'
import CoupleCalendar from '@/views/Personal/Couple/Shared/CoupleCalendar.vue'
import { t } from '@/i18n'
import { coupleSections } from '@/views/Personal/Couple/Shared/sections'

const props=defineProps<{section:string}>()
const tab=computed(()=>props.section)
const pageTitle=computed(()=>coupleSections.find(item=>item.section===props.section)?.title||'共享空间')
const auth=useAuthStore(),home=ref<CoupleHome|null>(null),loading=ref(false),error=ref(''),busy=ref(false)
const invitations=ref(false),selectedUser=ref(''),togetherDate=ref(''),requestId=ref(createUuid()),users=ref<{id:string;name:string;userName:string;organizations:string[]}[]>([])
const sections=coupleSections.filter(item=>!['home','calendar','reminders'].includes(item.section)).map(item=>({kind:item.section,title:item.title}))
const upcoming=ref<CoupleRecord[]>([]),wishes=ref<CoupleRecord[]>([]),todayRecords=ref<CoupleRecord[]>([])
const participants=computed(()=>home.value?.pair?[{id:home.value.pair.firstUserId,name:home.value.pair.firstName,avatar:home.value.pair.firstAvatar},{id:home.value.pair.secondUserId,name:home.value.pair.secondName,avatar:home.value.pair.secondAvatar}]:[{id:home.value?.userId||'',name:home.value?.selfName||'',avatar:home.value?.selfAvatar||''}])
const single=computed(()=>selectedOrganizationIds.value.length===1)
// 双方按关系保存的日历时区计算当天 起始当天计为第一天
const togetherDays=computed(()=>{const pair=home.value?.pair;if(!pair)return null;const zone=pair.timeZone;let today:number
  if(/^[+-]/.test(zone)){const shifted=new Date(Date.now()+Number(zone)*3600000);today=Date.UTC(shifted.getUTCFullYear(),shifted.getUTCMonth(),shifted.getUTCDate())}
  else{const parts=new Intl.DateTimeFormat('en-US',{timeZone:zone,year:'numeric',month:'numeric',day:'numeric'}).formatToParts(new Date());const value=(type:string)=>Number(parts.find(p=>p.type===type)?.value);today=Date.UTC(value('year'),value('month')-1,value('day'))}
  return Math.floor((today-Date.parse(pair.togetherDate+'T00:00:00Z'))/86400000)+1})
let generation=0
// 组织切换清空所有旧数据 请求完成后也必须核对读取代次
async function load(){const current=++generation;home.value=null;upcoming.value=[];wishes.value=[];todayRecords.value=[];if(!single.value){loading.value=false;return}loading.value=true;error.value='';try{
  const result=await coupleApi.home();if(current!==generation)return;home.value=result
  if(props.section!=='home')return
  const pageSize=Math.min(100,auth.settings?.maxPageSize||20)
  const [anniversaries,birthdays,wish,event]=await Promise.all([allCoupleRecords('anniversary',pageSize),allCoupleRecords('birthday',pageSize),allCoupleRecords('wish',pageSize),allCoupleRecords('event',pageSize)])
  if(current!==generation)return
  upcoming.value=[...anniversaries,...birthdays].filter(r=>r.nextDate).sort((a,b)=>a.nextDate.localeCompare(b.nextDate)).slice(0,6)
  wishes.value=wish.filter(r=>r.content.status!=='done').sort((a,b)=>a.content.priority-b.content.priority).slice(0,6)
  todayRecords.value=[...anniversaries,...birthdays,...wish,...event].filter(r=>r.remainingDays===0)
}catch(e){if(current===generation)error.value=String(e)}finally{if(current===generation)loading.value=false}}
// 用户选项使用邀请业务权限与现有账号目录
async function searchUsers(keyword:string){try{users.value=await coupleApi.users(keyword)}catch(e){ElMessage.error(String(e))}}
// 表单重开生成新键 同次失败重试复用原键
async function openInvitation(){invitations.value=true;requestId.value=createUuid();await searchUsers('')}
// 关系变更明确二次确认 解绑立即清空页面内容
async function relationship(id:string,action:string){if(busy.value)return;try{await ElMessageBox.confirm(t(action==='unbind'?'解除绑定后双方立即失去对方私人数据访问权限 历史共同数据不向新伴侣开放 是否继续':'确认此邀请操作'),t('操作确认'),{type:'warning',confirmButtonText:t('确定'),cancelButtonText:t('取消')});busy.value=true;await coupleApi.relation(id,action);await load()}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
// 邀请失败保留请求键 防止重复提交
async function invite(){if(busy.value)return;busy.value=true;try{await coupleApi.invite({userId:selectedUser.value,togetherDate:togetherDate.value,clientRequestId:requestId.value,source:'web',timeZone:Intl.DateTimeFormat().resolvedOptions().timeZone||'+8'});invitations.value=false;await load()}catch(e){ElMessage.error(String(e))}finally{busy.value=false}}
// 更正在一起日期与其他资料编辑使用相同按钮权限
async function changeTogether(){if(!home.value?.pair||busy.value)return;try{const result=await ElMessageBox.prompt(t('在一起日期'),t('编辑'),{inputValue:home.value.pair.togetherDate,inputPattern:/^\d{4}-\d{2}-\d{2}$/,inputErrorMessage:t('日期格式 YYYY-MM-DD')});busy.value=true;await coupleApi.together(home.value.pair.id,result.value);await load()}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
function refreshAccountAvatar(){if(props.section==='home')void load()}
window.addEventListener('frame:profile-updated',refreshAccountAvatar)
watch(()=>[selectedOrganizationIds.value.join(','),props.section].join('|'),()=>{invitations.value=false;void load()},{immediate:true})
onBeforeUnmount(()=>{generation++;window.removeEventListener('frame:profile-updated',refreshAccountAvatar)})
</script>
<template>
  <section class="couple-space page-list-layout" :class="{'is-home':tab==='home'}" v-loading="loading">
    <header class="space-heading"><div><h1>{{t(pageTitle)}}</h1><p v-if="tab==='home'">{{t('在一起当天为第1天 第N天为开始日期加N减1天')}}</p></div><RefreshButton v-if="tab==='home'" class="action-refresh" :loading="loading" @click="load" label="刷新" /></header>
    <el-alert v-if="!single" :title="t('请先选择一个组织再执行此操作')" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <template v-if="single&&home">
      <div v-if="tab==='home'" class="home-grid">
        <el-card class="relationship"><h2>{{home.pair?t('在一起第 {0} 天',[togetherDays]):t('一个人也可以先记录美好')}}</h2>
          <p v-if="home.pair">{{home.pair.firstName}} ♥ {{home.pair.secondName}} · {{home.pair.togetherDate}}</p>
          <el-button v-if="home.pair&&auth.can('couple:update')" class="action-edit" link @click="changeTogether"><AppIcon name="edit" :size="16" />{{t('编辑在一起日期')}}</el-button>
          <div class="profiles"><div v-for="person in participants" :key="person.id"><AvatarPreview :src="person.avatar" :name="person.name" :size="72"/><strong>{{person.name}}</strong><small>{{t(person.id===home.userId?'本人':'伴侣')}}</small></div></div>
          <el-button v-if="!home.pair&&auth.can('couple:invite')" class="action-create" type="primary" :disabled="busy" @click="openInvitation"><AppIcon name="arrow" :size="16" />{{t('邀请伴侣')}}</el-button>
          <el-button v-if="home.pair&&auth.can('couple:unbind')" type="danger" :loading="busy" @click="relationship(home!.pair!.id,'unbind')"><AppIcon name="arrow" :size="16" />{{t('解除绑定')}}</el-button>
          <div v-for="invitation in home.invites" :key="invitation.id" class="invitation"><p>{{t('待处理邀请')}} · {{invitation.firstName}} → {{invitation.secondName}} · {{t('有效期至')}} {{new Date(invitation.expiresAt).toLocaleString()}}</p>
            <el-button v-if="invitation.secondUserId===home.userId&&auth.can('couple:invite')" class="action-save" type="primary" :loading="busy" @click="relationship(invitation.id,'accept')"><AppIcon name="check" :size="16" />{{t('接受')}}</el-button>
            <el-button class="action-delete" v-if="auth.can('couple:invite')" :disabled="busy" @click="relationship(invitation.id,'revoke')"><AppIcon name="delete" :size="16" />{{t('撤销或拒绝')}}</el-button>
          </div>
        </el-card>
        <el-card class="summary-card"><h3>{{t('最近纪念日和生日')}}</h3><el-empty v-if="!upcoming.length" :description="t('暂无记录')"/><div v-for="row in upcoming" :key="row.id" class="summary-row milestone-row"><div class="date-badge"><strong>{{row.nextDate.slice(8)}}</strong><small>{{row.nextDate.slice(5,7)}} {{t('月')}}</small></div><div class="summary-copy"><strong>{{row.content.title}}</strong><small>{{row.nextDate}}</small></div><span class="countdown-badge">{{t('剩余 {0} 天',[row.remainingDays])}}</span></div></el-card>
        <el-card class="summary-card"><h3>{{t('待完成心愿')}}</h3><el-empty v-if="!wishes.length" :description="t('暂无记录')"/><div v-for="row in wishes" :key="row.id" class="summary-row"><span>{{row.content.title}}</span><span>{{row.content.date}} · {{t(row.content.status)}}</span></div></el-card>
        <el-card class="summary-card"><h3>{{t('当天待办提醒')}}</h3><el-empty v-if="!todayRecords.length" :description="t('暂无记录')"/><div v-for="row in todayRecords" :key="row.id" class="summary-row">{{row.content.title}}</div></el-card>
      </div>
      <template v-for="section in sections" :key="section.kind"><CoupleRecords v-if="tab===section.kind" :key="section.kind" :kind="section.kind" :title="section.title" @changed="load"/></template>
      <CoupleCalendar v-if="tab==='calendar'"/>
      <CoupleReminders v-if="tab==='reminders'" :enabled="home.schedulerEnabled"/>
    </template>
    <el-dialog v-model="invitations" :title="t('邀请伴侣')" width="min(480px, 94vw)" :close-on-click-modal="!busy" :show-close="!busy">
      <el-form label-position="top"><el-form-item :label="t('现有用户')"><el-select v-model="selectedUser" filterable remote :remote-method="searchUsers"><el-option v-for="user in users" :key="user.id" :value="user.id" :label="user.name+' · '+user.userName+' · '+user.organizations.join('、')"/></el-select></el-form-item><el-form-item :label="t('在一起日期')"><el-date-picker v-model="togetherDate" type="date" value-format="YYYY-MM-DD" /></el-form-item></el-form>
      <p>{{t('邀请七天有效 需要对方明确接受 个人记录不会自动公开')}}</p>
      <template #footer><el-button class="action-send" type="primary" :loading="busy" :disabled="!selectedUser||!togetherDate" @click="invite"><AppIcon name="mail" :size="16" />{{t('发送邀请')}}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.couple-space{padding:4px;min-width:960px}.space-heading{display:flex;justify-content:space-between;align-items:center;gap:16px}.space-heading h1{margin:0;font-size:24px}.space-heading p{color:var(--el-text-color-secondary);font-size:13px}.home-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}.relationship{grid-column:1/-1;background:linear-gradient(120deg,var(--el-fill-color-light),var(--el-bg-color))}.profiles{display:flex;gap:30px;margin:20px 0}.profiles>div{display:grid;gap:8px;text-align:center;justify-items:center}.summary-row{display:flex;justify-content:space-between;gap:16px;flex-wrap:wrap;padding:12px 0;border-bottom:1px solid var(--el-border-color-lighter)}.reminders{display:grid;gap:12px}.invitation{margin-top:16px}

.couple-space{display:flex;flex-direction:column;flex:1;min-height:0;height:100%;gap:18px;padding:22px 24px;box-sizing:border-box}.space-heading{flex-shrink:0}.space-heading h1{font-size:23px;letter-spacing:.5px}.couple-space.is-home{height:auto;min-height:100%;display:block}.is-home .space-heading{margin-bottom:24px}.home-grid{gap:22px}.home-grid :deep(.el-card){border-radius:18px;border:1px solid var(--el-border-color-lighter);box-shadow:0 4px 22px #294b4305}.relationship{position:relative;background:linear-gradient(120deg,var(--el-color-primary-light-9),var(--el-bg-color) 80%);padding:12px 14px}.relationship h2{font-size:27px;font-weight:600;letter-spacing:1px;margin:8px 0 12px}.relationship p{color:var(--el-text-color-secondary);font-size:13px}.summary-card h3{font-size:15px;font-weight:600;margin:3px 0 20px;display:flex;gap:10px;align-items:center}.summary-card h3:before{content:'';width:4px;height:16px;border-radius:3px;background:var(--el-color-primary)}.summary-row{padding:15px;border:1px solid var(--el-border-color-lighter);background:var(--el-fill-color-extra-light);border-radius:12px;margin-top:10px;align-items:center;font-size:13px}.summary-row.milestone-row{flex-wrap:nowrap}.date-badge{display:grid;place-items:center;gap:3px;width:50px;min-width:50px;background:var(--el-bg-color);border-radius:10px;padding:8px 0;color:var(--el-color-primary)}.date-badge strong{font-size:23px;font-weight:600}.date-badge small{font-size:10px;color:var(--el-text-color-secondary)}.summary-copy{flex:1;min-width:0;display:grid;gap:7px}.summary-copy strong{font-weight:500;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.summary-copy small{color:var(--el-text-color-secondary);font-size:11px}.countdown-badge{background:var(--el-color-primary-light-9);color:var(--el-color-primary);padding:7px 10px;border-radius:8px;font-size:11px;white-space:nowrap}.profiles{gap:38px}.profiles strong{font-size:14px;font-weight:500}.profiles small{color:var(--el-text-color-secondary);font-size:11px}
</style>
