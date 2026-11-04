<script setup lang="ts">
import {nextTick,ref,watch} from 'vue'
import {useRoute,useRouter} from 'vue-router'
import {useAuthStore} from '@/stores/auth'
import {workspaceTabs,syncWorkspaceTabs,closeWorkspaceTab} from '@/modules/workspace-tabs'
import {t} from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const route=useRoute(),router=useRouter(),auth=useAuthStore(),bar=ref<HTMLElement>()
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
<template><nav ref="bar" class="workspace-tabs" :aria-label="t('已打开的菜单')"><div v-for="tab in workspaceTabs" :key="tab.id" class="workspace-tab" :class="{active:String(route.name)===tab.id}"><button class="tab-open" :aria-current="String(route.name)===tab.id?'page':undefined" :title="t(tab.title)" @click="router.push(tab.fullPath)"><AppIcon :name="tab.resource||'home'" :size="15"/><span>{{t(tab.title)}}</span></button><el-tooltip :content="t(workspaceTabs.length===1?'至少保留一个页签':'关闭页签')"><button class="tab-close" :disabled="workspaceTabs.length===1" :aria-label="t('关闭页签：{0}',[tab.title])" @click="close(tab.id)"><AppIcon name="close" :size="13"/></button></el-tooltip></div></nav></template>
<style scoped>
.workspace-tabs{display:flex;align-items:center;gap:6px;overflow-x:auto;flex:0 0 auto;padding:8px 20px;border-bottom:1px solid var(--el-border-color-lighter);background:var(--el-bg-color)}.workspace-tab{display:flex;align-items:center;flex-shrink:0;border:1px solid var(--el-border-color-light);border-radius:7px;background:var(--el-fill-color-blank)}.workspace-tab.active{border-color:var(--el-color-primary);background:var(--el-color-primary-light-9);color:var(--el-color-primary)}.tab-open,.tab-close{display:inline-flex;align-items:center;justify-content:center;gap:6px;border:0;background:transparent;color:inherit;cursor:pointer}.tab-open{padding:7px 8px 7px 10px;font:inherit;font-size:12px;white-space:nowrap}.tab-close{width:25px;height:28px}.tab-close:hover:not(:disabled){color:var(--el-color-danger)}.tab-close:disabled{cursor:default;opacity:.3}.tab-open:focus-visible,.tab-close:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:2px}
</style>
