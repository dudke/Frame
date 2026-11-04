<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { request } from '@/api/Common/client'
import { selectedOrganizationIds } from '@/api/Common/management-context'
import { useAuthStore } from '@/stores/auth'
import { refreshAppearance } from '@/stores/appearance'
import { useIntegrationPage } from '@/components/Common/Resource/useIntegrationPage'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'
interface Setting { code: string; name: string; value: string; defaultValue: string; minimum: number; maximum: number; unit: string; description: string; scope: string; usingDefaults: boolean }
const auth = useAuthStore(), { busy, error, run, confirm } = useIntegrationPage()
const loading=ref(false)
const rows = ref<Setting[]>([]), values = reactive<Record<string, number>>({})
const canUpdate = computed(() => !loading.value && selectedOrganizationIds.value.length === 1 && auth.can('system-config:update'))
const dirty=computed(()=>rows.value.some(row=>values[row.code]!==Number(row.value)))
const groups=computed(()=>{
  const queries=new Set(['MaxPageSize','MaxFilterCount','MaxFilterValues','MaxFilterLength','MaxTreeNodes'])
  const key=(row:Setting)=>row.code.split(':').at(-1) || ''
  return [
    {title:'列表与查询',description:'控制列表容量和筛选规模',icon:'search',items:rows.value.filter(row=>queries.has(key(row)))},
    {title:'文件与导入导出',description:'设置文件容量和批量处理上限',icon:'upload',items:rows.value.filter(row=>!queries.has(key(row))&&key(row)!=='DashboardDays')},
    {title:'工作台',description:'设置统计趋势的展示范围',icon:'activity',items:rows.value.filter(row=>key(row)==='DashboardDays')},
  ]
})
const columns=computed(()=>[[groups.value[0]!,groups.value[2]!],[groups.value[1]!]])
let version=0
// 按当前组织读取参数 旧请求不能覆盖新组织的输入
async function load() {
  const requestVersion=++version
  if(selectedOrganizationIds.value.length!==1){rows.value=[];loading.value=false;return}
  loading.value=true
  try{
    const result=await request<Setting[]>('/system/runtime-settings')
    if(requestVersion!==version)return
    for(const row of result)values[row.code]=Number(row.value)
    rows.value=result
    error.value=''
  }finally{if(requestVersion===version)loading.value=false}
}
// 提交当前编辑内容并处理保存结果
async function save() {
  if (!canUpdate.value) return
  await confirm('保存后对当前组织的新请求立即生效，是否继续？')
  await request('/system/runtime-settings', { method: 'PUT', body: Object.fromEntries(rows.value.map(row => [row.code, String(values[row.code])])) })
  await refreshAppearance(); await load()
}
// 清空筛选状态并重新加载数据
async function reset() {
  if (!canUpdate.value) return
  await confirm('恢复默认值会删除当前组织的参数覆盖，改用配置文件默认值，是否继续？')
  await request('/system/runtime-settings/overrides', {method:'DELETE'})
  await refreshAppearance(); await load()
}
// 切换组织立即清空旧值并读取新参数
watch(()=>selectedOrganizationIds.value.join(','),()=>{rows.value=[];void load().catch(cause=>{error.value=cause instanceof Error?cause.message:t('数据读取失败')})})
onMounted(() => run(load))
onBeforeUnmount(()=>{version++})
</script>
<template>
  <section class="runtime-parameters">
    <header class="runtime-toolbar">
      <div><h3>{{t('实时参数')}}</h3><p>{{t('按使用场景调整运行限制')}}</p></div>
      <div class="runtime-actions"><span v-if="dirty" class="runtime-dirty">{{t('有未保存修改')}}</span><RefreshButton class="action-refresh" :aria-label="t('刷新')" :disabled="busy||loading" @click="run(load)" /><el-button class="action-reset" plain :disabled="busy||!canUpdate" @click="run(reset,'保存成功')"><AppIcon name="check" :size="16" />{{t('恢复默认值')}}</el-button><el-button class="action-save" type="primary" :disabled="!canUpdate||!dirty" :loading="busy" @click="run(save,'保存成功')"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></div>
    </header>
    <el-alert v-if="rows.some(row=>row.usingDefaults)" :title="t('已保存参数与服务默认值不兼容，当前使用服务默认值，请修正后保存或恢复默认值。')" type="warning" :closable="false" show-icon />
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
    <el-form v-loading="busy||loading" :disabled="busy||!canUpdate" class="runtime-groups" label-position="top">
      <div v-for="(column,index) in columns" :key="index" class="runtime-column">
        <section v-for="group in column" v-show="group.items.length" :key="group.title" class="runtime-group">
          <header class="runtime-group-heading"><div class="runtime-group-icon"><AppIcon :name="group.icon" :size="19" /></div><div><h4>{{t(group.title)}}</h4><p>{{t(group.description)}}</p></div><span>{{group.items.length}}</span></header>
          <div v-for="row in group.items" :key="row.code" class="runtime-setting">
            <div class="runtime-setting-copy"><label :for="'runtime-'+row.code">{{t(row.name)}}</label><p>{{t(row.description)}}</p></div>
            <div class="runtime-setting-value"><div class="runtime-number"><el-input-number :id="'runtime-'+row.code" v-model="values[row.code]" :aria-label="t(row.name)" :min="row.minimum" :max="row.maximum" :precision="0" controls-position="right" /><span>{{t(row.unit)}}</span></div><small>{{t('默认值')}} {{row.defaultValue}} {{t(row.unit)}}</small></div>
          </div>
        </section>
      </div>
    </el-form>
    <p class="runtime-footnote"><AppIcon name="permissions" :size="14" />{{t('保存后对新请求生效，恢复默认值将撤销自定义设置')}}</p>
  </section>
