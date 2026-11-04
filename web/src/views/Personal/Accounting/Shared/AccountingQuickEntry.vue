<!--
页面路由 /personal/accounting/entries
页面路由 /personal/accounting/overview
-->
<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import { ref, watch, onBeforeUnmount } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { accountingApi, type EntryContext, type QuickTemplate } from '@/api/Personal/Accounting/accounting'
import { useAuthStore } from '@/stores/auth'
import { accountChoice, rememberAccount } from './accountChoice'
import { currencyMoney, currencyNames, rememberCurrency } from './currency'
import { t } from '@/i18n'
import AccountPicker from './AccountPicker.vue'
const props=defineProps<{organizationId:string;context?:EntryContext;accountId?:string|number;inline?:boolean}>()
const emit=defineEmits<{saved:[];accountChange:[id:string]}>(),auth=useAuthStore()
const data=ref<EntryContext>({accounts:[],categories:[],maxUploadMB:0}),selected=ref(''),busy=ref(false)
const requests=new Map<string,string>()
let revision=0
// 内外共用快捷模板 在录入内复用已获取的上下文
async function load(){const version=++revision;try{const result=props.context||await accountingApi.captureContext();if(version!==revision)return;data.value=result;selected.value=String(props.accountId||accountChoice(result,props.organizationId,auth.profile?.user.id||''))}catch(cause){if(version===revision)ElMessage.error(cause instanceof Error?cause.message:t('读取失败'))}}
// 确认后直接记账 网络失败重试保留请求标识
async function capture(item:QuickTemplate){if(busy.value)return;const account=String(selected.value||props.accountId||'');if(!account){ElMessage.warning(t('请先新建账户'));return}busy.value=true;const version=revision;try{await ElMessageBox.confirm(item.name+' · '+t(item.content.kind==='income'?'收入':'支出')+' '+currencyMoney(item.content.amount,item.content.currency||'CNY')+' · '+(data.value.accounts.find(a=>a.id===account)?.name||''),t('确认记账'),{type:'info',confirmButtonText:t('确定'),cancelButtonText:t('取消')})}catch{busy.value=false;return}if(version!==revision){busy.value=false;return}const requestKey=item.id+':'+account;const request=requests.get(requestKey)||createUuid();requests.set(requestKey,request);try{await accountingApi.quick(item.id,account,request);requests.delete(requestKey);if(version===revision){rememberCurrency(item.content.currency||'CNY',props.organizationId,auth.profile?.user.id||'');rememberAccount(account,props.organizationId,auth.profile?.user.id||'');emit('saved');ElMessage.success(t('已保存'))}}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('保存失败'))}finally{busy.value=false}}
watch(()=>props.accountId,value=>{if(value)selected.value=String(value)})
watch(()=>[props.organizationId,props.context],()=>{requests.clear();void load()},{immediate:true})
// 同页录入窗口切换账户时同步外部快捷入口
function selection(event:Event){const value=(event as CustomEvent<{id:string;organization:string;user:string}>).detail;if(value.organization===props.organizationId&&value.user===(auth.profile?.user.id||'')&&data.value.accounts.some(a=>a.id===value.id))selected.value=value.id}
window.addEventListener('accounting-account-change',selection)
onBeforeUnmount(()=>{revision++;window.removeEventListener('accounting-account-change',selection)})
defineExpose({load})
</script>
<template><section v-if="auth.can('accounting:create')" class="quick-entries"><div class="quick-heading"><span>{{t('快速记账')}}</span><label v-if="data.accounts.length" class="book-label">{{t('账本')}}</label><AccountPicker v-if="data.accounts.length" v-model="selected" :accounts="data.accounts" :disabled="busy" @change="rememberAccount(selected,organizationId,auth.profile?.user.id||'');emit('accountChange',selected)"/><RouterLink v-if="auth.can('accounting-templates:read')&&!inline" to="/personal/accounting/templates">{{t('配置模板')}}</RouterLink></div><div class="quick-buttons"><button v-for="item in data.templates||[]" :key="item.id" class="quick-card" :class="item.content.kind" :disabled="busy" @click="capture(item)"><div class="card-top"><span class="kind-mark">{{item.content.kind==='income'?'↙':'↗'}}</span><span>{{item.name}}</span><small>{{data.currencies?.find(c=>c.code===(item.content.currency||'CNY'))?.name||t(currencyNames[item.content.currency||'CNY']||'人民币')}}</small></div><div class="card-bottom"><b>{{currencyMoney(item.content.amount,item.content.currency||'CNY')}}</b><span class="card-action">＋</span></div><small class="card-category">{{data.categories.find(c=>c.id===item.content.categoryId)?.name||'—'}}</small></button><span v-if="!data.templates?.length" class="empty-quick">{{t('暂无快捷模板')}}</span></div></section></template>
<style scoped>.quick-entries{border:1px solid var(--el-border-color-lighter);border-radius:12px;background:var(--el-bg-color);padding:16px 18px}.quick-heading{display:flex;align-items:center;gap:12px;font-size:13px;font-weight:550;margin-bottom:12px;flex-wrap:wrap}.quick-heading .book-label{margin-left:auto;color:var(--el-text-color-secondary);font-size:12px;font-weight:400}.quick-heading>.account-picker{flex:0 1 auto;max-width:70%}.quick-heading a{margin-left:auto;color:var(--el-color-primary);font-size:12px;text-decoration:none;font-weight:400}.quick-buttons{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:12px}.quick-buttons button{flex-direction:column;align-items:stretch!important;gap:12px!important;text-align:left;transition:box-shadow .18s,transform .18s;display:flex;gap:18px;align-items:center;border:1px solid var(--el-border-color-lighter);border-radius:8px;padding:10px 14px;background:var(--el-fill-color-extra-light);color:var(--el-text-color-primary);cursor:pointer}.quick-buttons b{font-size:13px;font-weight:500}.income{color:#4f8d7a}.expense{color:#bd7d5b}.empty-quick{font-size:12px;color:var(--el-text-color-placeholder)}.quick-card:hover{transform:translateY(-2px);box-shadow:0 6px 18px #294b4310;border-color:var(--el-color-primary-light-5)}.card-top,.card-bottom{display:flex;align-items:center;gap:9px}.card-top>span:nth-child(2){font-size:13px;font-weight:550;flex:1}.card-top small{font-size:10px;color:var(--el-text-color-placeholder)}.kind-mark{display:grid;place-items:center;width:25px;height:25px;border-radius:7px;background:#bc806012;color:#bc8060}.income .kind-mark{color:#4f8d7a;background:#4f8d7a12}.card-bottom b{font-size:22px!important;font-weight:550!important;letter-spacing:-.5px}.card-action{margin-left:auto;color:var(--el-text-color-placeholder)}.card-category{font-size:11px;color:var(--el-text-color-secondary)}</style>
