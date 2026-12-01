<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { canPersonal, personalReadOnly } from '@/api/Personal/Shared/personal-access'
import { notesApi, type Notebook } from '@/api/Personal/Notes/notes'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { chosenNoteBook } from './noteBookChoice'
import { t } from '@/i18n'

const router=useRouter(),auth=useAuthStore()
const user=computed(()=>auth.profile?.user.id||'')
const allowed=computed(()=>!personalReadOnly('notes')&&canPersonal('notes','notebooks:read'))
const canShare=computed(()=>allowed.value&&canPersonal('notes','notebooks:share'))
const books=ref<Notebook[]>([]), selected=ref(''), invitations=ref<Awaited<ReturnType<typeof notesApi.invitations>>>([])
const members=ref<Awaited<ReturnType<typeof notesApi.members>>>([]), users=ref<Awaited<ReturnType<typeof notesApi.shareUsers>>>([])
const book=computed(()=>books.value.find(item=>item.id===selected.value))
const owner=computed(()=>book.value?.createdByUserId===user.value)
const managing=ref(false),busy=ref(false),error=ref(''), target=ref('')
let searchVersion=0,scopeVersion=0
async function run(work:(current:()=>boolean)=>Promise<void>){
  if(busy.value||!allowed.value)return
  const version=scopeVersion,current=()=>version===scopeVersion
  busy.value=true;error.value=''
  try{await work(current)}
  catch(cause){if(current()&&cause!=='cancel'&&cause!=='close')error.value=cause instanceof Error?cause.message:t('操作失败')}
  finally{if(current())busy.value=false}
}
async function loadInvites(current:()=>boolean){const result=await notesApi.invitations();if(current())invitations.value=result}
watch([allowed,user],()=>{
  scopeVersion++;searchVersion++;busy.value=false;books.value=[];selected.value='';invitations.value=[];members.value=[];users.value=[];managing.value=false;target.value='';error.value=''
  if(allowed.value)void run(loadInvites)
},{immediate:true})
onBeforeUnmount(()=>{scopeVersion++;searchVersion++})
async function loadMembers(id:string,current:()=>boolean){
  if(!current())return
  selected.value=id;members.value=[];target.value='';users.value=[];searchVersion++
  if(owner.value){const result=await notesApi.members(id);if(current())members.value=result}
}
function manage(){
  if(!canShare.value)return
  void run(async current=>{
    const result=await notesApi.notebooks()
    if(!current())return
    books.value=result.books;managing.value=true
    const id=chosenNoteBook(books.value,user.value)
    if(id)await loadMembers(id,current)
  })
}
function select(id:string){void run(current=>loadMembers(id,current))}
async function find(keyword:string){
  const version=++searchVersion
  users.value=[]
  if(!keyword.trim()||!owner.value||!canShare.value)return
  try{const result=await notesApi.shareUsers(keyword.trim());if(version===searchVersion)users.value=result}
  catch(cause){if(version===searchVersion)error.value=cause instanceof Error?cause.message:t('查询失败')}
}
function invite(){
  const id=selected.value,name=target.value
  if(!id||!name||!owner.value||!canShare.value)return
  void run(async current=>{
    await ElMessageBox.confirm(t('对方接受邀请后，可以共同编辑已有和新增便签及附件。'),t('发送邀请'),{type:'warning'})
    if(!current())return
    await notesApi.invite(id,name)
    await loadMembers(id,current)
  })
}
function reply(id:string,accept:boolean){
  if(!canShare.value)return
  void run(async current=>{await notesApi.reply(id,accept);if(current())await loadInvites(current)})
}
function remove(member:string){
  const id=selected.value
  if(!id||!canShare.value)return
  void run(async current=>{
    await ElMessageBox.confirm(t('成员将失去访问权限，已有便签继续保留。'),t('确认操作'),{type:'warning'})
    if(!current())return
    await notesApi.removeMember(id,member)
    if(!current())return
    if(member===user.value){books.value=books.value.filter(item=>item.id!==id);selected.value=''}
    else await loadMembers(id,current)
  })
}
</script>
<template>
  <section class="sharing-notes" v-loading="busy">
    <header class="sharing-heading"><h1>{{t('共同便签')}}</h1><el-button @click="router.push({name:'notebooks'})"><AppIcon name="arrow" :size="16"/>{{t('返回')}}</el-button></header>
    <el-alert v-if="!allowed" :title="t('没有该操作的权限')" type="warning" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <template v-if="allowed">
      <section class="sharing-card">
        <header class="sharing-heading"><h2>{{t('收到的邀请')}}</h2><el-button v-if="canShare" type="success" :disabled="busy" @click="manage"><AppIcon name="permissions" :size="16"/>{{t('共享便签本')}}</el-button></header>
        <p v-if="!invitations.length" class="muted">{{t('暂无邀请')}}</p>
        <div v-for="item in invitations" :key="item.id" class="sharing-row">
          <span>{{item.notebookName}}</span>
          <el-button v-if="canShare" type="primary" link :disabled="busy" @click="reply(item.id,true)"><AppIcon name="check" :size="16"/>{{t('接受')}}</el-button>
          <el-button v-if="canShare" type="danger" link :disabled="busy" @click="reply(item.id,false)"><AppIcon name="close" :size="16"/>{{t('拒绝')}}</el-button>
        </div>
      </section>
      <section v-if="managing&&canShare" class="sharing-card">
        <h2>{{t('选择便签本')}}</h2>
        <el-select :model-value="selected" :placeholder="t('请选择便签本')" :aria-label="t('选择便签本')" :disabled="busy" @change="select">
          <el-option v-for="item in books" :key="item.id" :value="item.id" :label="item.name" />
        </el-select>
        <template v-if="owner">
          <div class="sharing-row"><el-select v-model="target" filterable remote :remote-method="find" :placeholder="t('搜索并选择账号')" :aria-label="t('搜索并选择账号')" :disabled="busy"><el-option v-for="item in users" :key="item.id" :value="item.userName" :label="item.name+' · '+item.userName"/></el-select><el-button type="success" :disabled="busy||!target" @click="invite"><AppIcon name="mail" :size="16"/>{{t('发送邀请')}}</el-button></div>
          <div v-for="member in members" :key="member.userId" class="sharing-row"><span>{{member.displayName||member.userName}} · {{t(member.status==='active'?'共同编辑':'待接受')}}</span><el-button type="danger" link :disabled="busy" @click="remove(member.userId)"><AppIcon name="delete" :size="16"/>{{t(member.status==='active'?'移除':'撤销')}}</el-button></div>
        </template>
        <div v-else-if="book" class="sharing-row"><el-button type="danger" plain :disabled="busy" @click="remove(user)"><AppIcon name="arrow" :size="16"/>{{t('退出共享')}}</el-button></div>
      </section>
    </template>
  </section>
</template>
<style scoped>
.sharing-notes{max-width:900px;margin:auto;display:grid;gap:16px}.sharing-heading,.sharing-row{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.sharing-heading{justify-content:space-between}.sharing-heading h1,.sharing-heading h2{margin:0}.sharing-card{padding:18px 20px;border:1px solid var(--el-border-color-lighter);border-radius:14px;background:var(--el-bg-color)}.sharing-card h2{font-size:17px}.sharing-row{margin-top:12px}.sharing-row>span{flex:1}.el-select{width:min(280px,100%)}.muted{color:var(--el-text-color-secondary)}
</style>
