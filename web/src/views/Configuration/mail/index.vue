<!-- 页面路由 /configuration/mail
后端目录 api/Domains/configuration/mail
数据表 sys_mail_account log_mail_delivery sys_mail_message
实体 MailAccount MailDeliveryLog MailMessageRecord
DTO MailAccountInput MailAttachment MailDraftInput
-->
<!-- 邮件维护 数据库配置 草稿 发送历史与 Local 附件上传下载 -->
<script setup lang="ts">
import { reactive, ref, onMounted } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { integrations as api, type MailConfig, type MailAccount, type MailDraft, type MailHistory, type MailAttachment } from '@/api/configuration/shared/integrations'
import { useIntegrationPage } from '@/components/common/resource/useIntegrationPage'
import { download } from '@/api/common/client'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/common/admin'
import FieldQuery from '@/components/common/resource/FieldQuery.vue'
import { mailDraftFields, mailHistoryFields } from '@/views/configuration/mail/shared/query-fields'
// 草稿与发送历史独立保留已提交的查询 切换标签不会混用状态字段
const filters=reactive<Record<string,FieldFilter[]>>({drafts:[],history:[]})
// 应用查询组件提交的字段条件
function searchFields(value:FieldFilter[]){filters[tab.value]=value;reset()}
const auth=useAuthStore(), {busy,error,run,confirm,date}=useIntegrationPage()
const tab=ref('drafts'), page=ref(1), size=ref(20), total=ref(0)
const drafts=ref<MailDraft[]>([]), history=ref<MailHistory[]>([])
const accounts=ref<MailAccount[]>([]), selectedAccount=ref('')
const config=reactive<MailConfig>({host:'',port:587,security:'StartTls',from:'',userName:'',password:'',enabled:false})
const visible=ref(false), editing=ref<string>(), viewing=ref(false)
const draft=reactive({to:'',subject:'',body:'',html:false,updatedAt:null as string|null,accountCode:'',attachments:[] as MailAttachment[]})
// 读取已测试配置并恢复组织上次选择
async function loadAccounts(){accounts.value=await api.mailAccounts();selectedAccount.value=accounts.value.find(x=>x.isDefault && x.enabled)?.code || accounts.value.find(x=>x.enabled)?.code || ''}
// 切换发送配置并持久保存默认选择
async function selectAccount(code:string){try{await api.selectMailAccount(code)}finally{await loadAccounts()}}
// 打开独立的新邮件配置
function newConfig(){Object.assign(config,{updatedAt:null,code:'',name:'',host:'',port:465,security:'SslOnConnect',from:'',userName:'',password:'',enabled:true,hasPassword:false,configured:false,verifiedAt:null});tab.value='config'}
// 按当前标签读取配置或分页记录 翻页继续携带已提交字段条件
async function load() {
  if (tab.value==='config') { Object.assign(config,await api.mailConfig(config.code || undefined),{password:''}); await loadAccounts(); return }
  if (tab.value==='drafts') { const result=await api.drafts(page.value,size.value,'',JSON.stringify(filters.drafts)); drafts.value=result.items; total.value=result.total }
  else { const result=await api.history(page.value,size.value,'',undefined,JSON.stringify(filters.history)); history.value=result.items; total.value=result.total }
}
// 保存后重新读取数据库配置 密码不会回显
async function saveConfig() {
  if (selectedOrganizationIds.value.length !== 1) throw new Error(t('邮件配置请选择一个组织'))
  const code=await api.saveMailConfig(config)
  Object.assign(config, await api.mailConfig(code), {password:''})
  await loadAccounts()
}
// 测试当前连接配置并显示结果
async function testConfig() {
  await saveConfig()
  await api.testMail(config.code)
  Object.assign(config, await api.mailConfig(config.code), {password:''})
  await loadAccounts()
}
// 初始化当前页面的数据和权限范围
async function initialize() {
  if (selectedOrganizationIds.value.length === 1) {
    await loadAccounts()
    Object.assign(config, await api.mailConfig(), {password:''})
    if (!config.configured || !config.enabled) tab.value = 'config'
  }
  await load()
}
// 查询或切换标签时回到第一页
function reset() { page.value=1; void run(load) }
// 从草稿恢复正文与附件引用 新邮件使用空白内容
function compose(row?: MailDraft) {editing.value=row?.id; viewing.value=false; Object.assign(draft,row || {to:'',subject:'',body:'',html:false,updatedAt:null},{accountCode:row?.accountCode || selectedAccount.value,attachments:JSON.parse(row?.attachmentsJson || '[]') as MailAttachment[]}); visible.value=true}
// 先保存草稿 发送操作复用保存结果的主键 避免发送未持久化内容
async function save(send=false) {
  if (send && (!draft.to.trim() || !draft.subject.trim() || !draft.body.trim())) throw new Error(t('请填写收件人、主题和正文'))
  if(send) {
    try { editing.value=await api.sendMail(draft,editing.value); visible.value=false }
    finally { await load();await loadAccounts() }
  } else { const row=await api.saveDraft(draft,editing.value); editing.value=row.id; visible.value=false; await load() }
}
// 逐个上传附件 使用后端返回的实际长度和组织文件键
async function chooseFiles(event:Event){
  const input=event.target as HTMLInputElement
  const files=Array.from(input.files || [])
  await run(async()=>{if(files.length+draft.attachments.length>10)throw new Error(t('最多选择10个附件'));for(const file of files)draft.attachments.push(await api.uploadAttachment(file,!auth.can('mail:write')))})
  input.value=''
}
onMounted(()=>run(initialize))
</script>
<template>
  <section class="resource-page integration-page" :class="{'page-list-layout':tab!=='config'}">
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    <div v-if="selectedOrganizationIds.length===1" class="integration-toolbar">
      <span>{{t('发送配置')}}</span><el-select v-model="selectedAccount" :disabled="busy || !auth.can('mail:send')" :placeholder="t('请选择测试通过的配置')" @change="(code:string)=>run(()=>selectAccount(String(code)))">
        <el-option v-for="item in accounts" :key="item.code" :label="item.name+' · '+item.from" :value="item.code" :disabled="!item.enabled" />
      </el-select>
    </div>
    <el-tabs v-model="tab" @tab-change="reset">
      <el-tab-pane :label="t('草稿箱')" name="drafts" />
      <el-tab-pane :label="t('发送历史')" name="history" />
      <el-tab-pane :label="t('邮件配置')" name="config" />
    </el-tabs>
    <div v-if="tab==='config'" class="content-card integration-config">
      <el-alert v-if="selectedOrganizationIds.length!==1" :title="t('邮件配置请选择一个组织')" type="warning" :closable="false" />
      <el-alert :title="t('测试通过后保存到当前组织的配置列表，凭据加密存储；发送时可选择配置。')" type="info" :closable="false" />
      <div class="integration-toolbar"><el-button class="action-create" v-if="auth.can('mail:configure')" type="success" :disabled="busy || selectedOrganizationIds.length!==1" @click="newConfig">{{t('新增配置')}}</el-button></div>
      <el-table :data="accounts" border style="width:100%">
        <el-table-column prop="name" :label="t('配置名称')" min-width="150" align="center" />
        <el-table-column prop="from" :label="t('发件人')" min-width="200" align="center" />
        <el-table-column prop="host" :label="t('SMTP主机')" min-width="160" align="center" />
        <el-table-column :label="t('默认配置')" width="110" align="center"><template #default="{row}">{{t(row.isDefault?'是':'否')}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="180" align="center"><template #default="{row}">
          <el-button class="action-edit" link type="primary" :disabled="busy" @click="run(async()=>{Object.assign(config,await api.mailConfig(row.code),{password:''})})">{{t('编辑')}}</el-button>
          <el-button v-if="auth.can('mail:send')" link type="success" :disabled="busy || !row.enabled || row.isDefault" @click="run(()=>selectAccount(row.code))">{{t('设为默认')}}</el-button>
        </template></el-table-column>
      </el-table>
      <el-form :model="config" label-width="120px" class="entity-form two-columns" :disabled="busy || !auth.can('mail:configure') || selectedOrganizationIds.length!==1">
        <el-form-item :label="t('配置名称')"><el-input v-model="config.name" maxlength="100" /></el-form-item>
        <el-form-item :label="t('SMTP主机')" required><el-input v-model="config.host" maxlength="200" /></el-form-item>
        <el-form-item :label="t('端口')" required><el-input-number v-model="config.port" :min="1" :max="65535" /></el-form-item>
        <el-form-item :label="t('加密方式')" required><el-select v-model="config.security"><el-option label="STARTTLS" value="StartTls"/><el-option label="SSL/TLS" value="SslOnConnect"/><el-option :label="t('无加密（开发）')" value="None"/></el-select></el-form-item>
        <el-form-item :label="t('发件人')" required><el-input v-model="config.from" maxlength="200" /></el-form-item>
        <el-form-item :label="t('登录账号')"><el-input v-model="config.userName" maxlength="200" /></el-form-item>
        <el-form-item :label="t('密码或授权码')"><el-input v-model="config.password" type="password" show-password autocomplete="new-password" :placeholder="config.hasPassword?t('已保存，留空保持原密码'):''" /></el-form-item>
        <el-form-item :label="t('启用状态')"><el-switch v-model="config.enabled" /></el-form-item>
      </el-form>
      <p>{{t('多数邮箱需要开启SMTP服务并填写授权码，而不是网页登录密码。465通常使用SSL/TLS，587通常使用STARTTLS。')}}</p>
      <div class="integration-toolbar" v-if="auth.can('mail:configure')">
        <el-button class="action-save" type="primary" :loading="busy" @click="run(saveConfig,'配置已保存')">{{t('保存')}}</el-button>
        <el-button class="action-save" type="success" :disabled="busy" @click="run(testConfig,'连接测试成功')">{{t('保存并测试连接')}}</el-button>
      </div>
    </div>
    <template v-else>
      <FieldQuery :key="tab" :fields="(tab==='drafts'?mailDraftFields:mailHistoryFields).slice(0,3)" :available-fields="tab==='drafts'?mailDraftFields:mailHistoryFields" :initial-filters="filters[tab]" :preference-key="'query:mail:'+tab" @search="searchFields">
        <template #after-query><el-button class="action-create" v-if="auth.can('mail:write') || auth.can('mail:send')" type="success" :disabled="busy" @click="compose()">{{t('写邮件')}}</el-button></template>
        <template #actions><el-button class="action-refresh" type="info" :loading="busy" @click="run(load)">{{t('刷新')}}</el-button></template>
      </FieldQuery>
      <div class="paged-table">
      <el-table height="100%" v-if="tab==='drafts'" :data="drafts" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
        <el-table-column prop="to" :label="t('收件人')" min-width="200"/><el-table-column prop="subject" :label="t('主题')" min-width="200" show-overflow-tooltip/>
        <el-table-column :label="t('状态')" width="100"><template #default="{row}">{{t(row.status==='Failed'?'发送失败':'草稿')}}</template></el-table-column>
        <el-table-column prop="error" :label="t('结果说明')" min-width="200" show-overflow-tooltip><template #default="{row}">{{t(row.error)}}</template></el-table-column>
        <el-table-column :label="t('创建时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="230"><template #default="{row}">
          <el-button class="action-edit" v-if="auth.can('mail:write')" link type="primary" :disabled="busy" @click="compose(row)">{{t('编辑')}}</el-button>
          <el-button v-if="auth.can('mail:send')" link type="success" :disabled="busy" @click="run(async()=>{await confirm('确定发送这封邮件吗？');await api.sendDraft(row.id,selectedAccount || undefined);await load();await loadAccounts()},'邮件已发送')">{{t('发送')}}</el-button>
          <el-button class="action-delete" v-if="auth.can('mail:write')" link type="danger" :disabled="busy" @click="run(async()=>{await confirm('确定删除此草稿吗？');await api.deleteDraft(row.id);await load()})">{{t('删除')}}</el-button>
        </template></el-table-column>
      </el-table>
      <el-table height="100%" v-else :data="history" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
        <el-table-column prop="to" :label="t('收件人')" min-width="200"/><el-table-column prop="subject" :label="t('主题')" min-width="200"/>
        <el-table-column :label="t('发送结果')" width="110"><template #default="{row}"><el-tag :type="row.isSuccess?'success':'danger'">{{t(row.isSuccess?'成功':'失败')}}</el-tag></template></el-table-column>
        <el-table-column prop="result" :label="t('结果说明')" min-width="240"><template #default="{row}">{{t(row.result)}}</template></el-table-column><el-table-column :label="t('耗时')" width="100"><template #default="{row}">{{row.elapsedMilliseconds}} ms</template></el-table-column>
        <el-table-column :label="t('发送时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="100"><template #default="{row}"><el-button link type="primary" @click="run(async()=>{const message=await api.message(row.messageId);Object.assign(draft,message,{attachments:JSON.parse(message.attachmentsJson || '[]')});viewing=true;visible=true})">{{t('详情')}}</el-button></template></el-table-column>
      </el-table>
      </div>
      <el-pagination v-model:current-page="page" v-model:page-size="size" :total="total" :page-sizes="[20,50,100]" layout="total,sizes,prev,pager,next,jumper" @change="run(load)"/>
    </template>
    <el-dialog v-model="visible" draggable :title="t(viewing?'邮件详情':'邮件编辑')" width="min(900px,95vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form :model="draft" label-width="100px" class="entity-form two-columns" :disabled="busy">
        <el-form-item :label="t('发送配置')" required><el-select v-model="draft.accountCode" :disabled="viewing" :placeholder="t('请选择测试通过的配置')" @change="(code:string)=>auth.can('mail:send') && run(()=>selectAccount(String(code)))">
          <el-option v-for="item in accounts" :key="item.code" :label="item.name+' · '+item.from" :value="item.code" :disabled="!item.enabled" />
        </el-select></el-form-item>
        <el-form-item :label="t('收件人')" required><el-input v-model="draft.to" :readonly="viewing" maxlength="320" /></el-form-item>
        <el-form-item :label="t('主题')" required><el-input v-model="draft.subject" :readonly="viewing" maxlength="200" /></el-form-item>
        <el-form-item :label="t('HTML正文')"><el-switch v-model="draft.html" :disabled="viewing" /></el-form-item>
        <el-form-item :label="t('正文')" required class="form-wide"><el-input v-model="draft.body" :readonly="viewing" type="textarea" :rows="12" maxlength="100000" /></el-form-item>
        <el-form-item :label="t('附件')" class="form-wide">
          <div class="mail-attachments">
            <input v-if="!viewing" type="file" multiple :disabled="busy" @change="chooseFiles" />
            <div v-for="(file,index) in draft.attachments" :key="file.key" class="mail-attachment">
              <el-button link type="primary" @click="run(()=>download('/mail/attachments?'+'key='+encodeURIComponent(file.key)+'&name='+encodeURIComponent(file.name),file.name))">{{file.name}}</el-button>
              <span>{{(file.length/1024).toFixed(1)}} KB</span><el-button v-if="!viewing" link type="danger" @click="draft.attachments.splice(index,1)">{{t('移除附件')}}</el-button>
            </div>
          </div>
        </el-form-item>
      </el-form>
      <template #footer><el-button :disabled="busy" @click="visible=false">{{t('关闭')}}</el-button><template v-if="!viewing">
        <el-button class="action-save" v-if="auth.can('mail:write')" type="primary" :loading="busy" @click="run(()=>save(),'草稿已保存')">{{t('保存草稿')}}</el-button>
        <el-button v-if="auth.can('mail:send')" type="success" :disabled="busy" @click="run(async()=>{await confirm('确定发送这封邮件吗？');await save(true)},'邮件已发送')">{{t('发送')}}</el-button>
      </template></template>
    </el-dialog>
  </section>
</template>
