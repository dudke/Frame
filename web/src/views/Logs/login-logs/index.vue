<!-- 页面路由 /logs/login-logs
后端目录 api/Domains/logs/login-logs
数据表 log_login_log
实体 LoginLog
-->
<!-- 上线记录查询与详情页面 -->
<script setup lang="ts">
import { onBeforeUnmount, onMounted } from 'vue'
import { t } from '@/i18n'
import { formatOnlineDuration } from '@/components/common/format/online-duration'
import { useManagementScope } from '@/components/common/resource/useManagementScope'
import type { Module } from '@/components/common/resource/resource'

import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
const module = {
  resource: 'login-logs',
  title: '上线记录',
  description: '按登录、当前在线和断开连接筛选；断开时间以服务器确认时间为准',
  queryFields: [{ key: 'recordType' }, { key: 'userName', dorp: 'users' }, { key: 'createdAt' }, { key: 'isSuccess' }, { key: 'clientIp' }, { key: 'disconnectedAt' }, { key: 'onlineSeconds' }],
  group: '日志审计',
  readonly: true,
  fields: [{ key: 'recordType', label: '记录状态', type: 'select', choices: ['登录', '当前在线', '断开连接'].map(value => ({ label: value, value })) }],
  columns: [
    { key: 'userName', label: '登录账号' },
    { key: 'clientType', label: '客户端类型', width: 120 },
    { key: 'recordType', label: '记录状态', width: 120 },
    { key: 'onlineSeconds', label: '在线时长', width: 135 },
    { key: 'isSuccess', label: '登录结果', format: 'status', width: 100 },
    { key: 'reason', label: '结果说明' },
    { key: 'clientIp', label: '登录者 IP', width: 160 },
    { key: 'loginMethod', label: '登录方式', width: 100 },
    { key: 'userAgent', label: '浏览器与设备', width: 260 },
    { key: 'createdAt', label: '记录时间', format: 'date', width: 180 },
    { key: 'connectedAt', label: '上线时间', format: 'date', width: 180 },
    { key: 'lastSeenAt', label: '最后心跳', format: 'date', width: 180 },
    { key: 'disconnectedAt', label: '确认断开时间', format: 'date', width: 180 },
  ],
} satisfies Module

const scope = useManagementScope(module.resource, true, async () => {
  await state.reset()
})

const state: ReturnType<typeof useResourceList> = useResourceList(module, {
  format: (value, column) => column.key === 'clientType' ? t(value === 'mini-program' ? '微信小程序' : value === 'web' ? 'Web 网页' : '历史未区分') : column.key === 'onlineSeconds' ? formatOnlineDuration(value) : column.key === 'recordType' || column.key === 'reason' ? t(String(value ?? '')) : column.key === 'clientIp' ? (String(value) === '::1' ? '127.0.0.1' : String(value).replace(/^::ffff:/, '')) : undefined,
  initialize: scope.initialize,
  canPermission: scope.canPermission,
  can: scope.can,

})
let timer: ReturnType<typeof setInterval> | undefined
onMounted(() => { timer = setInterval(() => { if (!document.hidden && !state.loading.value && !state.busy.value) void state.load() }, 10000) })
onBeforeUnmount(() => clearInterval(timer))
</script>
<template><ResourceList :scope="scope" :state="state"></ResourceList></template>
