<!--
页面路由 /personal/accounting/templates
-->
<script setup lang="ts">
import { computed, ref } from 'vue'
import PersonalViewer from '@/views/personal/shared/PersonalViewer.vue'
import ResourceList from '@/components/common/resource/ResourceList.vue'
import { useResourceList } from '@/components/common/resource/useResourceList'
import type { Module } from '@/components/common/resource/resource'
import { accountingApi, type EntryContext } from '@/api/personal/accounting/accounting'
import { canPersonal, personalOwners } from '@/api/personal/shared/personal-access'
import { currencyNames, currencyMoney } from './currency'
import { t } from '@/i18n'
const can=(permission:string)=>canPersonal('accounting',permission)
const context=ref<EntryContext>({accounts:[],categories:[],maxUploadMB:0})
const choices=[{value:'expense',label:'支出'},{value:'income',label:'收入'}]
const module:Module={resource:'accounting-templates',title:'快捷模板',description:'',group:'个人空间',queryFields:[{key:'name'},{key:'createdAt'},{key:'updatedAt'}],fields:[{key:'name',label:'模板名称',required:true,maxLength:80},{key:'kind',label:'收支类型',type:'select',choices,default:'expense',required:true},{key:'categoryId',label:'分类',required:true},{key:'currency',label:'币种',type:'select',default:'CNY',choices:Object.entries(currencyNames).map(([value,label])=>({value,label})),required:true},{key:'amount',label:'金额',type:'number',required:true},{key:'tags',label:'标签',maxLength:200}],columns:[{key:'name',label:'模板名称',width:180},{key:'kind',label:'收支类型',width:100},{key:'categoryName',label:'分类',width:220},{key:'currency',label:'币种',width:100},{key:'amount',label:'金额',width:130},{key:'tags',label:'标签',width:180}]}
// 模板配置沿用标准列表查询 编辑与删除流程
const state=useResourceList(module,{can:action=>can('accounting-templates:'+action),requests:{fields:()=>accountingApi.fields('templates'),page:async(query,signal)=>{const result=await accountingApi.templatePage(query,signal);return{...result,items:result.items.map(row=>({...row,__rowKey:row.id,categoryName:categoryName(row.categoryId)}))}},get:accountingApi.templateDetail,save:(row,body)=>accountingApi.saveTemplate({...body,version:row?.updatedAt},row?.id),remove:async id=>{const row=state.rows.value.find(row=>row.id===id);if(row)await accountingApi.deleteTemplate(id,String(row.updatedAt))}},format:(value,column)=>column.key==='kind'?t(value==='income'?'收入':'支出'):undefined,beforeReload:load})
// 名称上下文只在本页请求一次
async function load(){if(!context.value.categories.length)context.value={...context.value,...await accountingApi.templateContext()}}
// 以两级路径展示分类
function categoryName(id:unknown){const child=context.value.categories.find(c=>c.id===id);const parent=context.value.categories.find(c=>c.id===child?.parentId);return child?(parent?parent.name+' / ':'')+child.name:'—'}
const options=computed(()=>context.value.categories)
</script>
<template><ResourceList :state="state" @reset="personalOwners.accounting.value=null"><template #query-conditions><PersonalViewer resource="accounting" /></template><template #field-kind="{form}"><el-select v-model="form.kind" @change="form.categoryId=null"><el-option v-for="item in choices" :key="item.value" :value="item.value" :label="t(item.label)"/></el-select></template><template #field-categoryId="{form}"><el-select v-model="form.categoryId" filterable><el-option v-for="item in options.filter(c=>c.kind===form.kind&&!options.some(child=>child.parentId===c.id))" :key="item.id" :value="item.id" :label="categoryName(item.id)"/></el-select></template><template #field-currency="{form}"><el-select v-model="form.currency"><el-option v-for="currency in context.currencies||[]" :key="currency.code" :value="currency.code" :label="currency.name"/></el-select></template><template #field-amount="{form}"><el-input-number :model-value="Number(form.amount||0)" @update:model-value="form.amount=$event" :min="10**(-(context.currencies?.find(c=>c.code===form.currency)?.decimals??2))" :precision="context.currencies?.find(c=>c.code===form.currency)?.decimals??2" :max="999999999999.99"/></template></ResourceList></template>
