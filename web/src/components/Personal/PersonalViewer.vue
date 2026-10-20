<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { selectedOrganizationIds } from '@/api/common/management-context'
import { personalOwners, personalReadOnly, synchronizePersonalActor, type PersonalResource } from '@/api/Personal/personal-access'
import DorpSelect from '@/components/common/resource/DorpSelect.vue'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import { t } from '@/i18n'

const props=defineProps<{resource:PersonalResource}>()
const auth=useAuthStore(),expanded=ref(false)
const allowed=computed(()=>auth.can(props.resource+':view-others'))
const single=computed(()=>selectedOrganizationIds.value.length===1)
const owner=computed({get:()=>personalOwners[props.resource].value,set:value=>{personalOwners[props.resource].value=value}})
const readonly=computed(()=>personalReadOnly(props.resource))
watch(()=>auth.profile?.user.id,id=>synchronizePersonalActor(id),{immediate:true})
// 权限撤销或组织切换后清除选择 服务端仍在每个请求中再次校验
watch(()=>[allowed.value,selectedOrganizationIds.value.join(',')],()=>{if(!allowed.value||!single.value)owner.value=null;expanded.value=false},{immediate:true})
// 显式回到本人后恢复原有维护动作
function mine(){owner.value=null;expanded.value=false}
</script>

<template>
  <span v-if="allowed" class="personal-viewer">
    <el-popover v-model:visible="expanded" trigger="click" placement="bottom-end" :width="320" :disabled="!single">
      <template #reference><el-button class="action-view viewer-trigger" :class="{'viewer-active':readonly}" type="primary" plain :disabled="!single"><AppIcon name="users" :size="16" />{{t('查看他人')}}<span v-if="readonly" class="viewer-dot" /><AppIcon name="chevron" :size="12" /></el-button></template>
      <div class="viewer-popover"><label>{{t('查看对象')}}</label><DorpSelect :key="selectedOrganizationIds.join(',')" v-model="owner" :resource="resource==='notes'?'personal-note-users':'personal-accounting-users'" :consumer="resource" action="read" value-mode="id" /><div class="viewer-footer"><span v-if="readonly">{{t('仅查看当前组织成员的数据')}}</span><el-button class="action-view" link type="primary" @click="mine">{{t('查看本人')}}</el-button></div></div>
    </el-popover>
  </span>
</template>
<style scoped>
.personal-viewer{display:inline-flex;align-items:center;vertical-align:middle;flex-shrink:0}.viewer-trigger{gap:6px;border-radius:8px;margin:0;transition:box-shadow .2s}.viewer-trigger:hover{box-shadow:0 3px 10px #386e9c12}.viewer-active{box-shadow:inset 0 0 0 1px var(--el-color-primary-light-5)}.viewer-dot{width:5px;height:5px;background:var(--el-color-primary);border-radius:50%}.viewer-popover{padding:5px}.viewer-popover label{display:block;font-size:12px;color:var(--el-text-color-secondary);margin:0 0 10px}.viewer-popover :deep(.dorp-select),.viewer-popover :deep(.el-select){width:100%}.viewer-footer{display:flex;align-items:center;justify-content:flex-end;gap:10px;margin-top:13px}.viewer-footer>span{font-size:10px;color:var(--el-text-color-placeholder);margin-right:auto}.viewer-footer .el-button{margin:0}
</style>
