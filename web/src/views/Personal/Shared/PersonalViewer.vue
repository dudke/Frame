<script setup lang="ts">
import { computed, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import { personalOwners, synchronizePersonalActor, type PersonalResource } from '@/api/Personal/Shared/personal-access'
import DorpSelect from '@/components/Common/Resource/DorpSelect.vue'
import { t } from '@/i18n'

const props=defineProps<{resource:PersonalResource}>()
const auth=useAuthStore()
const allowed=computed(()=>auth.can(props.resource+':view-others'))
const single=computed(()=>selectedOrganizationIds.value.length===1)
const self=computed(()=>auth.profile?.user.id||null)
const selfName=computed(()=>auth.profile?.user.displayName||auth.profile?.user.userName||t('本人'))
// 本人显式回显 仍以空读取对象保持现有请求及维护边界
const owner=computed({get:()=>props.resource==='games-records'&&allowed.value?personalOwners[props.resource].value:personalOwners[props.resource].value||self.value,set:value=>{personalOwners[props.resource].value=allowed.value&&single.value&&(props.resource==='games-records'||value!==self.value)?value:null}})
watch(()=>auth.profile?.user.id,id=>synchronizePersonalActor(id),{immediate:true})
// 权限撤销立即恢复本人 服务端逐次校验对应按钮与操作权限
watch(allowed,value=>{if(!value)personalOwners[props.resource].value=null},{immediate:true})
</script>
<template>
  <div class="query-field personal-owner-condition">
    <span class="query-field-label">{{t('所属人')}}</span>
    <DorpSelect v-if="allowed&&single" :key="selectedOrganizationIds.join(',')" v-model="owner" :resource="resource==='notes'?'personal-note-users':resource==='games-records'?'personal-game-users':'personal-accounting-users'" :consumer="resource" action="read" value-mode="id" :clearable="resource==='games-records'" :placeholder="resource==='games-records'?t('全部用户'):undefined" :show-code="false" :aria-label="t('所属人')" />
    <el-select v-else :model-value="self" disabled :aria-label="t('所属人')"><el-option v-if="self" :value="self" :label="selfName"/></el-select>
  </div>
</template>
<style scoped>
.personal-owner-condition{min-width:0;gap:16px}.personal-owner-condition>.dorp-select,.personal-owner-condition>.el-select{flex:0 1 160px;min-width:0;width:160px;max-width:100%}.personal-owner-condition>.query-field-label{flex:0 0 auto;white-space:nowrap}
</style>
