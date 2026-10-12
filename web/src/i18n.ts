// 轻量双语文案 不引入额外依赖 生成模块可附带独立英文词典
import { ref, watch } from 'vue'
import en from './locales/en.json'
export type Language = 'zh-CN' | 'en-US'
const stored = localStorage.getItem('frame.language')
export const language = ref<Language>(stored === 'en-US' ? 'en-US' : 'zh-CN')
const dictionaries = import.meta.glob<{ default: Record<string, string> }>(
  ['./views/Generated/**/*.locale.json', './locales/*/en.json'],
  { eager: true },
)
const dictionary: Record<string, string> = {
  ...en,
  ...Object.assign({}, ...Object.values(dictionaries).map((item) => item.default)),
}
/** 运行时注册业务字段中文名与英文名 不改变数据库描述或业务数据。 */
export function registerTranslations(values: Record<string, string>) {
  Object.assign(dictionary, values)
}
/** 词典支持占位符 所有参数在显示时翻译 用户输入无匹配时保留原文。 */
export function t(value: unknown, parameters: unknown[] = []): string {
  const source = value == null ? '' : String(value)
  let result = language.value === 'en-US' ? dictionary[source] || source : source
  return result.replace(/\{(\d+)\}/g, (match, index) =>
    Number(index) < parameters.length ? t(parameters[Number(index)]) : match,
  )
}
watch(
  language,
  (value) => {
    localStorage.setItem('frame.language', value)
    document.documentElement.lang = value
  },
  { immediate: true },
)
