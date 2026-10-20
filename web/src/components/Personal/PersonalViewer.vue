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
  <div v-if="allowed" class="personal-viewer">
    <el-button class="action-view" type="primary" plain :disabled="!single" @click="expanded=!expanded"><AppIcon name="users" :size="16" />{{t('查看他人')}}</el-button>
    <template v-if="single&&(expanded||owner)">
      <span class="viewer-label">{{t('查看对象')}}</span>
      <DorpSelect :key="selectedOrganizationIds.join(',')" v-model="owner" :resource="resource==='notes'?'personal-note-users':'personal-accounting-users'" :consumer="resource" action="read" value-mode="id" />
      <el-button class="action-view" text @click="mine">{{t('查看本人')}}</el-button>
    </template>
    <span v-if="readonly" class="viewer-readonly">{{t('仅查看当前组织成员的数据')}}</span>
  </div>
</template>

<style scoped>
.personal-viewer{display:flex;align-items:center;gap:10px;flex-wrap:wrap;margin:0 0 18px;padding:12px 16px;border:1px solid var(--el-border-color-lighter);border-radius:12px;background:var(--el-bg-color)}.personal-viewer .el-select{width:240px;max-width:100%}.personal-viewer .el-button{margin-left:0}.viewer-label{font-size:12px;color:var(--el-text-color-secondary)}.viewer-readonly{font-size:11px;color:var(--el-text-color-placeholder);margin-left:auto}@media(max-width:680px){.personal-viewer{padding:12px}.viewer-readonly{margin-left:0;width:100%}.personal-viewer .el-select{width:200px}}
</style>
