// 轻量双语文案 不引入额外依赖 生成模块可附带独立英文词典
import { ref, watch } from 'vue'
import en from './locales/en.json'
export type Language = 'zh-CN' | 'en-US'
const stored = localStorage.getItem('frame.language')
export const language = ref<Language>(stored === 'en-US' ? 'en-US' : 'zh-CN')
const onlineTranslations = ref<Record<string, Record<string, string>>>({})
/** 组织切换和资源刷新时整体替换在线覆盖 避免旧组织文案残留 */
export function setOnlineTranslations(values: Record<string, Record<string, string>>) {
  onlineTranslations.value = values
}
const dictionaries = import.meta.glob<{ default: Record<string, string> }>(
  ['./views/Generated/**/*.locale.json', './locales/*/en.json', './locales/*/*.locale.json'],
  { eager: true },
)
const dictionary: Record<string, string> = {
  ...en,
  ...Object.assign({}, ...Object.values(dictionaries).map((item) => item.default)),
}
const sourceModules: Record<string, string> = {}
for (const [path, item] of Object.entries(dictionaries)) {
  const module = path.match(/locales\/([^/]+)\//)?.[1] ?? path.match(/Generated\/([^/]+)\//)?.[1] ?? 'Common'
  for (const source of Object.keys(item.default)) sourceModules[source] = 'Web.' + module
}
/** 将既有前端词典提供给维护页面 新代码可直接使用语义化资源键 */
export function translationDefinitions() {
  return Object.entries(dictionary).map(([source, english]) => {
    let hash = 0xcbf29ce484222325n
    for (const byte of new TextEncoder().encode(source)) hash = BigInt.asUintN(64, (hash ^ BigInt(byte)) * 0x100000001b3n)
    return { code: 'web.' + hash.toString(16).padStart(16, '0'), module:sourceModules[source] || 'Web.Common', source, english }
  })
}
/** 运行时注册业务字段中文名与英文名 不改变数据库描述或业务数据 */
export function registerTranslations(values: Record<string, string>) {
  Object.assign(dictionary, values)
}
/** 词典支持占位符 参数按原值显示 避免把业务数据当作系统文案翻译 */
export function t(value: unknown, parameters: unknown[] = []): string {
  const source = value == null ? '' : String(value)
  let result = onlineTranslations.value[language.value]?.[source] ?? (language.value === 'en-US' ? dictionary[source] || source : source)
  return result.replace(/\{(\d+)\}/g, (match, index) =>
    Number(index) < parameters.length ? String(parameters[Number(index)] ?? '') : match,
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
