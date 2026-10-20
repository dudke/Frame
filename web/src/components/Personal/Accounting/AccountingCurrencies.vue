<script setup lang="ts">
import { h } from 'vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import type { Module } from '@/components/common/resource/resource'
import { accountingApi } from '@/api/Personal/Accounting/accounting'
import { canPersonal } from '@/api/Personal/personal-access'
import { currencyNames } from './currency'
import { t, language } from '@/i18n'
const can=(permission:string)=>canPersonal('accounting',permission)
const module:Module={resource:'accounting-currencies',title:'汇率维护',description:'',group:'个人空间',queryFields:[{key:'code'},{key:'name'},{key:'updatedAt'}],fields:[{key:'name',label:'币种名称',required:true,maxLength:80},{key:'quotedRate',label:'汇率',required:true,type:'number'}],columns:[{key:'code',label:'币种编码',width:120},{key:'name',label:'币种名称',width:160},{key:'conversion',label:'换算关系',width:330},{key:'updatedAt',label:'修改时间',format:'date',width:190}]}
// 页面编辑常见报价方向 服务端统一换算并保留历史流水快照
const state=useResourceList(module,{can:action=>['read','update'].includes(action)&&can('accounting-currencies:'+action),requests:{fields:()=>accountingApi.fields('currencies'),page:(query,signal)=>accountingApi.page('currencies',query,signal),get:accountingApi.currencyDetail,save:(row,body)=>accountingApi.saveCurrency(row!.id,{...body,version:row?.updatedAt})},cell:(row,column)=>column.key==='conversion'?h('span',{class:'rate-equation'},'1 '+t(currencyNames[String(row.baseCurrency)]||String(row.baseCurrency))+' = '+new Intl.NumberFormat(language.value,{maximumFractionDigits:4}).format(Number(row.quotedRate))+' '+t(currencyNames[String(row.quoteCurrency)]||String(row.quoteCurrency))):undefined})
</script>
<template><ResourceList :state="state"><template #field-quotedRate="{form}"><div class="quote-editor"><span>1 {{t(state.editRecord.value?.code==='VND'?'人民币':currencyNames[String(state.editRecord.value?.code)]||'人民币')}} =</span><el-input-number :model-value="Number(form.quotedRate||1)" :precision="4" :min="0.0001" :max="1000000" :controls="false" :disabled="state.editRecord.value?.code==='CNY'" @update:model-value="form.quotedRate=$event"/><span>{{t(state.editRecord.value?.code==='VND'?'越南盾':'人民币')}}</span></div></template></ResourceList></template>
<style scoped>.quote-editor{display:flex;align-items:center;gap:10px;width:100%;font-size:13px;white-space:nowrap}.quote-editor .el-input-number{flex:1;min-width:110px}</style>
