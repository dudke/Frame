<script setup lang="ts">
import { computed } from 'vue'
import { organizationOptions } from '@/api/common/management-context'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
const value = defineModel<string[]>({default:()=>[]})
const props = defineProps<{disabled?:boolean}>()
const auth = useAuthStore()
const emit = defineEmits<{change:[]}>()
const options = computed(()=>organizationOptions.value.filter(x=>auth.profile?.isAdministrator || x.permissions.includes('users:create')))
const selected = computed({get:()=>auth.profile?.isAdministrator?value.value:value.value[0] || '',set:(next:string|string[])=>{value.value=Array.isArray(next)?next:next?[next]:[];emit('change')}})
</script>
<template>
  <el-select v-model="selected" :multiple="!!auth.profile?.isAdministrator" :disabled="disabled" filterable :placeholder="t('选择所属组织')" style="width:100%"><el-option v-for="item in options" :key="item.id" :label="item.name" :value="item.id" /></el-select>
</template>
