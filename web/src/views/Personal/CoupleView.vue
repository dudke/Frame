<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { coupleApi, allCoupleRecords, type CoupleHome, type CoupleRecord } from '@/api/Personal/couple'
import CoupleRecords from '@/components/Personal/Couple/CoupleRecords.vue'
import CoupleReminders from '@/components/Personal/Couple/CoupleReminders.vue'
import CoupleCalendar from '@/components/Personal/Couple/CoupleCalendar.vue'
import { t } from '@/i18n'

const auth=useAuthStore(),tab=ref('home'),home=ref<CoupleHome|null>(null),loading=ref(false),error=ref(''),busy=ref(false)
const invitations=ref(false),selectedUser=ref(''),togetherDate=ref(''),requestId=ref(crypto.randomUUID()),users=ref<{id:string;name:string;userName:string}[]>([])
const group=ref('home')
const sections=[{kind:'anniversary',title:'纪念日',group:'calendar'},{kind:'birthday',title:'生日',group:'calendar'},{kind:'event',title:'日程安排',group:'calendar'},
  {kind:'timeline',title:'甜蜜时光轴',group:'records'},{kind:'mood',title:'每日心情',group:'records'},{kind:'period',title:'经期关怀',group:'records'},
  {kind:'wish',title:'共同心愿',group:'plans'},{kind:'candidate',title:'约会与吃饭选择器',group:'plans'},{kind:'gift',title:'惊喜与礼物计划',group:'plans'},{kind:'capsule',title:'时间胶囊',group:'plans'},
  {kind:'question',title:'情侣问答',group:'records'},{kind:'checklist',title:'共同清单',group:'plans'},{kind:'album',title:'回忆册',group:'records'},
  {kind:'profile',title:'本人共享档案',group:'settings'},{kind:'memo',title:'私密备注',group:'settings'}]
const currentSections=computed(()=>sections.filter(section=>section.group===group.value))
// 功能分组只改变导航 不改变原有权限与数据边界
watch(group,value=>{tab.value=value==='calendar'?'calendar':value==='home'?'home':currentSections.value[0]?.kind||'home'},{flush:'sync'})
const upcoming=ref<CoupleRecord[]>([]),wishes=ref<CoupleRecord[]>([]),profiles=ref<CoupleRecord[]>([]),todayRecords=ref<CoupleRecord[]>([])
const moods=ref<CoupleRecord[]>([])
const avatars=ref<Record<string,string>>({}),single=computed(()=>selectedOrganizationIds.value.length===1)
// 双方按关系保存的日历时区计算当天 起始当天计为第一天
const togetherDays=computed(()=>{const pair=home.value?.pair;if(!pair)return null;const zone=pair.timeZone;let today:number
  if(/^[+-]/.test(zone)){const shifted=new Date(Date.now()+Number(zone)*3600000);today=Date.UTC(shifted.getUTCFullYear(),shifted.getUTCMonth(),shifted.getUTCDate())}
  else{const parts=new Intl.DateTimeFormat('en-US',{timeZone:zone,year:'numeric',month:'numeric',day:'numeric'}).formatToParts(new Date());const value=(type:string)=>Number(parts.find(p=>p.type===type)?.value);today=Date.UTC(value('year'),value('month')-1,value('day'))}
  return Math.floor((today-Date.parse(pair.togetherDate+'T00:00:00Z'))/86400000)+1})
