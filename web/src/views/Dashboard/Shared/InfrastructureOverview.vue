<!-- 工作台邮件 Redis 和定时任务概况 数据随全局组织范围刷新 -->
<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { request } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { selectedOrganizationIds } from '@/api/Common/management-context'
interface Snapshot {
  mail: {configured:boolean;enabled:boolean;sentToday:number;failedToday:number;drafts:number}|null
  redis: {configured:boolean;enabled:boolean;connected:boolean;database:number|null;ssl:boolean;fallback:string;milliseconds:number|null}|null
  jobs: {enabled:boolean;total:number;active:number;running:number;successToday:number;failedToday:number}|null
  updatedAt:string
}
const auth=useAuthStore(), data=ref<Snapshot>(), busy=ref(false), error=ref('')
const probing=ref(false), latency=ref<number>(), connectionError=ref('')
// 读取当前功能数据并更新加载状态
async function load(){
  if(busy.value)return
  busy.value=true;error.value=''
  try{data.value=await request<Snapshot>('/dashboard/infrastructure');latency.value=data.value.redis?.milliseconds??undefined;connectionError.value=data.value.redis?.enabled&&!data.value.redis.connected?t('连接失败'):''}
  catch(cause){error.value=cause instanceof Error?cause.message:t('状态读取失败')}
  finally{busy.value=false}
}
// 请求基础设施健康检查并保留错误状态
async function probe(){
  probing.value=true;connectionError.value='';latency.value=undefined
  try{const state=await request<{enabled:boolean;connected:boolean;database:number|null;ssl:boolean;milliseconds:number|null}>('/redis/status');if(data.value?.redis)Object.assign(data.value.redis,state);latency.value=state.milliseconds??undefined;if(state.enabled&&!state.connected)connectionError.value=t('连接失败')}
  catch(cause){connectionError.value=cause instanceof Error?cause.message:t('连接失败')}
  finally{probing.value=false}
}
defineExpose({refresh:load})
onMounted(load)
</script>
<template>
  <section class="infrastructure-summary" v-if="!data || data.mail || data.redis || data.jobs" v-loading="busy">
    <header class="summary-heading"><div><h3>{{t('基础服务概况')}}</h3><p>{{t('所选组织 · 今日数据按 UTC 统计')}}</p></div>
      <RefreshButton class="action-refresh" :disabled="busy" @click="load" label="刷新状态" /></header>
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <div class="service-grid" v-if="data">
      <article v-if="data.mail" class="service-card mail-card">
        <div class="service-heading"><span class="service-mark">M</span><div><h4>{{t('邮件服务')}}</h4><span>SMTP · MailKit</span></div>
          <el-tag :type="data.mail.enabled?'success':'info'">{{t(data.mail.enabled?'已启用':data.mail.configured?'已停用':'未配置')}}</el-tag></div>
        <div class="service-metrics"><div><strong>{{data.mail.sentToday}}</strong><span>{{t('今日发送成功')}}</span></div><div :class="{'has-failure':data.mail.failedToday>0}"><strong>{{data.mail.failedToday}}</strong><span>{{t('今日发送失败')}}</span></div><div><strong>{{data.mail.drafts}}</strong><span>{{t('待处理草稿')}}</span></div></div>
        <footer><span>{{t('这里显示已保存的邮件设置，能否连接请到邮件页面测试')}}</span><router-link to="/configuration/mail">{{t('邮件维护')}} →</router-link></footer>
      </article>
      <article v-if="data.redis" class="service-card redis-card">
        <div class="service-heading"><span class="service-mark">R</span><div><h4>Redis</h4><span>{{t('应用缓存')}}</span></div>
          <el-tag :type="connectionError?'danger':latency!==undefined?'success':data.redis.enabled?'primary':'info'">{{t(connectionError?'连接失败':latency!==undefined?'连接正常':data.redis.enabled?'待检测':'使用默认缓存')}}</el-tag></div>
        <div class="service-metrics"><div><strong class="text-value">{{data.redis.enabled?'Redis':t('内存')}}</strong><span>{{t('缓存模式')}}</span></div><div><strong>{{data.redis.database??'—'}}</strong><span>{{t('数据库编号')}}</span></div><div><strong>{{latency===undefined?'—':latency.toFixed(0)}}<small v-if="latency!==undefined"> ms</small></strong><span>{{t('连接延迟')}}</span></div></div>
        <p v-if="connectionError" class="connection-error">{{connectionError}}</p>
        <footer><el-button v-if="auth.can('redis:read') && data.redis.enabled && selectedOrganizationIds.length===1" text type="primary" :loading="probing" @click="probe"><AppIcon name="arrow" :size="16" />{{t('检测连接')}}</el-button><span v-else>{{t(data.redis.ssl?'TLS 已启用':'应用默认缓存')}}</span><router-link to="/configuration/redis">{{t('Redis维护')}} →</router-link></footer>
      </article>
      <article v-if="data.jobs" class="service-card job-card">
        <div class="service-heading"><span class="service-mark">Q</span><div><h4>{{t('定时任务')}}</h4><span>Quartz · Cron</span></div>
          <el-tag :type="data.jobs.enabled?'success':'info'">{{t(data.jobs.enabled?'调度已开启':'调度已关闭')}}</el-tag></div>
        <div class="service-metrics"><div><strong>{{data.jobs.active}}<small> / {{data.jobs.total}}</small></strong><span>{{t('启用 / 全部任务')}}</span></div><div><strong>{{data.jobs.running}}</strong><span>{{t('运行中')}}</span></div><div :class="{'has-failure':data.jobs.failedToday>0}"><strong>{{data.jobs.failedToday}}<small> / {{data.jobs.successToday}}</small></strong><span>{{t('今日失败 / 成功')}}</span></div></div>
        <footer><router-link v-if="auth.can('job-logs:read')" to="/logs/job-logs">{{t('查看运行日志')}}</router-link><span v-else>{{t('数据库任务统计')}}</span><router-link to="/configuration/scheduled-jobs">{{t('定时任务维护')}} →</router-link></footer>
      </article>
    </div>
  </section>
