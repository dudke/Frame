<script setup lang="ts">
import { computed } from 'vue'
import DorpSelect from './resource/DorpSelect.vue'
defineProps<{ type: string; loginOrganization?: boolean; refreshKey?: number; disabled?: boolean }>()
const value = defineModel<string>({ default: '' })
const selected = computed({ get: () => value.value || null, set: (next: string | null) => { value.value = next || '' } })
</script>
<template>
  <DorpSelect v-model="selected" :resource="'dictionary:' + type" :login-organization="loginOrganization" :refresh-key="refreshKey" :disabled="disabled" />
</template>
