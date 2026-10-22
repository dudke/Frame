<!--
页面路由 /personal/accounting/currencies
-->
<script setup lang="ts">
import { h } from 'vue'
import PersonalViewer from '@/views/personal/shared/PersonalViewer.vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import type { Module } from '@/components/common/resource/resource'
import { accountingApi } from '@/api/personal/accounting/accounting'
import { canPersonal, personalOwners } from '@/api/personal/shared/personal-access'
import { t, language } from '@/i18n'
const can=(permission:string)=>canPersonal('accounting',permission)
const module:Module={resource:'accounting-currencies',title:'汇率维护',description:'',group:'个人空间',queryFields:[{key:'code'},{key:'name'},{key:'updatedAt'}],fields:[{key:'code',label:'币种编码',required:true,maxLength:3,createOnly:true},{key:'decimals',label:'金额小数位',required:true,type:'number',default:2,createOnly:true},{key:'name',label:'币种名称',required:true,maxLength:80},{key:'quoteDirection',label:'报价方向',type:'select',required:true,default:'foreign-to-cny',choices:[{value:'foreign-to-cny',label:'1 外币 = 多少人民币'},{value:'cny-to-foreign',label:'1 人民币 = 多少外币'}]},{key:'quotedRate',label:'汇率',required:true,type:'number',default:1}],columns:[{key:'code',label:'币种编码',width:120},{key:'name',label:'币种名称',width:160},{key:'conversion',label:'换算关系',width:330},{key:'updatedAt',label:'修改时间',format:'date',width:190}]}
// 页面编辑常见报价方向 服务端统一换算并保留历史流水快照
const state=useResourceList(module,{can:action=>['read','create','update'].includes(action)&&can('accounting-currencies:'+action),requests:{fields:()=>accountingApi.fields('currencies'),page:(query,signal)=>accountingApi.page('currencies',query,signal),get:accountingApi.currencyDetail,save:(row,body)=>row?accountingApi.saveCurrency(row.id,{...body,version:row.updatedAt}):accountingApi.createCurrency({...body,code:String(body.code||'').trim().toUpperCase()})},cell:(row,column)=>column.key==='conversion'?h('span',{class:'rate-equation'},'1 '+t(String(row.baseCurrency)==='CNY'?'人民币':String(row.name||row.baseCurrency))+' = '+new Intl.NumberFormat(language.value,{maximumFractionDigits:4}).format(Number(row.quotedRate))+' '+t(String(row.quoteCurrency)==='CNY'?'人民币':String(row.name||row.quoteCurrency))):undefined})
</script>
<template><ResourceList :state="state" @reset="personalOwners.accounting.value=null"><template #query-conditions><PersonalViewer resource="accounting" /></template><template #field-decimals="{form}"><el-input-number v-model="form.decimals" :min="0" :max="2" :precision="0"/></template><template #field-quoteDirection="{form}"><el-select v-model="form.quoteDirection" :disabled="(state.editRecord.value?.code||form.code)==='CNY'" @change="form.quotedRate=Number(form.quotedRate)>0?Number((1/Number(form.quotedRate)).toFixed(4)):undefined"><el-option value="foreign-to-cny" :label="t('1 外币 = 多少人民币')"/><el-option value="cny-to-foreign" :label="t('1 人民币 = 多少外币')"/></el-select></template><template #field-quotedRate="{form}"><div class="quote-editor"><span>1 {{t(form.quoteDirection==='cny-to-foreign'?'人民币':String(form.name||state.editRecord.value?.name||form.code||'币种'))}} =</span><el-input-number :model-value="Number(form.quotedRate??1)" :precision="4" :min="0.0001" :max="1000000" :controls="false" :disabled="(state.editRecord.value?.code||form.code)==='CNY'" @update:model-value="form.quotedRate=$event"/><span>{{t(form.quoteDirection==='cny-to-foreign'?String(form.name||state.editRecord.value?.name||form.code||'币种'):'人民币')}}</span></div></template></ResourceList></template>
<style scoped>.quote-editor{display:flex;align-items:center;gap:10px;width:100%;font-size:13px;white-space:nowrap}.quote-editor .el-input-number{flex:1;min-width:110px}</style>
