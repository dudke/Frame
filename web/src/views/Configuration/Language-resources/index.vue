<!-- 页面路由 /configuration/language-resources
后端目录 api/Domains/Configuration/Language-resources
数据表 sys_language_resource
实体 LanguageResource
DTO LanguageResourceInput LanguageResourceItem
-->
<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { request } from '@/api/Common/client'
import type { FieldDefinition, FieldFilter } from '@/api/Common/admin'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { refreshAppearance } from '@/stores/appearance'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import { t, translationDefinitions, supportedLanguages } from '@/i18n'
interface Resource { code: string; module: string; culture: string; source: string; value: string; defaultValue: string; overridden: boolean; enabled: boolean }
const auth = useAuthStore(), {busy,error,run,confirm} = useIntegrationPage()
const rows=ref<Resource[]>([]), filters=ref<FieldFilter[]>([]), page=ref(1), editing=ref(false), existing=ref(false)
const draft=reactive({code:'',module:'',culture:'en-US',source:'',value:'',enabled:true})
const single=computed(()=>selectedOrganizationIds.value.length===1)
const can=(action:string)=>single.value && auth.can('language-resources:'+action)
// 仅转换展示名称，查询及保存继续使用原始模块编码。
const moduleNames:Record<string,string>={"Common":"公共功能","Web":"前端界面","Authentication":"登录与认证","Registration":"注册管理","Configuration":"配置管理","Dashboard":"工作台","Integrations":"集成配置","Logs":"日志管理","Organization":"组织管理","Personal":"个人空间","PlatformManagement":"平台管理","SystemManagement":"系统管理","AccountFeatures":"账号功能","Accounting":"个人记账","AccountingSharing":"账本共享","CodeGeneration":"代码生成","Couple":"情侣空间","CoupleV2":"情侣空间","GomokuOnline":"联机五子棋","PersonalOwnership":"个人数据归属","ServiceFiles":"服务文件","Workbook":"工作簿"}
const moduleLabel=(value:string)=>value.split('.').map(part=>moduleNames[part]?t(moduleNames[part]):(/^\p{ASCII}+$/u.test(part)?t('自定义模块'):part)).join(' · ')
const availableQueryFields = computed<FieldDefinition[]>(() => [
  { key:'module', label:'功能模块', type:'text', searchable:true, importable:false,
    choices:[...new Set(rows.value.map(row=>row.module))].sort().map(value=>({label:moduleLabel(value),value})) },
  { key:'culture', label:'语言', type:'text', searchable:true, importable:false,
    choices:Object.entries(supportedLanguages).map(([value,item])=>({label:item.label,value})) },
  { key:'source', label:'源文案', type:'text', searchable:true, importable:false },
  { key:'code', label:'文案键', type:'text', searchable:true, importable:false },
  { key:'value', label:'翻译内容', type:'text', searchable:true, importable:false },
  { key:'enabled', label:'启用', type:'boolean', searchable:true, importable:false },
  { key:'overridden', label:'已覆盖', type:'boolean', searchable:true, importable:false },
])
const queryFields = computed(() => availableQueryFields.value.slice(0,3))
// 应用查询条件并加载匹配数据
function search(values:FieldFilter[]) { filters.value=values; page.value=1 }
// 内置资源与组织覆盖在本页合并 按公共查询组件输出的条件执行相同匹配语义
const filtered = computed(() => rows.value.filter(row => filters.value.every(filter => {
  const field = availableQueryFields.value.find(item=>item.key===filter.field)
  if (!field || !filter.values.length) return false
  const actual=String(row[filter.field as keyof Resource]).toLowerCase()
  const values=filter.values.map(value=>value.toLowerCase())
  if (filter.operator==='eq') return actual===values[0]
  if (filter.operator==='in') return values.includes(actual)
  if (filter.operator==='contains') return actual.includes(values[0]!)
  if (filter.operator==='notContains') return !actual.includes(values[0]!)
  return false
})))
const pageSize=ref(Math.min(20,auth.settings?.maxPageSize||20))
const pageSizes=computed(()=>[...new Set([20,50,100,auth.settings?.maxPageSize||20].filter(size=>size<=(auth.settings?.maxPageSize||20)))].sort((a,b)=>a-b))
const items=computed(()=>filtered.value.slice((page.value-1)*pageSize.value,page.value*pageSize.value))
watch(()=>filtered.value.length,()=>{page.value=Math.max(1,Math.min(page.value,Math.ceil(filtered.value.length/pageSize.value)))})
// 读取当前功能数据并更新加载状态
async function load(){
  if(!single.value)return
  const result=await request<Resource[]>('/language-resources')
  const sourceCodes=new Map(result.filter(row=>row.source).map(row=>[row.source,row.code]))
  const byCode=new Map(result.map(row=>[row.code+':'+row.culture,row]))
  for(const item of translationDefinitions()){
    const code=sourceCodes.get(item.source) || item.code
    for(const [culture,value] of [['zh-CN',item.source],['en-US',item.english]]){
      const id=code+':'+culture, saved=byCode.get(id)
      if(saved){
        if(saved.source!==item.source)throw new Error(t('语言资源键冲突，请使用独立文案键'))
        if(code.startsWith('web.'))saved.defaultValue=value!
      }else{
        const row:Resource={code,module:result.find(row=>row.code===code)?.module || item.module,culture:culture!,source:item.source,value:value!,defaultValue:value!,overridden:false,enabled:true}
        result.push(row);byCode.set(id,row)
      }
    }
  }
  rows.value=result
}
// 读取所选记录并打开详情
function open(row?:Resource){existing.value=!!row;Object.assign(draft,row || {code:'',module:'Web.Common',culture:filters.value.find(item=>item.field==='culture' && item.operator==='eq')?.values[0] || 'en-US',source:'',value:'',enabled:true});editing.value=true}
// 提交当前编辑内容并处理保存结果
async function save(){
  if(!can('update'))return
  await request('/language-resources/'+encodeURIComponent(draft.code.trim())+'/'+draft.culture,{method:'PUT',body:{module:draft.module,source:draft.source,value:draft.value,enabled:draft.enabled}})
  editing.value=false;await refreshAppearance();await load()
}
// 确认删除并刷新当前列表
async function remove(row:Resource){
  await confirm('删除覆盖后恢复内置默认文案；自定义资源则不再提供翻译，是否继续？')
  await request('/language-resources/'+encodeURIComponent(row.code)+'/'+row.culture,{method:'DELETE'})
  await refreshAppearance();await load()
}
onMounted(()=>run(load))
</script>
<template>
  <section class="resource-page integration-page language-page">
    <el-alert :title="t('组织范围：修改后前后端的新请求使用新翻译；停用或删除覆盖后使用内置文案。')" type="info" :closable="false" />
    <el-alert v-if="!single" :title="t('请选择一个组织维护语言资源')" type="warning" :closable="false" />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div class="content-card language-content">
      <h3>{{ t('语言资源维护') }}</h3>
      <FieldQuery :fields="queryFields" :available-fields="availableQueryFields"
        preference-key="frame.query-fields.language-resources" :initial-filters="filters" @search="search">
        <template #after-query><el-button class="action-create" v-if="can('update')" type="success" :disabled="busy" @click="open()"><AppIcon name="plus" :size="16" />{{ t('新增') }}</el-button></template>
        <template #actions><RefreshButton class="action-refresh" :aria-label="t('刷新列表')" :disabled="busy || !single" @click="run(load)" /></template>
      </FieldQuery>
      <div class="language-table"><el-table :data="items" height="100%" border v-loading="busy">
        <el-table-column prop="module" :label="t('功能模块')" min-width="130" align="center"><template #default="{row}">{{moduleLabel(row.module)}}</template></el-table-column>
        <el-table-column prop="code" :label="t('文案键')" min-width="210" align="center" show-overflow-tooltip />
        <el-table-column prop="culture" :label="t('语言')" width="100" align="center" />
        <el-table-column prop="source" :label="t('源文案')" min-width="230" align="center" show-overflow-tooltip />
        <el-table-column prop="value" :label="t('翻译内容')" min-width="260" align="center" show-overflow-tooltip />
        <el-table-column :label="t('状态')" width="110" align="center"><template #default="{row}"><el-tag :type="!row.enabled?'info':row.overridden?'warning':'success'">{{ t(!row.enabled?'已停用':row.overridden?'已覆盖':'内置') }}</el-tag></template></el-table-column>
        <el-table-column :label="t('操作')" width="150" align="center" fixed="right"><template #default="{row}"><el-button class="action-edit" link type="primary" @click="open(row)"><AppIcon name="edit" :size="16" />{{ t(can('update')?'编辑':'查看') }}</el-button><el-button class="action-delete" v-if="can('delete') && row.overridden" link type="danger" :disabled="busy" @click="run(()=>remove(row),'删除成功')"><AppIcon name="delete" :size="16" />{{ t('删除') }}</el-button></template></el-table-column>
      </el-table></div>
      <div class="table-footer"><span>{{ t('共 {0} 条',[filtered.length.toLocaleString()]) }}</span><el-pagination v-model:current-page="page" v-model:page-size="pageSize" :page-sizes="pageSizes" :total="filtered.length" layout="sizes, prev, pager, next, jumper" @size-change="page=1" /></div>
    </div>
    <el-dialog v-model="editing" :title="t(existing?'语言资源详情':'新增语言资源')" draggable width="min(820px,94vw)" :close-on-click-modal="false">
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <el-form label-width="100px" :disabled="busy || !can('update')" class="language-form">
        <el-form-item :label="t('文案键')" required><el-input v-model="draft.code" :disabled="existing" maxlength="150" placeholder="web.orders.title" /></el-form-item>
        <el-form-item :label="t('功能模块')" required><el-select v-model="draft.module" :disabled="existing" filterable allow-create><el-option v-for="value in [...new Set(rows.map(row=>row.module))]" :key="value" :value="value" :label="moduleLabel(value)" /></el-select></el-form-item>
        <el-form-item :label="t('语言')" required><el-select v-model="draft.culture" :disabled="existing"><el-option v-for="(item,code) in supportedLanguages" :key="code" :label="item.label" :value="code" /></el-select></el-form-item>
        <el-form-item :label="t('启用')"><el-switch v-model="draft.enabled" /></el-form-item>
        <el-form-item :label="t('源文案')" class="full"><el-input v-model="draft.source" :readonly="existing" type="textarea" :rows="2" maxlength="4000" /></el-form-item>
        <el-form-item :label="t('翻译内容')" required class="full"><el-input v-model="draft.value" type="textarea" :rows="4" maxlength="4000" show-word-limit /></el-form-item>
        <p class="full help">{{ t('保留源文案中的参数索引，例如 {0} 和 {1}；参数值不会被翻译。') }}</p>
      </el-form>
      <template #footer><el-button class="action-close" @click="editing=false"><AppIcon name="close" :size="16" />{{ t('取消') }}</el-button><el-button class="action-save" v-if="can('update')" type="primary" :loading="busy" @click="run(save,'保存成功')"><AppIcon name="check" :size="16" />{{ t('保存') }}</el-button></template>
    </el-dialog>
  </section>
</template>
<style scoped>
.language-page{height:calc(100dvh - 140px);display:flex;flex-direction:column;gap:12px;min-height:450px}.language-content{flex:1;min-height:0;display:flex;flex-direction:column;padding:20px}.language-content :deep(.field-query){flex-shrink:0;margin-bottom:20px}.language-table{flex:1;min-height:160px}.table-footer{flex-shrink:0;margin-top:16px;gap:12px;flex-wrap:wrap}.table-footer .el-pagination{max-width:100%;overflow-x:auto}.language-form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 20px}.full{grid-column:1/-1}.help{color:var(--el-text-color-secondary);font-size:13px;margin:0}@media(max-width:700px){.language-form{grid-template-columns:1fr}}
</style>