let generation=0
// 组织切换清空所有旧数据 请求完成后也必须核对读取代次
async function load(){const current=++generation;home.value=null;upcoming.value=[];wishes.value=[];profiles.value=[];todayRecords.value=[];moods.value=[];clearAvatars();if(!single.value){loading.value=false;return}loading.value=true;error.value='';try{
  const result=await coupleApi.home();if(current!==generation)return;home.value=result
  const pageSize=Math.min(100,auth.settings?.maxPageSize||20)
  const [anniversaries,birthdays,wish,profile,mood,event]=await Promise.all([allCoupleRecords('anniversary',pageSize),allCoupleRecords('birthday',pageSize),allCoupleRecords('wish',pageSize),allCoupleRecords('profile',pageSize),allCoupleRecords('mood',pageSize),allCoupleRecords('event',pageSize)])
  if(current!==generation)return
  upcoming.value=[...anniversaries,...birthdays].filter(r=>r.nextDate).sort((a,b)=>a.nextDate.localeCompare(b.nextDate)).slice(0,6)
  wishes.value=wish.filter(r=>r.content.status!=='done').sort((a,b)=>a.content.priority-b.content.priority).slice(0,6)
  profiles.value=profile;todayRecords.value=[...anniversaries,...birthdays,...wish,...event].filter(r=>r.remainingDays===0)
  moods.value=mood.filter(row=>row.content.date===new Date().toLocaleDateString('sv-SE'))
  for(const row of profile){const file=row.files[0];if(file){const blob=await coupleApi.file(file.id);if(current!==generation)return;avatars.value[row.id]=URL.createObjectURL(blob)}}
}catch(e){if(current===generation)error.value=String(e)}finally{if(current===generation)loading.value=false}}
// 用户选项使用邀请业务权限与现有账号目录
async function searchUsers(keyword:string){try{users.value=await coupleApi.users(keyword)}catch(e){ElMessage.error(String(e))}}
// 表单重开生成新键 同次失败重试复用原键
async function openInvitation(){invitations.value=true;requestId.value=crypto.randomUUID();await searchUsers('')}
// 关系变更明确二次确认 解绑立即清空页面内容
async function relationship(id:string,action:string){if(busy.value)return;try{await ElMessageBox.confirm(t(action==='unbind'?'解除绑定后双方立即失去对方私人数据访问权限 历史共同数据不向新伴侣开放 是否继续':'确认此邀请操作'),t('操作确认'),{type:'warning',confirmButtonText:t('确定'),cancelButtonText:t('取消')});busy.value=true;await coupleApi.relation(id,action);await load()}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
// 邀请失败保留请求键 防止重复提交
async function invite(){if(busy.value)return;busy.value=true;try{await coupleApi.invite({userId:selectedUser.value,togetherDate:togetherDate.value,clientRequestId:requestId.value,source:'web',timeZone:Intl.DateTimeFormat().resolvedOptions().timeZone||'+8'});invitations.value=false;await load()}catch(e){ElMessage.error(String(e))}finally{busy.value=false}}
// 更正在一起日期与其他资料编辑使用相同按钮权限
async function changeTogether(){if(!home.value?.pair||busy.value)return;try{const result=await ElMessageBox.prompt(t('在一起日期'),t('编辑'),{inputValue:home.value.pair.togetherDate,inputPattern:/^\d{4}-\d{2}-\d{2}$/,inputErrorMessage:t('日期格式 YYYY-MM-DD')});busy.value=true;await coupleApi.together(home.value.pair.id,result.value);await load()}catch(e){if(e!=='cancel'&&e!=='close')ElMessage.error(String(e))}finally{busy.value=false}}
// 本页私有头像仅保存临时内存 URL
function clearAvatars(){Object.values(avatars.value).forEach(URL.revokeObjectURL);avatars.value={}}
watch(()=>selectedOrganizationIds.value.join(','),()=>{group.value='home';tab.value='home';moods.value=[];invitations.value=false;void load()},{immediate:true})
onBeforeUnmount(()=>{generation++;clearAvatars()})
</script>
<template>
  <section class="couple-space" v-loading="loading">
    <header class="space-heading"><div><h1>{{t('共享空间')}}</h1><p>{{t('在一起当天为第1天 第N天为开始日期加N减1天')}}</p></div><el-button class="action-refresh" :loading="loading" @click="load">{{t('刷新')}}</el-button></header>
    <el-alert v-if="!single" :title="t('请先选择一个组织再执行此操作')" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <template v-if="single&&home">
      <el-tabs v-model="group">
        <el-tab-pane v-for="item in [{key:'home',label:'首页'},{key:'calendar',label:'日历'},{key:'records',label:'记录'},{key:'plans',label:'计划'},{key:'settings',label:'设置'}]" :key="item.key" :label="t(item.label)" :name="item.key"/>
      </el-tabs>
      <el-tabs v-if="group!=='home'" v-model="tab"><el-tab-pane v-if="group==='calendar'" :label="t('共同日历')" name="calendar"/><el-tab-pane v-for="section in currentSections" :key="section.kind" :label="t(section.title)" :name="section.kind"/><el-tab-pane v-if="group==='settings'" :label="t('提醒中心')" name="reminders"/></el-tabs>
      <el-alert v-if="home.pair&&home.pair.organizationId!==selectedOrganizationIds[0]" :title="t('当前关系属于其他组织 请切换原组织查看共同内容 仍可在此解除绑定')" type="info" :closable="false"/>
      <div v-if="tab==='home'" class="home-grid">
        <el-card><h3>{{t('每日心情')}}</h3><el-empty v-if="!moods.length" :description="t('今天还没有心情记录 随时可以写一句话')"/><div v-for="mood in moods" :key="mood.id" class="summary-row"><span>{{t(mood.mine?'本人':'伴侣')}} · {{t(mood.content.category)}}</span><span>{{mood.content.notes}}</span></div><el-button class="action-view" link @click="group='records';tab='mood'">{{t('查看心情与回应')}}</el-button></el-card>
        <el-card class="relationship"><h2>{{home.pair?t('在一起第 {0} 天',[togetherDays]):t('一个人也可以先记录美好')}}</h2>
          <p v-if="home.pair">{{home.pair.firstName}} ♥ {{home.pair.secondName}} · {{home.pair.togetherDate}}</p>
          <el-button v-if="home.pair&&home.pair.organizationId===selectedOrganizationIds[0]&&auth.can('couple:update')" class="action-edit" link @click="changeTogether">{{t('编辑在一起日期')}}</el-button>
          <div class="profiles"><div v-for="profile in profiles" :key="profile.id"><el-avatar :size="56" :src="avatars[profile.id]">{{profile.content.title.slice(0,1)}}</el-avatar><strong>{{profile.content.title}}</strong><small>{{t(profile.mine?'本人':'伴侣')}}</small></div></div>
          <el-button v-if="!home.pair&&auth.can('couple:invite')" class="action-create" type="primary" :disabled="busy" @click="openInvitation">{{t('邀请伴侣')}}</el-button>
          <el-button v-if="home.pair&&auth.can('couple:unbind')" type="danger" :loading="busy" @click="relationship(home!.pair!.id,'unbind')">{{t('解除绑定')}}</el-button>
          <div v-for="invitation in home.invites" :key="invitation.id" class="invitation"><p>{{t('待处理邀请')}} · {{invitation.firstName}} → {{invitation.secondName}} · {{t('有效期至')}} {{new Date(invitation.expiresAt).toLocaleString()}}</p>
            <el-button v-if="invitation.secondUserId===home.userId&&auth.can('couple:invite')" class="action-save" type="primary" :loading="busy" @click="relationship(invitation.id,'accept')">{{t('接受')}}</el-button>
            <el-button v-if="auth.can('couple:invite')" :disabled="busy" @click="relationship(invitation.id,'revoke')">{{t('撤销或拒绝')}}</el-button>
          </div>
        </el-card>
        <el-card><h3>{{t('最近纪念日和生日')}}</h3><el-empty v-if="!upcoming.length" :description="t('暂无记录')"/><div v-for="row in upcoming" :key="row.id" class="summary-row"><span>{{row.content.title}}</span><span>{{row.nextDate}} · {{t('剩余 {0} 天',[row.remainingDays])}}</span></div></el-card>
        <el-card><h3>{{t('待完成心愿')}}</h3><el-empty v-if="!wishes.length" :description="t('暂无记录')"/><div v-for="row in wishes" :key="row.id" class="summary-row"><span>{{row.content.title}}</span><span>{{row.content.date}} · {{t(row.content.status)}}</span></div></el-card>
        <el-card><h3>{{t('当天待办提醒')}}</h3><el-empty v-if="!todayRecords.length" :description="t('暂无记录')"/><div v-for="row in todayRecords" :key="row.id" class="summary-row">{{row.content.title}}</div></el-card>
      </div>
      <template v-for="section in sections" :key="section.kind"><CoupleRecords v-if="tab===section.kind" :kind="section.kind" :title="section.title" @changed="load"/></template>
      <CoupleCalendar v-if="tab==='calendar'"/>
      <CoupleReminders v-if="tab==='reminders'" :enabled="home.schedulerEnabled"/>
    </template>
    <el-dialog v-model="invitations" :title="t('邀请伴侣')" width="min(480px, 94vw)" :close-on-click-modal="!busy" :show-close="!busy">
      <el-form label-position="top"><el-form-item :label="t('现有用户')"><el-select v-model="selectedUser" filterable remote :remote-method="searchUsers"><el-option v-for="user in users" :key="user.id" :value="user.id" :label="user.name+' · '+user.userName"/></el-select></el-form-item><el-form-item :label="t('在一起日期')"><el-date-picker v-model="togetherDate" type="date" value-format="YYYY-MM-DD" /></el-form-item></el-form>
      <p>{{t('邀请七天有效 需要对方明确接受 个人记录不会自动公开')}}</p>
      <template #footer><el-button class="action-save" type="primary" :loading="busy" :disabled="!selectedUser||!togetherDate" @click="invite">{{t('发送邀请')}}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.couple-space{padding:4px;min-width:0}.space-heading{display:flex;justify-content:space-between;align-items:center;gap:16px}.space-heading h1{margin:0;font-size:24px}.space-heading p{color:var(--el-text-color-secondary);font-size:13px}.home-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}.relationship{grid-column:1/-1;background:linear-gradient(120deg,var(--el-fill-color-light),var(--el-bg-color))}.profiles{display:flex;gap:30px;margin:20px 0}.profiles>div{display:grid;gap:8px;text-align:center;justify-items:center}.summary-row{display:flex;justify-content:space-between;gap:16px;flex-wrap:wrap;padding:12px 0;border-bottom:1px solid var(--el-border-color-lighter)}.reminders{display:grid;gap:12px}.invitation{margin-top:16px}.couple-space :deep(.el-tabs__nav-wrap){overflow:auto}@media(max-width:680px){.home-grid{grid-template-columns:1fr}.space-heading{align-items:flex-start}.space-heading p{max-width:220px}}
</style>
