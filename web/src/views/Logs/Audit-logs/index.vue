<!-- 页面路由 /logs/audit-logs
后端目录 api/Domains/Logs/Audit-logs
数据表 log_audit
实体 BusinessAuditLog
-->
<script setup lang="ts">
import type { Module } from '@/components/Common/Resource/resource'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import { auditModuleLabels, auditActionLabels, logChoices, formatLogValue } from '@/views/Logs/Shared/log-labels'
const module = {resource:'audit-logs', title:'审计日志', description:'查询业务变更、操作账号和链路', group:'日志审计', readonly:true,
 queryFields:[{key:'module'},{key:'action'},{key:'userName'},{key:'target'},{key:'traceId'},{key:'createdAt'}],
 fields:[{key:'module',label:'业务模块',type:'dorp',dorp:'dictionary:sys_audit_module'},
 {key:'action',label:'操作',type:'dorp',dorp:'dictionary:sys_audit_action'}],
 columns:[{key:'module',label:'业务模块',width:150},{key:'action',label:'操作',width:180},{key:'target',label:'业务对象',width:220},
 {key:'userName',label:'操作账号'},{key:'clientIp',label:'客户端地址',width:160},{key:'traceId',label:'链路标识',width:250},{key:'createdAt',label:'操作时间',format:'date',width:190}]} satisfies Module
const state = useResourceList(module, {
  format: formatLogValue,

})
</script>
<template><ResourceList :state="state" /></template>
