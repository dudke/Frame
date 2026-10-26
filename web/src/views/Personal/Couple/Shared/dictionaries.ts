// 业务选项从平台内置字典和空间字典读取，不随组织筛选变化。
import { ref, watch } from 'vue'
import { optionsApi, type Option } from '@/api/Common/options'
import { personalScopeIds as selectedOrganizationIds } from '@/api/Personal/Shared/scope'
import { runtimeSettings } from '@/stores/appearance'
export const coupleDictionaryTypes=['visibility','period_visibility','status','flow','mood','counter','leap_policy','short_policy','anniversary_category','wish_category','event_category','checklist_category','question_preset','kind','priority','lifecycle','interaction','rsvp','reminder_ahead'] as const
export function useCoupleDictionaries(){
  const entries=ref<Record<string,Option[]>>({}),error=ref('')
  let version=0
  watch(()=>selectedOrganizationIds.value.join(','),async()=>{
    const current=++version;entries.value={};error.value=''
    if(selectedOrganizationIds.value.length!==1)return
    try{const result=await Promise.all(coupleDictionaryTypes.map(async key=>{
        const rows:Option[]=[],pageSize=Math.min(50,runtimeSettings.value?.maxPageSize||20)
        let page=1
        while(current===version){const batch=await optionsApi.get('dictionary:couple_'+key,{page:page++,pageSize});rows.push(...batch);if(batch.length<pageSize)break}
        return [key,rows] as const
      }))
      if(current!==version)return
      entries.value=Object.fromEntries(result)
    }catch(cause){if(current===version)error.value=cause instanceof Error?cause.message:String(cause)}
  },{immediate:true})
  const label=(type:string,code:string)=>entries.value[type]?.find(item=>item.code===code)?.name||(/[a-z_]/i.test(code)?'—':code)
  return{entries,error,label}
}
