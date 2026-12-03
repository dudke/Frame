<!-- 共享空间按账号和参与关系读取，沿用统一记录列表。 -->
<script setup lang="ts">
import {computed,ref,watch} from 'vue'
import {coupleApi} from '@/api/Personal/Couple/couple'
import {useAccountWork} from '@/views/Personal/Shared/useAccountWork'
import CoupleRecords from './CoupleRecords.vue'
import CoupleCalendar from './CoupleCalendar.vue'
import CoupleReminders from './CoupleReminders.vue'
import CouplePartner from './CouplePartner.vue'
import CouplePeriod from './CouplePeriod.vue'
import CouplePregnancy from './CouplePregnancy.vue'
import CoupleMemoryCalendar from './CoupleMemoryCalendar.vue'
import {coupleSections} from './sections'
import {t} from '@/i18n'
const props=defineProps<{section:string}>()
const {auth,error,run}=useAccountWork(),schedulerEnabled=ref(false)
watch(()=>[props.section,auth.profile?.user.id],()=>{schedulerEnabled.value=false;if(props.section==='reminders')void run(()=>coupleApi.home(),value=>{schedulerEnabled.value=value.schedulerEnabled})},{immediate:true})
const title=computed(()=>coupleSections.find(item=>item.section===props.section)?.title||'共享空间')
</script>
<template>
  <CouplePartner v-if="section==='home'"/>
  <CouplePeriod v-else-if="section==='period'"/>
  <CouplePregnancy v-else-if="section==='pregnancy'"/>
  <CoupleMemoryCalendar v-else-if="section==='album'"/>
  <CoupleCalendar v-else-if="section==='calendar'"/>
  <section v-else-if="section==='reminders'"><el-alert v-if="error" :title="error" type="error"/><CoupleReminders :enabled="schedulerEnabled"/></section>
  <section v-else class="couple-space page-list-layout"><h1>{{t(title)}}</h1><CoupleRecords :key="section" :kind="section" :title="title"/></section>
</template>
<style scoped>.couple-space{display:flex;flex-direction:column;flex:1;min-height:0;height:100%;gap:18px;padding:22px 24px;box-sizing:border-box}.couple-space h1{margin:0;font-size:23px}@media(max-width:760px){.couple-space{padding:16px 12px}}</style>