</template>
<style scoped>
.runtime-parameters{padding:8px 0 4px}.runtime-toolbar{display:flex;justify-content:space-between;align-items:center;gap:20px;margin-bottom:20px}.runtime-toolbar h3{margin:0;font-size:17px;font-weight:600}.runtime-toolbar p{margin:7px 0 0;font-size:12px;color:var(--el-text-color-secondary)}.runtime-actions{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.runtime-actions .el-button+.el-button{margin-left:0}.runtime-dirty{font-size:12px;color:var(--el-color-warning);margin-right:6px}.runtime-parameters>.el-alert{margin-bottom:14px}.runtime-groups{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:20px;align-items:start}.runtime-column{display:flex;flex-direction:column;gap:20px;min-width:0}.runtime-group{border:1px solid var(--el-border-color-lighter);border-radius:12px;background:var(--el-bg-color);overflow:hidden}.runtime-group-heading{display:flex;align-items:center;gap:12px;padding:18px 20px;background:var(--el-fill-color-extra-light);border-bottom:1px solid var(--el-border-color-lighter)}.runtime-group-icon{display:grid;place-items:center;width:36px;height:36px;flex-shrink:0;border-radius:10px;background:var(--el-color-primary-light-9);color:var(--el-color-primary)}.runtime-group-heading h4{font-size:14px;font-weight:600;margin:0}.runtime-group-heading p{font-size:11px;color:var(--el-text-color-secondary);margin:5px 0 0}.runtime-group-heading>span{margin-left:auto;font-size:12px;color:var(--el-text-color-placeholder)}.runtime-setting{display:flex;align-items:center;justify-content:space-between;gap:18px;padding:18px 20px;border-bottom:1px solid var(--el-border-color-extra-light)}.runtime-setting:last-child{border-bottom:0}.runtime-setting-copy{min-width:0}.runtime-setting-copy label{font-size:13px;font-weight:500;color:var(--el-text-color-primary)}.runtime-setting-copy p{font-size:11px;line-height:1.7;color:var(--el-text-color-secondary);margin:6px 0 0}.runtime-setting-value{flex-shrink:0;text-align:right}.runtime-number{display:flex;align-items:center;gap:8px}.runtime-number .el-input-number{width:130px}.runtime-number>span{width:28px;font-size:12px;color:var(--el-text-color-secondary);text-align:left}.runtime-setting-value small{display:block;margin-top:6px;font-size:10px;color:var(--el-text-color-placeholder);padding-right:36px}.runtime-footnote{display:flex;align-items:center;gap:7px;margin:18px 0 0;font-size:11px;color:var(--el-text-color-secondary);line-height:1.7}@media(max-width:1150px){.runtime-groups{grid-template-columns:1fr}.runtime-toolbar{flex-wrap:wrap}}@media(max-width:600px){.runtime-setting{align-items:flex-start;gap:12px;padding:16px}.runtime-group-heading{padding:16px}.runtime-number .el-input-number{width:105px}.runtime-actions{width:100%}.runtime-setting-copy p{font-size:10px}}
</style>
