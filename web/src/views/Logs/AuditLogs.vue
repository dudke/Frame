<script setup lang="ts">
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import { t } from '@/i18n'
import { moduleLabels, statusLabels } from './log-labels'
const module = {resource:'audit-logs', title:'审计日志', description:'查询业务变更、操作账号和链路', group:'日志审计', readonly:true,
 queryFields:[{key:'module'},{key:'action'},{key:'userName'},{key:'target'},{key:'traceId'},{key:'createdAt'}],
 fields:[{key:'module',label:'业务模块',type:'select',choices:[{value:'config',label:'系统配置'},{value:'dictionary',label:'字典'},{value:'mail',label:'邮件维护'},{value:'redis',label:'Redis维护'},{value:'scheduled-jobs',label:'定时任务维护'}]},
 {key:'action',label:'操作',type:'select',choices:[{value:'config:save',label:'维护系统配置'},{value:'dictionary:save',label:'维护字典'},{value:'dictionary:delete',label:'删除字典'},{value:'mail:configure',label:'配置邮件'},{value:'redis:configure',label:'配置Redis'},{value:'scheduled-jobs:create',label:'新增定时任务'},{value:'scheduled-jobs:update',label:'修改定时任务'},{value:'scheduled-jobs:trigger',label:'立即执行'},{value:'scheduled-jobs:delete',label:'删除定时任务'}]}],
 columns:[{key:'module',label:'业务模块',width:150},{key:'action',label:'操作',width:180},{key:'target',label:'业务对象',width:220},
 {key:'userName',label:'操作账号'},{key:'clientIp',label:'客户端地址',width:160},{key:'traceId',label:'链路标识',width:250},{key:'createdAt',label:'操作时间',format:'date',width:190}]} satisfies Module
const auditActions: Record<string,string> = {'config:save':'维护系统配置','dictionary:save':'维护字典','dictionary:delete':'删除字典','mail:configure':'配置邮件','redis:configure':'配置Redis','scheduled-jobs:create':'新增定时任务','scheduled-jobs:update':'修改定时任务','scheduled-jobs:trigger':'立即执行','scheduled-jobs:delete':'删除定时任务'}
const state = useResourceList(module, {
  format: (value, column) => column.key === 'module' ? t(({config:'系统配置',dictionary:'字典',mail:'邮件维护',redis:'Redis维护','scheduled-jobs':'定时任务维护'} as Record<string,string>)[String(value)] || moduleLabels[String(value)] || String(value))
    : column.key === 'action' ? t(auditActions[String(value)] || String(value))
    : column.key === 'statusCode' ? String(value)+'（'+t(statusLabels[String(value)] || '其他状态')+'）' : undefined,
  requests: {
    page: (query, signal) => adminApi.page(module.resource, query, signal),
    fields: () => adminApi.fields(module.resource), get: id => adminApi.get(module.resource,id),
    remove: id => adminApi.remove(module.resource,id),
    save: (record, body) => record ? adminApi.update(module.resource,record.id,body) : adminApi.create(module.resource,body),
    export: filters => adminApi.export(module.resource,module.title,filters),
  },
})
</script>
<template><ResourceList :state="state" /></template>
