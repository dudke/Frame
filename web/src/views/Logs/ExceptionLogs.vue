<script setup lang="ts">
import type { Module } from '@/components/common/resource/resource'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import { formatLogValue } from './log-labels'
const module = {resource:'exception-logs', title:'异常日志', description:'查询异常类型、请求信息和定位链路', group:'日志审计', readonly:true, fields:[],
 queryFields:[{key:'userName'},{key:'path'},{key:'exceptionType'},{key:'traceId'},{key:'statusCode'},{key:'createdAt'}],
 columns:[{key:'userName',label:'操作账号'},{key:'exceptionType',label:'异常类型',width:220},{key:'summary',label:'异常说明',width:270},
 {key:'httpMethod',label:'请求方法',width:100},{key:'path',label:'请求路径',width:220},{key:'statusCode',label:'状态码',width:210},
 {key:'clientIp',label:'客户端地址',width:160},{key:'createdAt',label:'发生时间',format:'date',width:190}]} satisfies Module
const state = useResourceList(module, {
  format: formatLogValue,

})
</script>
<template><ResourceList :state="state" /></template>
