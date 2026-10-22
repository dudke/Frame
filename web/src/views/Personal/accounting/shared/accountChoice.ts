import type { EntryContext } from '@/api/personal/accounting/accounting'
// 账户记忆按组织和用户隔离 删除账户后回退到第一个可用账户
export function accountChoice(context:EntryContext,organization:string,user:string){
  let remembered=''
  try{remembered=localStorage.getItem('accounting-account:'+organization+':'+user)||''}catch{}
  return context.accounts.find(a=>a.id===remembered)?.id||context.accounts.find(a=>a.id===context.selectedAccountId)?.id||context.accounts[0]?.id||''
}
// 切换时立即保存以便关闭窗口后仍保留选择
export function rememberAccount(id:string,organization:string,user:string){
  try{localStorage.setItem('accounting-account:'+organization+':'+user,id)}catch{}
  window.dispatchEvent(new CustomEvent('accounting-account-change',{detail:{id,organization,user}}))
}
