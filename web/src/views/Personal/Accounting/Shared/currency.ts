import { language } from '@/i18n'
export const currencyNames:Record<string,string>={CNY:'人民币',USD:'美元',VND:'越南盾'}
// 原币展示与汇总折算统一使用 ISO 币种
export function currencyMoney(amount:number,code='CNY'){return new Intl.NumberFormat(language.value,{style:'currency',currency:code}).format(amount)}
// 币种选择按组织及用户隔离并立即记忆
export function rememberedCurrency(organization:string,user:string,fallback='CNY',available?:readonly string[]){try{const code=localStorage.getItem('accounting-currency:'+organization+':'+user)||fallback;return /^[A-Z]{3}$/.test(code)&&(!available||available.includes(code))?code:available?.includes(fallback)?fallback:available?.[0]||'CNY'}catch{return fallback}}
export function rememberCurrency(code:string,organization:string,user:string){try{localStorage.setItem('accounting-currency:'+organization+':'+user,code)}catch{}}
