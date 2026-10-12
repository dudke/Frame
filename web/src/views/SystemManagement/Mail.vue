<!-- 邮件维护 数据库配置 草稿 发送历史与 Local 附件上传下载 -->
<script setup lang="ts">
import { reactive, ref, onMounted } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { integrations as api, type MailConfig, type MailDraft, type MailHistory, type MailAttachment } from '@/api/integrations'
import { useIntegrationPage } from '@/components/common/resource/useIntegrationPage'
import { download } from '@/api/client'
import { selectedOrganizationIds } from '@/api/management-context'
import { t } from '@/i18n'
import type { FieldFilter } from '@/api/admin'
import FieldQuery from '@/components/common/resource/FieldQuery.vue'
import { mailDraftFields, mailHistoryFields } from '@/components/common/resource/integrationFields'
// 草稿与发送历史独立保留已提交的查询 切换标签不会混用状态字段
const filters=reactive<Record<string,FieldFilter[]>>({drafts:[],history:[]})
function searchFields(value:FieldFilter[]){filters[tab.value]=value;reset()}
const auth=useAuthStore(), {busy,error,run,confirm,date}=useIntegrationPage()
const tab=ref('drafts'), page=ref(1), size=ref(20), total=ref(0)
const drafts=ref<MailDraft[]>([]), history=ref<MailHistory[]>([])
const config=reactive<MailConfig>({host:'',port:587,security:'StartTls',from:'',userName:'',password:'',enabled:false})
const visible=ref(false), editing=ref<string>(), viewing=ref(false)
const draft=reactive({to:'',subject:'',body:'',html:false,attachments:[] as MailAttachment[]})
// 按当前标签读取配置或分页记录 翻页继续携带已提交字段条件
async function load() {
  if (tab.value==='config') { Object.assign(config,await api.mailConfig(),{password:''}); return }
  if (tab.value==='drafts') { const result=await api.drafts(page.value,size.value,'',JSON.stringify(filters.drafts)); drafts.value=result.items; total.value=result.total }
  else { const result=await api.history(page.value,size.value,'',undefined,JSON.stringify(filters.history)); history.value=result.items; total.value=result.total }
}
// 查询或切换标签时回到第一页
function reset() { page.value=1; void run(load) }
// 从草稿恢复正文与附件引用 新邮件使用空白内容
function compose(row?: MailDraft) {editing.value=row?.id; viewing.value=false; Object.assign(draft,row || {to:'',subject:'',body:'',html:false},{attachments:JSON.parse(row?.attachmentsJson || '[]') as MailAttachment[]}); visible.value=true}
// 先保存草稿 发送操作复用保存结果的主键 避免发送未持久化内容
async function save(send=false) {
  if (send && (!draft.to.trim() || !draft.subject.trim() || !draft.body.trim())) throw new Error(t('请填写收件人、主题和正文'))
  const row=await api.saveDraft(draft,editing.value); editing.value=row.id
  if(send) await api.sendDraft(row.id)
  visible.value=false; await load()
}
// 逐个上传附件 使用后端返回的实际长度和组织文件键
async function chooseFiles(event:Event){
  const input=event.target as HTMLInputElement
  const files=Array.from(input.files || [])
  await run(async()=>{if(files.length+draft.attachments.length>10)throw new Error(t('最多选择10个附件'));for(const file of files)draft.attachments.push(await api.uploadAttachment(file))})
  input.value=''
}
onMounted(()=>run(load))
</script>
<template>
  <section class="resource-page integration-page" :class="{'page-list-layout':tab!=='config'}">
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" />
    <el-tabs v-model="tab" @tab-change="reset">
      <el-tab-pane :label="t('草稿箱')" name="drafts" />
      <el-tab-pane :label="t('发送历史')" name="history" />
      <el-tab-pane :label="t('邮件配置')" name="config" />
    </el-tabs>
    <div v-if="tab==='config'" class="content-card integration-config">
      <el-form :model="config" label-width="120px" class="entity-form two-columns" :disabled="busy || !auth.can('mail:configure')">
        <el-form-item :label="t('SMTP主机')" required><el-input v-model="config.host" maxlength="200" /></el-form-item>
        <el-form-item :label="t('端口')" required><el-input-number v-model="config.port" :min="1" :max="65535" /></el-form-item>
        <el-form-item :label="t('加密方式')" required><el-select v-model="config.security"><el-option label="STARTTLS" value="StartTls"/><el-option label="SSL/TLS" value="SslOnConnect"/><el-option :label="t('无加密（开发）')" value="None"/></el-select></el-form-item>
        <el-form-item :label="t('发件人')" required><el-input v-model="config.from" maxlength="200" /></el-form-item>
        <el-form-item :label="t('登录账号')"><el-input v-model="config.userName" maxlength="200" /></el-form-item>
        <el-form-item :label="t('密码')"><el-input v-model="config.password" type="password" show-password autocomplete="new-password" :placeholder="config.hasPassword?t('已保存，留空保持原密码'):''" /></el-form-item>
        <el-form-item :label="t('启用状态')"><el-switch v-model="config.enabled" /></el-form-item>
      </el-form>
      <div class="integration-toolbar" v-if="auth.can('mail:configure')">
        <el-button type="primary" :loading="busy" @click="run(async()=>{await api.saveMailConfig(config);await load()},'配置已保存')">{{t('保存')}}</el-button>
        <el-button type="success" :disabled="busy" @click="run(()=>api.testMail(),'连接测试成功')">{{t('测试连接（已保存配置）')}}</el-button>
      </div>
    </div>
    <template v-else>
      <FieldQuery :key="tab" :fields="(tab==='drafts'?mailDraftFields:mailHistoryFields).slice(0,3)" :available-fields="tab==='drafts'?mailDraftFields:mailHistoryFields" :initial-filters="filters[tab]" :preference-key="'query:mail:'+tab" @search="searchFields">
        <template #after-query><el-button v-if="auth.can('mail:write')" type="primary" :disabled="busy" @click="compose()">{{t('写邮件')}}</el-button></template>
        <template #actions><el-button type="info" :loading="busy" @click="run(load)">{{t('刷新')}}</el-button></template>
      </FieldQuery>
      <div class="paged-table">
      <el-table height="100%" v-if="tab==='drafts'" :data="drafts" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
        <el-table-column prop="to" :label="t('收件人')" min-width="200"/><el-table-column prop="subject" :label="t('主题')" min-width="200" show-overflow-tooltip/>
        <el-table-column :label="t('状态')" width="100"><template #default="{row}">{{t(row.status==='Failed'?'发送失败':'草稿')}}</template></el-table-column>
        <el-table-column prop="error" :label="t('结果说明')" min-width="200" show-overflow-tooltip/>
        <el-table-column :label="t('创建时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="230"><template #default="{row}">
          <el-button v-if="auth.can('mail:write')" link type="primary" :disabled="busy" @click="compose(row)">{{t('编辑')}}</el-button>
          <el-button v-if="auth.can('mail:send')" link type="success" :disabled="busy" @click="run(async()=>{await confirm('确定发送这封邮件吗？');await api.sendDraft(row.id);await load()},'邮件已发送')">{{t('发送')}}</el-button>
          <el-button v-if="auth.can('mail:write')" link type="danger" :disabled="busy" @click="run(async()=>{await confirm('确定删除此草稿吗？');await api.deleteDraft(row.id);await load()})">{{t('删除')}}</el-button>
        </template></el-table-column>
      </el-table>
      <el-table height="100%" v-else :data="history" v-loading="busy" border>
      <el-table-column v-if="selectedOrganizationIds.length>1" prop="organizationName" :label="t('所属组织')" min-width="160"/>
        <el-table-column prop="to" :label="t('收件人')" min-width="200"/><el-table-column prop="subject" :label="t('主题')" min-width="200"/>
        <el-table-column :label="t('发送结果')" width="110"><template #default="{row}"><el-tag :type="row.isSuccess?'success':'danger'">{{t(row.isSuccess?'成功':'失败')}}</el-tag></template></el-table-column>
        <el-table-column prop="result" :label="t('结果说明')" min-width="240"/><el-table-column :label="t('耗时')" width="100"><template #default="{row}">{{row.elapsedMilliseconds}} ms</template></el-table-column>
        <el-table-column :label="t('发送时间')" width="190"><template #default="{row}">{{date(row.createdAt)}}</template></el-table-column>
        <el-table-column :label="t('操作')" width="100"><template #default="{row}"><el-button link type="primary" @click="run(async()=>{const message=await api.message(row.messageId);Object.assign(draft,message,{attachments:JSON.parse(message.attachmentsJson || '[]')});viewing=true;visible=true})">{{t('详情')}}</el-button></template></el-table-column>
      </el-table>
      </div>
      <el-pagination v-model:current-page="page" v-model:page-size="size" :total="total" :page-sizes="[20,50,100]" layout="total,sizes,prev,pager,next,jumper" @change="run(load)"/>
    </template>
    <el-dialog v-model="visible" draggable :title="t(viewing?'邮件详情':'邮件编辑')" width="min(900px,95vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form :model="draft" label-width="100px" class="entity-form two-columns" :disabled="busy">
        <el-form-item :label="t('收件人')" required><el-input v-model="draft.to" :readonly="viewing" maxlength="320" /></el-form-item>
        <el-form-item :label="t('主题')" required><el-input v-model="draft.subject" :readonly="viewing" maxlength="200" /></el-form-item>
        <el-form-item :label="t('HTML正文')"><el-switch v-model="draft.html" :disabled="viewing" /></el-form-item>
        <el-form-item :label="t('正文')" required class="form-wide"><el-input v-model="draft.body" :readonly="viewing" type="textarea" :rows="12" maxlength="100000" /></el-form-item>
        <el-form-item :label="t('附件')" class="form-wide">
          <div class="mail-attachments">
            <input v-if="!viewing" type="file" multiple :disabled="busy" @change="chooseFiles" />
            <div v-for="(file,index) in draft.attachments" :key="file.key" class="mail-attachment">
              <el-button link type="primary" @click="run(()=>download('/mail/attachments?'+new URLSearchParams({key:file.key,name:file.name}),file.name))">{{file.name}}</el-button>
              <span>{{(file.length/1024).toFixed(1)}} KB</span><el-button v-if="!viewing" link type="danger" @click="draft.attachments.splice(index,1)">{{t('移除附件')}}</el-button>
            </div>
          </div>
        </el-form-item>
      </el-form>
      <template #footer><el-button :disabled="busy" @click="visible=false">{{t('关闭')}}</el-button><template v-if="!viewing">
        <el-button type="primary" :loading="busy" @click="run(()=>save(),'草稿已保存')">{{t('保存草稿')}}</el-button>
        <el-button v-if="auth.can('mail:send')" type="success" :disabled="busy" @click="run(async()=>{await confirm('确定发送这封邮件吗？');await save(true)},'邮件已发送')">{{t('发送')}}</el-button>
      </template></template>
    </el-dialog>
  </section>
</template>
