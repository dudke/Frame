<script setup lang="ts">
import { adminApi } from '@/api/admin'
import type { Module } from '@/components/common/resource/resource'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import { t } from '@/i18n'
import { moduleLabels, statusLabels } from './log-labels'
const module = {resource:'exception-logs', title:'异常日志', description:'查询异常类型、请求信息和定位链路', group:'日志审计', readonly:true, fields:[],
 queryFields:[{key:'userName'},{key:'path'},{key:'exceptionType'},{key:'traceId'},{key:'statusCode'},{key:'createdAt'}],
 columns:[{key:'userName',label:'操作账号'},{key:'exceptionType',label:'异常类型',width:220},{key:'summary',label:'异常说明',width:270},
 {key:'httpMethod',label:'请求方法',width:100},{key:'path',label:'请求路径',width:220},{key:'statusCode',label:'状态码',width:210},
 {key:'clientIp',label:'客户端地址',width:160},{key:'createdAt',label:'发生时间',format:'date',width:190}]} satisfies Module
const auditActions: Record<string,string> = {'config:save':'维护系统配置','dictionary:save':'维护字典','dictionary:delete':'删除字典'}
const state = useResourceList(module, {
  format: (value, column) => column.key === 'module' ? t(({config:'系统配置',dictionary:'字典'} as Record<string,string>)[String(value)] || moduleLabels[String(value)] || String(value))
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
