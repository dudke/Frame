import { ref } from 'vue'
import type { RouteLocationNormalized } from 'vue-router'
import type { Profile } from '@/api/Common/admin'
import { canOpen, coupleRouteResource, moduleByResource, navigation } from '@/modules/navigation'
export interface WorkspaceTab { id:string; fullPath:string; path:string; resource:string; title:string }
export const workspaceTabs=ref<WorkspaceTab[]>([])
export const workspaceTabLimit=20
let scope=''
const storageKey=()=> 'frame.workspace-tabs.'+scope
function allowed(tab:WorkspaceTab,profile:Profile){if(tab.id==='overview')return !!profile.organizationId;const module=moduleByResource(tab.resource);return !!module&&canOpen(module,profile)}
function persist(){try{sessionStorage.setItem(storageKey(),JSON.stringify(workspaceTabs.value))}catch{/* 存储不可用时仍保留本次打开的页签 */}}
export function syncWorkspaceTabs(profile:Profile|null){
  const next=profile?profile.user.id+':'+(profile.organizationId||'account'):''
  if(next!==scope){scope=next;workspaceTabs.value=[];if(scope)try{const saved:unknown=JSON.parse(sessionStorage.getItem(storageKey())||'[]');if(Array.isArray(saved))workspaceTabs.value=saved.filter((item):item is WorkspaceTab=>item&&typeof item.id==='string'&&typeof item.fullPath==='string'&&typeof item.path==='string'&&typeof item.title==='string'&&typeof item.resource==='string'&&item.fullPath.startsWith('/')).slice(0,workspaceTabLimit)}catch{}}
  workspaceTabs.value=profile?workspaceTabs.value.filter(tab=>allowed(tab,profile)):[]
  if(scope)persist()
}
export function workspaceTabFor(route:RouteLocationNormalized,profile:Profile|null):WorkspaceTab|null{
  if(!profile||route.meta.public||!route.name||(!route.meta.resource&&route.name!=='overview'))return null
  const resource=coupleRouteResource(route.path,route.query.tab,profile)||String(route.meta.resource||'')
  const entry=navigation(profile).find(item=>item.path.split('?')[0]===route.path)
  return {id:String(route.name),fullPath:route.fullPath,path:route.path,resource,title:entry?.label||(route.name==='todos-capture'||route.name==='todos-detail'?String(route.meta.title):undefined)||moduleByResource(resource)?.title||String(route.meta.title||'工作台')}
}
export function canOpenWorkspaceTab(route:RouteLocationNormalized,profile:Profile|null){
  syncWorkspaceTabs(profile)
  // 守卫只检查页签身份，完整导航与标题在成功进入页面后生成一次。
  if(!profile||route.meta.public||!route.name||(!route.meta.resource&&route.name!=='overview'))return true
  return workspaceTabs.value.some(item=>item.id===String(route.name))||workspaceTabs.value.length<workspaceTabLimit
}
export function rememberWorkspaceTab(route:RouteLocationNormalized,profile:Profile|null){syncWorkspaceTabs(profile);const tab=workspaceTabFor(route,profile);if(!tab)return;const existing=workspaceTabs.value.find(item=>item.id===tab.id);if(existing)Object.assign(existing,tab);else if(workspaceTabs.value.length<workspaceTabLimit)workspaceTabs.value.push(tab);persist()}
export function closeWorkspaceTab(id:string){workspaceTabs.value=workspaceTabs.value.filter(item=>item.id!==id);persist()}
