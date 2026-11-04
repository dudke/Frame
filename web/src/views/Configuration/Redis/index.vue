<!-- 页面路由 /configuration/redis
后端目录 api/Domains/Configuration/Redis
数据表 log_redis_connection sys_redis_connection
实体 RedisConnectionLog RedisConnectionSetting
DTO RedisConfigInput RedisValueInput
-->
<!-- 组织 Redis 配置维护 凭据留空时保留数据库中已保存的密码 -->
<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { reactive, ref, onMounted, watch, nextTick } from 'vue'
import { integrations as api, type RedisConfig, type RedisAccount, type RedisHistory } from '@/api/Configuration/Shared/integrations'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/Common/admin'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { redisHistoryFields } from '@/views/Configuration/Redis/Shared/query-fields'
import { selectedOrganizationIds } from '@/api/Common/management-context'
const auth=useAuthStore(), {busy,error,run,date}=useIntegrationPage()
const tab=ref('config'), editorVisible=ref(false), advanced=ref<string[]>([])
const accounts=ref<RedisAccount[]>([]), connectionTable=ref<{setCurrentRow:(row:RedisAccount|undefined)=>void}>()
const history=ref<RedisHistory[]>([]),filters=ref<FieldFilter[]>([]),page=ref(1),size=ref(20),total=ref(0)
const config=reactive<RedisConfig>({code:'default',name:'本地连接',host:'127.0.0.1',port:6379,database:0,ssl:false,user:'',password:'',enabled:true})
const probe=reactive({key:'frame:connection-test:'+createUuid(),value:'Hello Redis',ttlSeconds:60}), result=ref('')
// 读取组织配置并清空密码输入框
async function load(code?:string) {Object.assign(config,await api.redisConfig(code),{password:''});accounts.value=await api.redisAccounts();await nextTick();connectionTable.value?.setCurrentRow(accounts.value.find(row=>row.code===config.code));result.value=''}
// 新增独立的连接实体
function newConfig(){Object.assign(config,{updatedAt:null,code:'',name:'',host:'127.0.0.1',port:6379,database:0,ssl:false,user:'',password:'',enabled:true,hasPassword:false,isDefault:false,verifiedAt:null});result.value='';editorVisible.value=true}
// 保存当前配置并更新列表
async function saveConfig(){if(selectedOrganizationIds.value.length!==1)throw new Error(t('配置维护请选择单个组织'));const code=await api.saveRedis(config);await load(code)}
// 保存后测试同一配置 防止未保存内容与测试目标不一致
async function testSaved(){const code=auth.can('redis:read')?config.code:undefined;const response=await api.testRedis(code);if(auth.can('redis:read'))await load(code);result.value=t('连接成功')+' · '+response.milliseconds.toFixed(2)+' ms'}
async function testConfig(){if(auth.can('redis:configure'))await saveConfig();const response=await api.testRedis(auth.can('redis:read')?config.code:undefined);if(auth.can('redis:read'))await load(config.code);result.value=t('连接成功')+' · '+response.milliseconds.toFixed(2)+' ms'}
// 加载当前查询条件下的连接测试历史
async function loadHistory(){const response=await api.redisHistory(page.value,size.value,JSON.stringify(filters.value));history.value=response.items;total.value=response.total}
// 应用统一字段条件并从首页查询
function searchHistory(value:FieldFilter[]){filters.value=value;page.value=1;void run(loadHistory)}
watch(tab,value=>{if(value==='history')void run(loadHistory)})
onMounted(()=>{if(auth.can('redis:read'))run(load)})
</script>
<template>
  <section class="redis-page resource-page integration-page">
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false"/>
    <header class="integration-heading"><div><h2>{{t('Redis维护')}}</h2><p>{{t('先新增连接，再测试，最后设为默认供组织使用。')}}</p></div><el-tag type="info">{{t('组织独立配置')}}</el-tag></header>
    <el-tabs v-model="tab">
      <el-tab-pane v-if="auth.can('redis:read') || auth.can('redis:test')" name="config" ><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>{{t('Redis配置与测试')}}</span></template></el-tab-pane>
      <el-tab-pane v-if="auth.can('redis:test')" name="history" ><template #label><span class="tab-label"><AppIcon name="logs" :size="16"/>{{t('连接历史')}}</span></template></el-tab-pane>
    </el-tabs>
    <div v-if="tab==='config' && auth.can('redis:read')" class="content-card integration-config">
      <h3>{{t('1 · 管理连接')}}</h3><p class="config-help">{{t('点击左侧列表选中测试连接；新增或编辑配置在弹窗中维护。')}}</p>
      <div class="integration-toolbar"><el-button class="action-create" v-if="auth.can('redis:configure')" type="success" :disabled="busy || selectedOrganizationIds.length!==1" @click="newConfig"><AppIcon name="plus" :size="16" />{{t('新增配置')}}</el-button></div>
      <el-table v-loading="busy" ref="connectionTable" :data="accounts" row-key="code" highlight-current-row @row-click="(row:RedisAccount)=>!busy && run(()=>load(row.code))" max-height="300" border style="width:100%">
        <el-table-column prop="name" :label="t('连接别名')" min-width="150" align="center" />
        <el-table-column prop="host" :label="t('主机')" min-width="150" align="center" />
        <el-table-column prop="port" :label="t('端口')" width="100" align="center" />
        <el-table-column :label="t('默认配置')" width="100" align="center"><template #default="{row}">{{t(row.isDefault?'是':'否')}}</template></el-table-column>
        <el-table-column :label="t('测试状态')" width="120" align="center"><template #default="{row}">{{t(row.verifiedAt?'测试通过':'未测试')}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="180" align="center"><template #default="{row}">
          <el-button class="action-edit" link type="primary" :disabled="busy" @click.stop="run(async()=>{await load(row.code);editorVisible=true})"><AppIcon name="edit" :size="16" />{{t('编辑')}}</el-button>
          <el-button class="action-default" v-if="auth.can('redis:configure')" link type="success" :disabled="busy || row.isDefault || !row.enabled || !row.verifiedAt" @click.stop="run(async()=>{await api.selectRedis(row.code);await load(row.code)})"><AppIcon name="check" :size="16" />{{t('设为默认')}}</el-button>
        </template></el-table-column>
      </el-table>
    </div>
    <div v-if="tab==='config' && auth.can('redis:test')" class="content-card integration-config"><h3>{{t('2 · 测试当前连接')}}</h3><p class="config-help">{{t('测试目标')}}：{{config.name || t('尚未保存的新配置')}} · {{config.host}}:{{config.port}} / {{config.database}}</p><p class="config-help">{{t('连接成功后，可在连接列表设为默认。连接历史可查看失败原因与耗时。')}}</p>
      <div class="integration-toolbar">
        <el-button class="action-test" v-if="auth.can('redis:test')" type="success" :disabled="busy || selectedOrganizationIds.length!==1" @click="run(testSaved)"><AppIcon name="activity" :size="16" />{{t('测试连接（已保存配置）')}}</el-button>
      </div>
      <el-collapse v-model="advanced"><el-collapse-item name="probe" :title="t('可选 · 基础读写测试')"><p class="config-help">{{t('保存连接后再进行读写。测试键使用独立前缀，并会在指定秒数后自动过期。')}}</p>
      <el-form label-width="120px" class="entity-form two-columns" :model="probe" :disabled="busy">
        <el-form-item :label="t('测试键')" required><el-input v-model="probe.key" maxlength="100"/></el-form-item>
        <el-form-item :label="t('过期时间（秒）')"><el-input-number v-model="probe.ttlSeconds" :min="1" :max="86400"/></el-form-item>
        <el-form-item :label="t('测试值')" class="form-wide"><el-input v-model="probe.value" type="textarea" :rows="2" maxlength="10000"/></el-form-item>
      </el-form>
      <div class="integration-toolbar"><el-button class="action-write" type="primary" :loading="busy" :disabled="selectedOrganizationIds.length!==1 || config.code===''" @click="run(async()=>{await api.writeRedis(probe,auth.can('redis:read')?config.code:undefined);result=t('写入成功')})"><AppIcon name="upload" :size="16" />{{t('写入')}}</el-button>
        <el-button class="action-read" type="success" :disabled="busy || selectedOrganizationIds.length!==1 || config.code===''" @click="run(async()=>{const response=await api.readRedis(probe.key,auth.can('redis:read')?config.code:undefined);result=response.exists?(response.value ?? ''):t('键不存在或已过期')})"><AppIcon name="download" :size="16" />{{t('读取')}}</el-button></div>
      </el-collapse-item></el-collapse><el-alert v-if="result" :title="result" type="success" :closable="false"/>
    </div>
    <div v-if="tab==='history' && auth.can('redis:test')" class="page-list-inner">
      <FieldQuery :fields="redisHistoryFields.slice(0,3)" :available-fields="redisHistoryFields" preference-key="query:redis-history" @search="searchHistory">
        <template #actions><RefreshButton class="action-refresh" :loading="busy" @click="run(loadHistory)" label="刷新" /></template>
      </FieldQuery>
      <div class="paged-table"><el-table height="100%" :data="history" v-loading="busy" border>
        <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="150" align="center"/>
        <el-table-column :label="t('测试时间')" min-width="190" align="center"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column prop="actorName" :label="t('操作人')" min-width="120" align="center"/>
        <el-table-column prop="host" :label="t('主机')" min-width="160" align="center" show-overflow-tooltip/>
        <el-table-column prop="port" :label="t('端口')" min-width="90" align="center"/>
        <el-table-column prop="database" :label="t('数据库编号')" min-width="110" align="center"/>
        <el-table-column label="TLS" min-width="80" align="center"><template #default="{row}">{{t(row.ssl?'是':'否')}}</template></el-table-column>
        <el-table-column :label="t('连接结果')" min-width="110" align="center"><template #default="{row}"><el-tag :type="row.isSuccess?'success':'danger'">{{t(row.isSuccess?'成功':'失败')}}</el-tag></template></el-table-column>
        <el-table-column :label="t('耗时')" min-width="110" align="center"><template #default="{row}">{{row.elapsedMilliseconds}} ms</template></el-table-column>
        <el-table-column :label="t('结果说明')" min-width="240" align="center" show-overflow-tooltip><template #default="{row}">{{t(row.result)}}</template></el-table-column>
      </el-table></div>
      <el-pagination v-model:current-page="page" v-model:page-size="size" :total="total" :page-sizes="[20,50,100]" layout="total,sizes,prev,pager,next,jumper" @change="run(loadHistory)"/>
    </div>
    <el-dialog v-model="editorVisible" @closed="selectedOrganizationIds.length===1 && run(()=>load(config.code || undefined))" :title="t(config.code?'编辑Redis配置':'新增Redis配置')" width="min(720px,95vw)" :close-on-click-modal="false" :show-close="!busy"><el-alert v-if="error" :title="error" type="error" :closable="false"/>      <el-form label-width="120px" class="entity-form two-columns redis-form" label-position="top" :model="config" :disabled="busy || !auth.can('redis:configure') || selectedOrganizationIds.length!==1">
        <el-form-item :label="t('连接别名')" required><el-input v-model="config.name" maxlength="100" /></el-form-item>
        <el-form-item :label="t('主机')" required><el-input v-model="config.host" maxlength="200"/></el-form-item>
        <el-form-item :label="t('端口')" required><el-input-number v-model="config.port" :min="1" :max="65535"/></el-form-item>
        <el-form-item :label="t('数据库编号')"><el-input-number v-model="config.database" :min="0" :max="15"/></el-form-item>
        <el-form-item :label="t('用户')"><el-input v-model="config.user" maxlength="100"/></el-form-item>
        <el-form-item :label="t('密码')"><el-input v-model="config.password" type="password" show-password autocomplete="new-password" :placeholder="config.hasPassword?t('已保存，留空保持原密码'):''"/></el-form-item>
        <el-form-item label="TLS"><el-switch v-model="config.ssl"/></el-form-item>
        <el-form-item :label="t('启用状态')"><el-switch v-model="config.enabled"/></el-form-item>
      </el-form><p class="config-help">{{t('默认用户通常留空；使用 Redis ACL 时填写管理员提供的用户名。密码留空会保留已保存的密码。')}}</p>

  <template #footer><el-button class="action-save" v-if="auth.can('redis:configure')" type="primary" :loading="busy" @click="run(saveConfig,'配置已保存')"><AppIcon name="check" :size="16" />{{t('保存配置')}}</el-button><el-button class="action-close" :disabled="busy" @click="editorVisible=false"><AppIcon name="close" :size="16" />{{t('关闭')}}</el-button><el-button class="action-import" v-if="auth.can('redis:test')" type="warning" :loading="busy" @click="run(testConfig)"><AppIcon name="check" :size="16" />{{t(auth.can('redis:configure')?'保存并测试连接':'测试连接（已保存配置）')}}</el-button></template><el-alert v-if="result" :title="result" type="success" :closable="false"/></el-dialog>
  </section>
</template>

<style scoped>
.integration-heading{display:flex;align-items:center;justify-content:space-between;gap:20px}.integration-heading h2{margin:0}.integration-heading p,.config-help{color:var(--el-text-color-secondary);font-size:13px;line-height:1.8}.redis-page.resource-page.integration-page{display:grid;grid-template-columns:minmax(0,1.35fr) minmax(320px,1fr);gap:18px;align-content:start;align-items:start}.redis-page>:not(.integration-config){grid-column:1/-1}.redis-page>.integration-config{padding:20px;margin:0;border-radius:12px;min-width:0}.redis-page h3{font-size:15px;margin:0 0 16px}.redis-page .redis-form{margin-top:18px;gap:0 16px}.redis-form :deep(.el-form-item){margin-bottom:16px}.redis-form :deep(.el-form-item__label){font-size:12px;padding-bottom:5px;line-height:1.5}.redis-form :deep(.el-input-number){width:100%}.redis-page .integration-toolbar{gap:8px;margin:14px 0}.redis-page :deep(.el-tabs__header){margin-bottom:0}.redis-page .page-list-inner{min-height:400px}@media(max-width:1150px){.redis-page.resource-page.integration-page{grid-template-columns:1fr}}
</style>
