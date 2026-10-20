<script setup lang="ts">
import { reactive, ref } from 'vue'
import { t } from '@/i18n'
import { coupleApi, type CoupleRecord } from '@/api/Personal/couple'
const query=reactive({category:'',minimum:0,maximum:999999999,location:'',tag:'',favorite:false}),busy=ref(false),error=ref(''),chosen=ref<CoupleRecord|null>(null),attempted=ref(false)
// 随机选择只使用后端已授权候选 双方排除项不会进入结果
async function choose(){if(busy.value)return;busy.value=true;error.value='';try{const params=new URLSearchParams(Object.fromEntries(Object.entries(query).map(([key,value])=>[key,String(value)])));chosen.value=(await coupleApi.pick(params)).item;attempted.value=true}catch(e){error.value=String(e)}finally{busy.value=false}}
</script>
<template><el-card class="picker"><h3>{{t('今天选什么')}}</h3><el-form inline label-position="top">
  <el-form-item :label="t('类型')"><el-select v-model="query.category" clearable style="width:150px"><el-option v-for="v in ['餐厅','美食','约会活动']" :key="v" :value="v" :label="t(v)"/></el-select></el-form-item>
  <el-form-item :label="t('预算下限')"><el-input-number v-model="query.minimum" :min="0"/></el-form-item><el-form-item :label="t('预算上限')"><el-input-number v-model="query.maximum" :min="0"/></el-form-item>
  <el-form-item :label="t('地点')"><el-input v-model="query.location" maxlength="300"/></el-form-item><el-form-item :label="t('标签')"><el-input v-model="query.tag" maxlength="40"/></el-form-item><el-form-item :label="t('仅收藏')"><el-switch v-model="query.favorite"/></el-form-item>
  <el-form-item><el-button class="action-query" type="primary" :loading="busy" @click="choose">{{t('随机选择')}}</el-button></el-form-item>
</el-form><el-alert v-if="error" :title="error" type="error" :closable="false"/><el-alert v-if="attempted&&!chosen" :title="t('没有符合条件的候选 请先新增候选或调整筛选和排除项')" type="info" :closable="false"/>
<div v-if="chosen"><strong>{{chosen.content.title}}</strong><p>{{chosen.content.location}} · {{chosen.content.minimumBudget}}–{{chosen.content.maximumBudget}}</p><p>{{chosen.content.notes}}</p></div></el-card></template>
