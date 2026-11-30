<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, onMounted, computed, onBeforeUnmount } from 'vue'
import { ElMessageBox } from 'element-plus'
import { accountingApi } from '@/api/Personal/Accounting/accounting'
import { useAuthStore } from '@/stores/auth'
import { canPersonal, personalReadOnly } from '@/api/Personal/Shared/personal-access'
import { t } from '@/i18n'
const emit = defineEmits<{changed:[]}>(), auth = useAuthStore()
const visible=ref(false), account=ref<{id:string;name:string}|null>(null), userName=ref(''), busy=ref(false), error=ref('')
const users=ref<Awaited<ReturnType<typeof accountingApi.shareUsers>>>([])
let searchVersion=0
async function searchUsers(keyword:string){const version=++searchVersion;try{const result=await accountingApi.shareUsers(keyword);if(version===searchVersion)users.value=result}catch(cause){if(version===searchVersion)error.value=cause instanceof Error?cause.message:t('查询失败')}}
const invitations=ref<Awaited<ReturnType<typeof accountingApi.invitations>>>([])
const group=ref<Awaited<ReturnType<typeof accountingApi.members>>|null>(null)
const owner=computed(()=>group.value?.ownerUserId===auth.profile?.user.id)
const canShare=computed(()=>canPersonal('accounting','accounting-accounts:share'))
async function run(action:()=>Promise<unknown>){if(busy.value)return;busy.value=true;error.value='';try{await action()}catch(cause){if(cause!=='cancel'&&cause!=='close')error.value=cause instanceof Error?cause.message:t('操作失败')}finally{busy.value=false}}
async function reload(){invitations.value=await accountingApi.invitations()}
async function open(row:{id:string;name:string}){account.value=row;group.value=null;userName.value='';users.value=[];visible.value=true;await run(async()=>{group.value=await accountingApi.members(row.id)})}
async function invite(){if(!account.value||!userName.value.trim())return;await run(async()=>{await ElMessageBox.confirm(t('对方接受后可查看并编辑此账本历史收支及附件，跨账户转账仅显示方向和金额。共享后保留共同记录，不恢复单方私有。'),t('邀请共同记账'));await accountingApi.invite(account.value!.id,userName.value);group.value=await accountingApi.members(account.value!.id);userName.value='';emit('changed')})}
async function reply(id:string,accept:boolean){await run(async()=>{await accountingApi.replyInvitation(id,accept);await reload();emit('changed')})}
async function remove(user:string){if(!account.value)return;await run(async()=>{await ElMessageBox.confirm(t('解除共享后，其他成员将无法查看此账本，创建者仍可管理并重新邀请。'),t('确认操作'));await accountingApi.removeMember(account.value!.id,user);if(user===auth.profile?.user.id)visible.value=false;else group.value=await accountingApi.members(account.value!.id);emit('changed')})}
function refreshInvitations(){if(!busy.value)void run(reload)}
onMounted(()=>{void run(reload);window.addEventListener('focus',refreshInvitations)})
onBeforeUnmount(()=>window.removeEventListener('focus',refreshInvitations))
defineExpose({open})
</script>
<template>
  <div v-if="!personalReadOnly('accounting')" class="sharing-panel">
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <div v-for="invitation in (canShare ? invitations : [])" :key="invitation.id" class="invitation"><span>{{invitation.inviter}} {{t('邀请你共同编辑')}} <b>{{invitation.accountName}}</b></span><el-button class="action-save" type="primary" link :disabled="busy" @click="reply(invitation.id,true)"><AppIcon name="check" :size="16" />{{t('接受')}}</el-button><el-button class="action-delete" link :disabled="busy" @click="reply(invitation.id,false)"><AppIcon name="delete" :size="16" />{{t('拒绝')}}</el-button></div>
    <el-dialog v-model="visible" :title="t('共享账本')+' · '+(account?.name||'')" width="580px" :close-on-click-modal="false" :show-close="!busy">
      <div v-loading="busy"><el-alert v-if="group?.endedAt" :title="t('共享已结束，创建者可以重新邀请')" type="info" :closable="false"/><el-alert v-if="error" :title="error" type="error" :closable="false"/>
        <div v-if="owner&&canShare" class="invite-form"><el-select v-model="userName" filterable remote :remote-method="searchUsers" :placeholder="t('搜索并选择账号')" :disabled="busy"><el-option v-for="user in users" :key="user.id" :value="user.userName" :label="`${user.name} (${user.userName}) · ${user.organizations.join('、')}`"/></el-select><el-button class="action-send" type="primary" :disabled="busy||!userName" @click="invite"><AppIcon name="mail" :size="16" />{{t('发送邀请')}}</el-button></div>
        <el-table :data="group?.members||[]"><el-table-column prop="name" :label="t('成员')"/><el-table-column :label="t('状态')"><template #default="{row}">{{t(row.userId===group?.ownerUserId?'创建人':row.status==='active'?'共同编辑':row.status==='pending'?'待接受':row.status==='rejected'?'已拒绝':'已退出')}}</template></el-table-column><el-table-column :label="t('操作')" width="100"><template #default="{row}"><el-button class="action-delete" v-if="canShare&&!group?.endedAt&&(owner||row.userId===auth.profile?.user.id)&&['active','pending'].includes(row.status)" link type="danger" :disabled="busy" @click="remove(row.userId)"><AppIcon name="delete" :size="16" />{{t(row.userId===auth.profile?.user.id?'退出':'移除')}}</el-button></template></el-table-column></el-table>
      </div>
    </el-dialog>
  </div>
</template>
<style scoped>.invitation,.invite-form{display:flex;align-items:center;gap:12px;padding:12px 0}.invitation span{flex:1}.sharing-panel{padding:0 20px}.invite-form{padding-top:0}</style>
