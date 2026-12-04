<!--
页面路由 /personal/couple/reminders
-->
<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { h } from 'vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import { coupleApi } from '@/api/Personal/Couple/couple'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import type { Module } from '@/components/Common/Resource/resource'
import { matchesLocalFields, queryField } from '@/components/Common/Resource/resource'

defineProps<{enabled:boolean}>()
const config:Module={resource:'couple-reminders',title:'提醒中心',description:'最近50条提醒',group:'个人空间',readonly:true,
  fields:[{key:'title',label:'标题'},{key:'content',label:'内容',type:'textarea'},{key:'read',label:'阅读状态'}],columns:[{key:'title',label:'标题',width:240},{key:'content',label:'内容',width:380},{key:'read',label:'阅读状态',width:110},{key:'createdAt',label:'记录时间',format:'date',width:180}]}
const fields = [queryField('read', '阅读状态', 'boolean'), queryField('title', '标题'), queryField('createdAt', '记录时间', 'date')]
// 最近提醒复用公共列表与分页 已读状态由现有通知服务维护
const state:ReturnType<typeof useResourceList>=useResourceList(config,{can:action=>action==='read',requests:{
  fields: async () => fields,
  page: async (query) => {
    const rows = (await coupleApi.notices()).map(row => ({ ...row, read: !!row.readAt }))
      .filter(row => matchesLocalFields(row, query.filters || [], fields))
    const start = (query.page - 1) * query.pageSize
    return { items: rows.slice(start, start + query.pageSize), total: rows.length, page: query.page, pageSize: query.pageSize }
  },
}, format: (value, column) => column.key === 'read' ? t(value ? '已读' : '未读') : undefined, actions:row=>row.readAt?[]:[h(ElButton,{link:true,class:'action-save',onClick:()=>void state.run('read:'+row.id,async()=>{await coupleApi.read(row.id);await state.load()})},()=>[h(AppIcon,{name:'settings',size:15}),t('标记已读')])],actionWidth:180})
</script>
<template><ResourceList :state="state" class="couple-reminder-list"><template #context>
  <p class="reminder-summary">{{t('最近50条提醒')}}</p>
  <el-alert v-if="!enabled" :title="t('调度未启用 提醒已保存但不会自动投递')" type="warning" :closable="false"/>
  <p>{{t('在对应记录中设置提醒 提前天数与时间 私人记录不能提醒伴侣')}}</p>
</template></ResourceList></template>

<style scoped>.couple-reminder-list{flex:1;min-height:0;display:flex;flex-direction:column}.reminder-summary{color:var(--el-text-color-secondary);font-size:13px}.couple-reminder-list :deep(.resource-body){flex:1;min-height:0}.couple-reminder-list :deep(.resource-table-card){display:flex;flex-direction:column;min-height:0}.couple-reminder-list :deep(.virtual-table){flex:1;min-height:260px}.couple-reminder-list :deep(.table-footer){margin-top:auto;flex-shrink:0}</style>
