<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { menuVisitsApi, type MenuVisit } from '@/api/System/Navigation/menu-visits'
import { selectedOrganizationIds, organizationOptions } from '@/api/common/management-context'
import { flushMenuVisits } from '@/modules/menu-visits'
import { moduleByResource, canOpen } from '@/modules/navigation'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import AppIcon from '@/components/common/ui/AppIcon.vue'
const auth=useAuthStore(),router=useRouter()
const rows=ref<(MenuVisit & {organizationId:string;organizationName:string})[]>([])
const loading=ref(false),error=ref(''),opening=ref('')
let abort:AbortController|undefined,disposed=false
const visibleRows=computed(()=>rows.value.filter(row=>{const module=moduleByResource(row.code);return !!module && canOpen(module,auth.profile)}).slice(0,8))
// 按当前选择的组织读取本人记录 合并后按最后访问时间排序
async function refresh(){
  abort?.abort()
  const current=new AbortController();abort=current
  loading.value=true;error.value=''
  try{
    await flushMenuVisits()
    if(disposed || current.signal.aborted)return
    const result=await Promise.all(selectedOrganizationIds.value.map(async id=>(await menuVisitsApi.recent(id,current.signal)).map(row=>({...row,organizationId:id,organizationName:organizationOptions.value.find(item=>item.id===id)?.name || ''}))))
    if(disposed || current!==abort)return
    rows.value=result.flat().sort((a,b)=>b.lastVisitedAt.localeCompare(a.lastVisitedAt))
  }catch(cause){if(!current.signal.aborted)error.value=cause instanceof Error?cause.message:t('最近访问读取失败')}
  finally{if(current===abort)loading.value=false}
}
// 点击整张菜单卡片跳转 授权仍由正常路由守卫检查
async function open(row:MenuVisit & {organizationId:string}){
  if(opening.value)return
  opening.value=row.organizationId+':'+row.code
  try{await router.push(row.path)}
  catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('页面加载失败'))}
  finally{opening.value=''}
}
onMounted(refresh)
onBeforeUnmount(()=>{disposed=true;abort?.abort()})
defineExpose({refresh})
</script>
<template>
  <section class="content-card recent-menus" v-loading="loading">
    <div class="recent-heading"><h3>{{t('最近访问')}}</h3><el-button class="icon-button action-refresh" :loading="loading" :aria-label="t('刷新列表')" @click="refresh"><AppIcon name="refresh" :size="16"/></el-button></div>
    <el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <div v-else-if="visibleRows.length" class="recent-grid">
      <button v-for="row in visibleRows" :key="row.organizationId+':'+row.code" type="button" :disabled="!!opening" @click="open(row)">
        <span class="recent-icon"><AppIcon :name="row.code" :size="20"/></span>
        <span class="recent-text">
          <strong>{{t(row.name)}}</strong>
          <small>{{selectedOrganizationIds.length>1?row.organizationName:t(moduleByResource(row.code)?.group || '')}}</small>
        </span>
        <span class="recent-count">{{t('访问 {0} 次',[row.visitCount])}}</span>
      </button>
    </div>
    <el-empty v-else-if="!loading" :description="t('暂无最近访问')" :image-size="46"/>
  </section>
</template>
<style scoped>
.recent-menus {
  margin-bottom: 16px;
  padding: 16px 18px;
  border-radius: 14px;
  background: var(--el-bg-color);
  border-color: var(--el-border-color-lighter);
  box-shadow: 0 8px 30px #23395808;
}
.recent-heading { display: flex; align-items: center; justify-content: space-between; margin-bottom: 12px; }
.recent-heading h3 { margin: 0; font-size: 14px; font-weight: 600; color: var(--el-text-color-primary); }
.recent-heading .icon-button { width: 30px; height: 30px; padding: 0; border-radius: 9px; }
.recent-grid { display: grid; grid-template-columns: repeat(4,minmax(0,1fr)); gap: 10px; }
.recent-grid > button {
  --menu-accent: var(--el-color-primary);
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
  padding: 11px 12px;
  border: 1px solid transparent;
  border-radius: 12px;
  background: var(--el-fill-color-extra-light);
  color: var(--el-text-color-primary);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: border-color .18s ease, background .18s ease;
}
.recent-grid > button:nth-child(4n+2) { --menu-accent: #159d88; }
.recent-grid > button:nth-child(4n+3) { --menu-accent: #9470d4; }
.recent-grid > button:nth-child(4n+4) { --menu-accent: #cc8b30; }
.recent-grid > button:hover { background: color-mix(in srgb,var(--menu-accent) 5%,var(--el-bg-color)); border-color: color-mix(in srgb,var(--menu-accent) 24%,var(--el-border-color-lighter)); }
.recent-grid > button:focus-visible { outline: 2px solid var(--el-color-primary); outline-offset: 3px; }
.recent-icon { display: grid; place-items: center; width: 34px; height: 34px; flex: none; color: var(--menu-accent); background: color-mix(in srgb,var(--menu-accent) 10%,var(--el-bg-color)); border-radius: 12px; }
.recent-text { display: flex; flex: 1; min-width: 0; flex-direction: column; gap: 4px; }
.recent-text strong,.recent-text small { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.recent-text strong { font-size: 13px; font-weight: 500; }
.recent-text small { font-size: 11px; color: var(--el-text-color-secondary); }
.recent-count { flex: none; padding: 4px 7px; border-radius: 6px; background: var(--el-bg-color); color: var(--el-text-color-secondary); font-size: 10px; font-variant-numeric: tabular-nums; white-space: nowrap; }
.recent-grid > button:disabled { cursor: wait; opacity: .65; }
@media(max-width:1250px) { .recent-grid { grid-template-columns: repeat(2,minmax(0,1fr)); } }
@media(max-width:560px) { .recent-menus { padding: 16px; } .recent-grid { grid-template-columns: 1fr; gap: 10px; } }
</style>
