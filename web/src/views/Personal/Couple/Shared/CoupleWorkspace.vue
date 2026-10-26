<!-- 共享空间合并入口 仅挂载当前已授权标签的业务组件 -->
<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { canOpen, moduleByResource, coupleRouteResource } from '@/modules/navigation'
import { coupleGroups, coupleSections, couplePath } from './sections'
import CouplePage from './CouplePage.vue'
import { t } from '@/i18n'
const props=defineProps<{group:string}>()
const route=useRoute(),auth=useAuthStore()
const tabs=computed(()=>{
  const group=coupleGroups.find(item=>item.section===props.group)
  return coupleSections.filter(item=>group&&(group.sections as readonly string[]).includes(item.section)&&canOpen(moduleByResource(item.resource)!,auth.profile))
})
const current=computed(()=>coupleRouteResource(route.path,route.query.tab,auth.profile))
const selected=computed(()=>tabs.value.find(item=>item.resource===current.value))
</script>
<template>
  <div class="couple-workspace page-list-layout">
    <nav v-if="tabs.length>1" class="workspace-tabs" :aria-label="t('共享空间')">
      <RouterLink v-for="tab in tabs" :key="tab.resource" :to="couplePath(tab.section)" :class="{selected:tab.resource===current}" :aria-current="tab.resource===current?'page':undefined">{{t(tab.title)}}</RouterLink>
    </nav>
    <CouplePage v-if="selected" :key="selected.resource" :section="selected.section" />
  </div>
</template>
<style scoped>
.couple-workspace{min-width:1000px;display:flex;flex-direction:column;height:100%;min-height:0}.workspace-tabs{display:flex;gap:6px;flex-shrink:0;margin:18px 24px 0;padding:5px;background:var(--el-fill-color-light);border:1px solid var(--el-border-color-lighter);border-radius:12px;width:fit-content}.workspace-tabs a{position:relative;white-space:nowrap;padding:10px 24px;border-radius:9px;text-decoration:none;color:var(--el-text-color-secondary);font-size:13px;transition:background .15s,color .15s}.workspace-tabs a:hover{color:var(--el-color-primary)}.workspace-tabs a.selected{background:var(--el-bg-color);color:var(--el-color-primary);font-weight:600;box-shadow:0 2px 7px #233a3210}.workspace-tabs a:focus-visible{outline:2px solid var(--el-color-primary);outline-offset:2px}
</style>