</template>
<style scoped>
.infrastructure-summary{margin:16px 0}.summary-heading{display:flex;justify-content:space-between;align-items:center;margin-bottom:12px}.summary-heading h3{font-size:15px;margin:0 0 6px}.summary-heading p{margin:0;font-size:12px;color:var(--el-text-color-secondary)}
.service-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:14px}.service-card{--accent:#407be8;border:1px solid var(--el-border-color-lighter);border-top:3px solid var(--accent);border-radius:14px;background:var(--el-bg-color);padding:16px;box-shadow:0 4px 18px #243f6410;min-width:0}.redis-card{--accent:#dc665e}.job-card{--accent:#9271d4}.service-heading{display:flex;align-items:center;gap:12px}.service-mark{display:grid;place-items:center;width:34px;height:34px;border-radius:12px;background:color-mix(in srgb,var(--accent) 12%,transparent);color:var(--accent);font-size:21px;font-weight:700}.service-heading h4{margin:0 0 4px;font-size:14px}.service-heading div>span{color:var(--el-text-color-secondary);font-size:12px}.service-heading>.el-tag{margin-left:auto;flex-shrink:0}.service-metrics{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin:16px 0}.service-metrics>div{display:flex;flex-direction:column;gap:6px;text-align:center}.service-metrics>div+div{border-left:1px solid var(--el-border-color-lighter)}.service-metrics strong{font-size:22px;font-weight:650;white-space:nowrap}.service-metrics .text-value{font-size:19px}.service-metrics small{font-size:12px;color:var(--el-text-color-secondary);font-weight:400}.service-metrics span{font-size:12px;color:var(--el-text-color-secondary)}.has-failure strong{color:var(--el-color-danger)}footer{border-top:1px solid var(--el-border-color-lighter);padding-top:12px;display:flex;align-items:center;justify-content:space-between;gap:12px;min-height:22px;font-size:12px}footer>span{color:var(--el-text-color-secondary)}footer a{color:var(--accent);text-decoration:none;white-space:nowrap}footer .el-button{padding:0;height:auto;font-size:12px}.connection-error{font-size:12px;color:var(--el-color-danger);overflow-wrap:anywhere}
@media(max-width:1200px){.service-grid{grid-template-columns:repeat(2,minmax(0,1fr))}}@media(max-width:760px){.service-grid{grid-template-columns:minmax(0,1fr)}.service-card{padding:16px}}
</style>
