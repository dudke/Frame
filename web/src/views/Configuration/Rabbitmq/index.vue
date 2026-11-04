<!-- 页面路由 /configuration/rabbitmq
后端目录 api/Domains/Configuration/Rabbitmq
数据表 sys_rabbitmq_connection
实体 RabbitMqConnection
DTO RabbitMqInput RabbitMqMessageInput
-->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, reactive, watch, onMounted, nextTick } from 'vue'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { t } from '@/i18n'
interface Connection { code:string;name:string;host:string;amqpPort:number;managementPort:number;virtualHost:string;userName:string;password?:string;https:boolean;enabled:boolean;isDefault?:boolean;hasPassword?:boolean;verifiedAt?:string|null;updatedAt?:string|null }
const auth=useAuthStore(),{busy,error,run,date,confirm}=useIntegrationPage()
const configVisible=ref(false),connectionTable=ref<{setCurrentRow:(row:Connection|undefined)=>void}>()
const tab=ref('config'),accounts=ref<Connection[]>([]),result=ref(''),messages=ref<{payload:string;payload_encoding:string;message_count:number;redelivered:boolean}[]>([])
const initial=():Connection=>({code:'',name:'',host:'127.0.0.1',amqpPort:5672,managementPort:15672,virtualHost:'/',userName:'',password:'',https:false,enabled:true,updatedAt:null})
const form=reactive<Connection>(initial()),probe=reactive({queue:'connection_test',message:'Hello RabbitMQ',count:5})
const scope=()=>selectedOrganizationIds.value.length===1?selectedOrganizationIds.value[0]||'':''
const headers=(organizationId:string)=>({'X-Organization-Id':organizationId})
const endpoint=()=>`/rabbitmq/${encodeURIComponent(form.code)}`
// 读取当前组织连接列表并回显选中的配置
async function load(code?:string){const organizationId=scope();if(!organizationId)return;const rows=await request<Connection[]>('/rabbitmq',{headers:headers(organizationId)});if(scope()!==organizationId)return;accounts.value=rows;Object.assign(form,initial(),rows.find(x=>x.code===code)||rows.find(x=>x.isDefault)||rows[0]||{}, {password:''});await nextTick();connectionTable.value?.setCurrentRow(accounts.value.find(row=>row.code===form.code))}
function newConfig(){reset();configVisible.value=true}
function editConfig(row:Connection){Object.assign(form,initial(),row,{password:''});result.value='';configVisible.value=true}
function choose(row:Connection){if(busy.value)return;Object.assign(form,initial(),row,{password:''});result.value=''}
async function testSaved(){const organizationId=scope();if(!organizationId||!form.code)return;const value=await request<{version:string}>(endpoint()+'/test',{method:'POST',headers:headers(organizationId)});if(scope()!==organizationId)return;await load(form.code);result.value=t('连接成功')+' · RabbitMQ '+value.version}
// 保存当前配置 新建配置按响应定位
async function save(){const organizationId=scope();if(!organizationId)return;const saved=await request<{code:string}>('/rabbitmq',{method:'PUT',headers:headers(organizationId),body:{...form}});if(scope()!==organizationId)return;await load(saved.code);result.value=''}
// 保存后测试管理认证及消息端口
async function test(){const organizationId=scope();if(!organizationId)return;if(auth.can('rabbitmq:configure'))await save();if(scope()!==organizationId)return;const value=await request<{version:string}>(endpoint()+'/test',{method:'POST',headers:headers(organizationId)});if(scope()!==organizationId)return;await load(form.code);result.value=t('连接成功')+' · RabbitMQ '+value.version}
// 维护当前历史记录选择状态
async function select(row:Connection){const organizationId=scope();if(!organizationId)return;await request(`/rabbitmq/${encodeURIComponent(row.code)}/select`,{method:'POST',headers:headers(organizationId)});if(scope()===organizationId)await load(row.code)}
// 向组织独立诊断队列发送消息
async function publish(){const organizationId=scope();if(!organizationId)return;const value=await request<{queue:string}>(endpoint()+'/publish',{method:'POST',headers:headers(organizationId),body:{...probe}});if(scope()!==organizationId)return;result.value=t('消息已发送')+' · '+value.queue}
// 查看或经确认后消费诊断消息
async function receive(consume=false){const organizationId=scope(),path=endpoint()+'/receive',body={...probe,consume};if(!organizationId)return;if(consume)await confirm('消费后消息会从队列删除，是否继续？');if(scope()!==organizationId)return;const value=await request<typeof messages.value>(path,{method:'POST',headers:headers(organizationId),body});if(scope()===organizationId)messages.value=value}
// 清空编辑状态或重置列表页码
function reset(){Object.assign(form,initial());messages.value=[];result.value=''}
watch(()=>selectedOrganizationIds.value.join(','),()=>{reset();accounts.value=[];if(selectedOrganizationIds.value.length===1)run(load)})
onMounted(()=>{if(selectedOrganizationIds.value.length===1)run(load)})
</script>

