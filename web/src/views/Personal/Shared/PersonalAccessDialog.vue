<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { ElTree } from 'element-plus'
import { request } from '@/api/Common/client'
import { t } from '@/i18n'
const visible=defineModel<boolean>({default:false})
const props=defineProps<{userId?:string;name?:string}>()
const targetId=ref(''),targetName=ref('')
interface Menu {id:string;parentId:string|null;code:string;name:string;kind:string}
interface MenuNode extends Menu {children:MenuNode[]}
interface Grant {ownerUserId:string;resource:string;enabled:boolean;ownerName:string;userName:string}
const menus=ref<Menu[]>([]),selected=ref<string[]>([]),grants=ref<Grant[]>([]),busy=ref(false),error=ref(''),ownerName=ref(''),resource=ref('notes')
const tree=ref<InstanceType<typeof ElTree>>()
const menuTree=computed(()=>{const nodes=new Map(menus.value.map(menu=>[menu.id,{...menu,children:[]} as MenuNode]));const roots:MenuNode[]=[];for(const node of nodes.values()){const parent=node.parentId?nodes.get(node.parentId):undefined;if(parent)parent.children.push(node);else roots.push(node)}return roots})
async function load(resetRole=true){if(!targetId.value)return;const data=await request<{menus:Menu[];assigned:string[];grants:Grant[]}>('/personal/access/'+targetId.value);if(resetRole){menus.value=data.menus;selected.value=data.assigned;await nextTick();tree.value?.setCheckedKeys(selected.value)}grants.value=data.grants}
async function run(action:()=>Promise<void>){if(busy.value)return;busy.value=true;error.value='';try{await action()}catch(cause){error.value=cause instanceof Error?cause.message:t('操作失败')}finally{busy.value=false}}
watch(visible,value=>{if(value){targetId.value=props.userId||'';targetName.value='';menus.value=[];selected.value=[];grants.value=[];ownerName.value='';void run(load)}})
async function chooseTarget(){await run(async()=>{const rows=await request<{id:string}[]>('/personal/access/targets?name='+encodeURIComponent(targetName.value.trim()));if(rows.length!==1)throw new Error(t('账号不可用'));targetId.value=rows[0]!.id;await load()})}
async function saveRole(){await run(async()=>{await request('/personal/access/role',{method:'PUT',body:{userId:targetId.value,menuCodes:(tree.value?.getCheckedKeys()||selected.value).map(String),enabled:true}});await load()})}
async function saveGrant(owner:string,kind:string,enabled:boolean){await request('/personal/access/read',{method:'PUT',body:{readerUserId:targetId.value,ownerUserId:owner,resource:kind,enabled}});await load(false)}
async function grant(){await run(async()=>{const matches=await request<{id:string}[]>('/personal/access/targets?name='+encodeURIComponent(ownerName.value.trim()));if(matches.length!==1)throw new Error(t('账号不可用'));await saveGrant(matches[0]!.id,resource.value,true);ownerName.value=''})}
</script>
<template>
  <el-dialog v-model="visible" :title="t('账号功能授权')+' · '+(name||'')" width="760px" :close-on-click-modal="false" :show-close="!busy">
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <div v-if="!userId" class="grant"><el-input v-model="targetName" :placeholder="t('请输入完整登录账号')" :disabled="busy"/><el-button :disabled="busy||!targetName.trim()" @click="chooseTarget">{{t('选择账号')}}</el-button></div>
    <el-alert :title="t('此授权归平台账号，组织角色和组织切换不改变授权。查看他人还须同时授予对应按钮。')" type="info" :closable="false"/>
    <div v-if="targetId" v-loading="busy" class="personal-access"><h3>{{t('菜单按钮权限')}}</h3><p>{{t('包含个人待办、在线聊天和小游戏；已有账号需在此显式授权，新账号默认授权不在登录时恢复撤权。')}}</p><el-tree ref="tree" :data="menuTree" node-key="code" show-checkbox check-strictly :default-checked-keys="selected" :props="{label:'name',children:'children'}"><template #default="{data}"><span>{{t(data.name)}}</span></template></el-tree><el-button type="primary" :disabled="busy" @click="saveRole">{{t('保存权限')}}</el-button>
      <h3>{{t('查看他人')}}</h3><div v-for="item in grants.filter(row=>row.enabled)" :key="item.ownerUserId+item.resource" class="grant"><span>{{item.ownerName||item.userName}} · {{t(item.resource==='notes'?'便签':'个人记账')}}</span><el-button type="danger" link :disabled="busy" @click="run(()=>saveGrant(item.ownerUserId,item.resource,false))">{{t('撤销')}}</el-button></div>
      <div class="grant"><el-input v-model="ownerName" :placeholder="t('请输入完整登录账号')" :disabled="busy"/><el-select v-model="resource" :disabled="busy"><el-option value="notes" :label="t('便签')"/><el-option value="accounting" :label="t('个人记账')"/></el-select><el-button :disabled="busy||!ownerName.trim()" @click="grant">{{t('授予只读访问')}}</el-button></div>
    </div>
  </el-dialog>
</template>
<style scoped>.personal-access{max-height:60vh;overflow:auto;padding:12px 0}.el-tree{margin-bottom:16px}.grant{display:flex;align-items:center;gap:12px;margin:12px 0}.grant .el-select{width:160px;flex-shrink:0}.grant span{flex:1}</style>
