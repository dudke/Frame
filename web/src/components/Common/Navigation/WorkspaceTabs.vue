<script setup lang="ts">
import {computed,nextTick,onMounted,onUnmounted,ref,watch} from 'vue'
import {useRoute,useRouter} from 'vue-router'
import {useAuthStore} from '@/stores/auth'
import {workspaceTabs,syncWorkspaceTabs,closeWorkspaceTab} from '@/modules/workspace-tabs'
import {t} from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const route=useRoute(),router=useRouter(),auth=useAuthStore(),bar=ref<HTMLElement>()
const menu=ref<{id:string;x:number;y:number}|null>(null)
const menuIndex=computed(()=>workspaceTabs.value.findIndex(tab=>tab.id===menu.value?.id))
function dismissMenu(){menu.value=null}
function openMenu(event:MouseEvent,id:string){menu.value={id,x:Math.max(0,Math.min(event.clientX,window.innerWidth-160)),y:Math.max(0,Math.min(event.clientY,window.innerHeight-160))}}
function onKeydown(event:KeyboardEvent){if(event.key==='Escape')dismissMenu()}
onMounted(()=>{window.addEventListener('click',dismissMenu);window.addEventListener('blur',dismissMenu);window.addEventListener('resize',dismissMenu);window.addEventListener('keydown',onKeydown)})
onUnmounted(()=>{window.removeEventListener('click',dismissMenu);window.removeEventListener('blur',dismissMenu);window.removeEventListener('resize',dismissMenu);window.removeEventListener('keydown',onKeydown)})
async function closeGroup(action:'left'|'right'|'self'|'others'){
  const index=menuIndex.value, target=workspaceTabs.value[index]
  dismissMenu()
  if(!target)return
  const removed=workspaceTabs.value.filter((tab,i)=>action==='left'?i<index:action==='right'?i>index:action==='self'?tab.id===target.id:tab.id!==target.id)
  if(!removed.length||removed.length===workspaceTabs.value.length)return
  if(removed.some(tab=>tab.id===String(route.name))){
    const next=action==='self'?(workspaceTabs.value[index+1]||workspaceTabs.value[index-1]):target
    if(!next||await router.push(next.fullPath))return
  }
  removed.forEach(tab=>closeWorkspaceTab(tab.id))
}
watch(()=>auth.profile,syncWorkspaceTabs,{immediate:true})
watch(()=>route.fullPath,async()=>{await nextTick();bar.value?.querySelector('[aria-current="page"]')?.scrollIntoView({block:'nearest',inline:'nearest'})})
async function close(id:string){
  if(workspaceTabs.value.length===1)return
  const index=workspaceTabs.value.findIndex(tab=>tab.id===id)
  if(index<0)return
  if(String(route.name)===id){const next=workspaceTabs.value[index+1]||workspaceTabs.value[index-1];if(!next)return;const failure=await router.push(next.fullPath);if(failure)return}
  closeWorkspaceTab(id)
}
</script>
<template><nav ref="bar" class="workspace-tabs" :aria-label="t('已打开的菜单')"><div v-for="tab in workspaceTabs" :key="tab.id" class="workspace-tab" :class="{active:String(route.name)===tab.id}" @contextmenu.prevent="openMenu($event,tab.id)"><button class="tab-open" :aria-current="String(route.name)===tab.id?'page':undefined" :title="t(tab.title)" @click="router.push(tab.fullPath)"><AppIcon :name="tab.resource||'home'" :size="15"/><span>{{t(tab.title)}}</span></button><el-tooltip :content="t(workspaceTabs.length===1?'至少保留一个页签':'关闭页签')"><button class="tab-close" :disabled="workspaceTabs.length===1" :aria-label="t('关闭页签：{0}',[tab.title])" @click="close(tab.id)"><AppIcon name="close" :size="13"/></button></el-tooltip></div></nav><Teleport to="body"><div v-if="menu" class="workspace-tab-menu" :style="{left:menu.x+'px',top:menu.y+'px'}" @click.stop>
<button :disabled="menuIndex<=0" @click="closeGroup('left')"><AppIcon name="sidebar-collapse" :size="15"/>{{t('关闭左侧')}}</button>
<button :disabled="menuIndex<0||menuIndex===workspaceTabs.length-1" @click="closeGroup('right')"><AppIcon name="sidebar-expand" :size="15"/>{{t('关闭右侧')}}</button>
<button :disabled="workspaceTabs.length<=1" @click="closeGroup('self')"><AppIcon name="close" :size="15"/>{{t('关闭自己')}}</button>
<button :disabled="workspaceTabs.length<=1" @click="closeGroup('others')"><AppIcon name="delete" :size="15"/>{{t('关闭其他')}}</button>
</div></Teleport></template>
<style scoped>
.workspace-tabs{display:flex;align-items:center;gap:6px;overflow-x:auto;flex:0 0 auto;padding:8px 20px;border-bottom:1px solid var(--el-border-color-lighter);background:var(--el-bg-color)}.workspace-tab{display:flex;align-items:center;flex-shrink:0;border:1px solid var(--el-border-color-light);border-radius:7px;background:var(--el-fill-color-blank)}.workspace-tab.active{border-color:var(--el-color-primary);background:var(--el-color-primary-light-9);color:var(--el-color-primary)}.tab-open,.tab-close{display:inline-flex;align-items:center;justify-content:center;gap:6px;border:0;background:transparent;color:inherit;cursor:pointer}.tab-open{padding:7px 8px 7px 10px;font:inherit;font-size:12px;white-space:nowrap}.tab-close{width:25px;height:28px}.tab-close:hover:not(:disabled){color:var(--el-color-danger)}.tab-close:disabled{cursor:default;opacity:.3}.tab-open:focus-visible,.tab-close:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:2px}
.workspace-tab-menu{position:fixed;z-index:3000;min-width:150px;padding:4px;border:1px solid var(--el-border-color-light);border-radius:6px;background:var(--el-bg-color-overlay);box-shadow:var(--el-box-shadow-light)}.workspace-tab-menu button{display:flex;align-items:center;gap:8px;width:100%;padding:8px;border:0;border-radius:4px;background:transparent;color:var(--el-text-color-primary);text-align:left;cursor:pointer}.workspace-tab-menu button:hover:not(:disabled){background:var(--el-fill-color-light);color:var(--el-color-danger)}.workspace-tab-menu button:disabled{color:var(--el-text-color-disabled);cursor:default}
</style>