<template>
  <section class="module-page rabbit-page">
    <div class="page-heading"><div><h2>{{t('RabbitMQ维护')}}</h2><p>{{t('配置消息队列连接，测试认证并诊断消息收发')}}</p></div><RefreshButton class="action-refresh" :loading="busy" @click="run(()=>load(form.code))" label="刷新" /></div>
    <el-alert v-if="selectedOrganizationIds.length!==1" :title="t('请选择一个组织后操作')" type="info" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <el-tabs v-model="tab"><el-tab-pane name="config"><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>{{t('配置与测试')}}</span></template></el-tab-pane><el-tab-pane name="messages"><template #label><span class="tab-label"><AppIcon name="mail" :size="16"/>{{t('消息诊断')}}</span></template></el-tab-pane></el-tabs>
    <template v-if="selectedOrganizationIds.length===1">
      <div v-show="tab==='config'" class="content-card rabbit-list">
        <div class="config-guide"><div><b>01</b><strong>{{t('新增连接配置')}}</strong><p>{{t('填写主机、消息端口、管理端口和凭据。')}}</p></div><div><b>02</b><strong>{{t('选中连接并测试')}}</strong><p>{{t('验证管理认证与消息端口，直接显示测试结果。')}}</p></div><div><b>03</b><strong>{{t('设为默认或诊断消息')}}</strong><p>{{t('通过验证后设为默认，在消息诊断页收发测试消息。')}}</p></div></div>
        <div class="rabbit-heading"><h3>{{t('配置列表')}}</h3><el-button class="action-create" v-if="auth.can('rabbitmq:configure')" :disabled="busy" @click="newConfig"><AppIcon name="plus" :size="16"/>{{t('新增配置')}}</el-button></div>
        <el-table v-loading="busy" ref="connectionTable" :data="accounts" row-key="code" highlight-current-row @row-click="choose" border style="width:100%" :empty-text="t('暂无数据')"><el-table-column prop="name" :label="t('配置名称')" min-width="130" align="center"/><el-table-column :label="t('状态')" width="100" align="center"><template #default="{row}"><el-tag :type="row.isDefault?'success':'info'">{{t(row.isDefault?'默认':row.verifiedAt?'已验证':'待测试')}}</el-tag></template></el-table-column><el-table-column :label="t('操作')" min-width="155" align="center"><template #default="{row}"><el-button class="action-edit" link type="primary" :disabled="busy" @click.stop="editConfig(row)"><AppIcon name="edit" :size="16" />{{t('编辑')}}</el-button><el-button class="action-default" v-if="auth.can('rabbitmq:configure')" link type="success" :disabled="busy||!row.enabled||!row.verifiedAt||row.isDefault" @click.stop="run(()=>select(row))"><AppIcon name="check" :size="16" />{{t('设为默认')}}</el-button></template></el-table-column></el-table>
        <div class="rabbit-status"><span>{{t('当前选中连接')}}</span><strong>{{form.name || t('尚未选择连接')}}</strong><span>{{form.host}}:{{form.amqpPort}} · {{t('虚拟主机')}} {{form.virtualHost}}</span><span>{{t('最近测试')}}：{{date(form.verifiedAt||null)}}</span><el-button class="action-test" v-if="auth.can('rabbitmq:test')" :disabled="busy||!form.code" @click="run(testSaved)"><AppIcon name="activity" :size="16"/>{{t('测试连接')}}</el-button></div><el-alert v-if="result" :title="result" type="success" :closable="false"/>
      </div>
      <div v-show="tab==='messages'" class="content-card rabbit-diagnostics">
        <div class="rabbit-heading"><h3>{{t('消息诊断')}}</h3><el-select v-model="form.code" :disabled="busy" @change="(value:string)=>run(()=>load(value))"><el-option v-for="account in accounts.filter(x=>x.enabled)" :key="account.code" :label="account.name" :value="account.code"/></el-select></div>
        <el-alert :title="t('诊断队列按组织和配置隔离。查看消息会重新入队；消费消息会删除消息。')" type="info" :closable="false"/>
        <el-form label-width="110px" :disabled="busy"><el-form-item :label="t('队列别名')"><el-input v-model="probe.queue" maxlength="60"/></el-form-item><el-form-item :label="t('消息内容')"><el-input v-model="probe.message" type="textarea" :rows="4" maxlength="10000" show-word-limit/></el-form-item><el-form-item :label="t('读取条数')"><el-input-number v-model="probe.count" :min="1" :max="10"/></el-form-item></el-form>
        <div class="integration-toolbar"><el-button class="action-send" v-if="auth.can('rabbitmq:publish')" type="primary" :disabled="busy||!form.code" @click="run(publish)"><AppIcon name="mail" :size="16" />{{t('发送消息')}}</el-button><el-button class="action-view" v-if="auth.can('rabbitmq:consume')" type="success" :disabled="busy||!form.code" @click="run(()=>receive())"><AppIcon name="search" :size="16" />{{t('查看消息')}}</el-button><el-button class="action-consume" v-if="auth.can('rabbitmq:consume')" type="warning" :disabled="busy||!form.code" @click="run(()=>receive(true))"><AppIcon name="delete" :size="16" />{{t('消费消息')}}</el-button></div>
        <el-alert v-if="result" :title="result" type="success" :closable="false"/>
        <el-table :data="messages" border><el-table-column prop="payload" :label="t('消息内容')" min-width="300" show-overflow-tooltip/><el-table-column prop="payload_encoding" :label="t('编码')" width="120" align="center"/><el-table-column prop="message_count" :label="t('队列剩余')" width="120" align="center"/></el-table>
      </div>
    </template>
    <el-dialog v-model="configVisible" :title="t(form.code?'编辑RabbitMQ配置':'新增RabbitMQ配置')" width="min(760px,95vw)" :close-on-click-modal="false" :show-close="!busy" @closed="scope() && run(()=>load(form.code||undefined))"><el-alert v-if="error" :title="error" type="error" :closable="false"/>
      <el-form label-position="top" :disabled="busy || !auth.can('rabbitmq:configure')" class="rabbit-form">
            <el-form-item :label="t('配置名称')" required><el-input v-model="form.name" maxlength="100"/></el-form-item>
            <el-form-item :label="t('主机地址')" required><el-input v-model="form.host" maxlength="200"/></el-form-item>
            <el-form-item :label="t('消息端口（AMQP）')" required><el-input-number v-model="form.amqpPort" :min="1" :max="65535"/></el-form-item>
            <el-form-item :label="t('管理端口')" required><el-input-number v-model="form.managementPort" :min="1" :max="65535"/></el-form-item>
            <el-form-item :label="t('虚拟主机')" required><el-input v-model="form.virtualHost" maxlength="200"/></el-form-item>
            <el-form-item :label="t('用户名')" required><el-input v-model="form.userName" maxlength="100"/></el-form-item>
            <el-form-item :label="t('密码')"><el-input v-model="form.password" type="password" show-password autocomplete="new-password" :placeholder="form.hasPassword?t('留空保留已保存的密码'):t('请输入密码')"/></el-form-item>
            <el-form-item :label="t('启用状态')"><el-switch v-model="form.enabled"/></el-form-item>
            <el-form-item :label="t('管理接口HTTPS')"><el-switch v-model="form.https"/></el-form-item>
          </el-form>
      <p class="rabbit-note">{{t('测试验证管理接口认证和 AMQP 端口连通性；保存密码时加密，留空保留原密码。')}}</p><el-alert v-if="result" :title="result" type="success" :closable="false"/>
      <template #footer><el-button class="action-close" :disabled="busy" @click="configVisible=false"><AppIcon name="close" :size="16"/>{{t('关闭')}}</el-button><el-button class="action-save" v-if="auth.can('rabbitmq:configure')" :loading="busy" @click="run(save,'保存成功')"><AppIcon name="check" :size="16"/>{{t('保存')}}</el-button><el-button class="action-test" v-if="auth.can('rabbitmq:test')" :disabled="busy" @click="run(test)"><AppIcon name="activity" :size="16"/>{{t(auth.can('rabbitmq:configure')?'保存并测试连接':'测试连接')}}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.config-guide{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:16px;margin:0 0 24px}.config-guide>div{padding:18px;border-radius:12px;background:var(--el-fill-color-light)}.config-guide b{display:block;color:var(--el-color-primary);font-size:24px;margin-bottom:10px}.config-guide p{font-size:13px;line-height:1.8;color:var(--el-text-color-secondary)}.rabbit-status .el-button{align-self:flex-start}@media(max-width:720px){.config-guide{grid-template-columns:1fr}}

.rabbit-columns{display:grid;grid-template-columns:1.2fr 1fr;gap:18px}.rabbit-config,.rabbit-list,.rabbit-diagnostics{padding:22px;min-width:0}.rabbit-heading{display:flex;justify-content:space-between;align-items:center;gap:16px;margin-bottom:18px}.rabbit-heading h3,.rabbit-list h3{margin:0}.rabbit-form{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}.rabbit-form :deep(.el-input-number){width:100%}.rabbit-note{font-size:12px;line-height:1.8;color:var(--text-muted);margin:14px 0}.rabbit-status{display:flex;flex-direction:column;gap:12px;margin-top:24px;padding:22px;border-radius:12px;background:var(--el-color-primary-light-9);font-size:12px}.rabbit-status strong{font-size:17px}.rabbit-diagnostics .el-form{margin-top:20px}.rabbit-diagnostics .el-table{margin-top:20px}.rabbit-heading .el-select{width:240px}@media(max-width:1100px){.rabbit-columns{grid-template-columns:1fr}}@media(max-width:650px){.rabbit-form{grid-template-columns:1fr}}
</style>
