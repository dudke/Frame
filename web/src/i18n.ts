// 轻量多语言文案 不引入额外依赖 生成模块可附带独立英文词典
import { ref, watch } from 'vue'
import en from './locales/en.json'
import vi from './locales/vi.json'
import elementEn from 'element-plus/es/locale/lang/en'
import elementVi from 'element-plus/es/locale/lang/vi'
import elementZhCn from 'element-plus/es/locale/lang/zh-cn'
// 新增语言时在此登记名称 组件语言包及本地词典 在线翻译按语言编码读取
export const supportedLanguages = {
  'zh-CN': { label: '中文', locale: elementZhCn, messages: {} as Record<string, string> },
  'en-US': { label: 'English', locale: elementEn, messages: { ...en } as Record<string, string> },
  'vi-VN': { label: 'Tiếng Việt', locale: elementVi, messages: { ...vi } as Record<string, string> },
}
export type Language = keyof typeof supportedLanguages
// 校验语言编码是否已在可选列表登记
export function isSupportedLanguage(value: unknown): value is Language {
  return typeof value === 'string' && Object.hasOwn(supportedLanguages, value)
}
let stored: string | null = null
try { stored = localStorage.getItem('frame.language') } catch { /* 禁止存储时使用默认语言 */ }
export const language = ref<Language>(isSupportedLanguage(stored) ? stored : 'zh-CN')
const onlineTranslations = ref<Record<string, Record<string, string>>>({})
// 组织切换和资源刷新时整体替换在线覆盖 避免旧组织文案残留
export function setOnlineTranslations(values: Record<string, Record<string, string>>) {
  onlineTranslations.value = values
}
const dictionaries = import.meta.glob<{ default: Record<string, string> }>(
  ['./views/**/*.locale.json', './locales/*/en.json', './locales/*/*.locale.json'],
  { eager: true },
)
const dictionary = supportedLanguages['en-US'].messages
Object.assign(dictionary, ...Object.values(dictionaries).map((item) => item.default))
const sourceModules: Record<string, string> = {}
for (const [path, item] of Object.entries(dictionaries)) {
  const module = path.match(/locales\/([^/]+)\//)?.[1] ?? path.match(/Generated\/([^/]+)\//)?.[1] ?? 'Common'
  for (const source of Object.keys(item.default)) sourceModules[source] = 'Web.' + module
}
// 将既有前端词典提供给维护页面 新代码可直接使用语义化资源键
export function translationDefinitions() {
  const sources = new Set(Object.values(supportedLanguages).flatMap(item => Object.keys(item.messages)))
  return [...sources].map((source) => {
    let hash = 0xcbf29ce484222325n
    for (const byte of new TextEncoder().encode(source)) hash = BigInt.asUintN(64, (hash ^ BigInt(byte)) * 0x100000001b3n)
    const values = Object.fromEntries(Object.entries(supportedLanguages).map(([culture, item]) => [culture, item.messages[source] ?? source]))
    return { code: 'web.' + hash.toString(16).padStart(16, '0'), module:sourceModules[source] || 'Web.Common', source, values }
  })
}
// 词典支持占位符 参数按原值显示 避免把业务数据当作系统文案翻译
export function t(value: unknown, parameters: unknown[] = []): string {
  const source = value == null ? '' : String(value)
  let result = onlineTranslations.value[language.value]?.[source] ?? supportedLanguages[language.value].messages[source] ?? source
  return result.replace(/\{(\d+)\}/g, (match, index) =>
    Number(index) < parameters.length ? String(parameters[Number(index)] ?? '') : match,
  )
}
watch(
  language,
  (value) => {
    try { localStorage.setItem('frame.language', value) } catch { /* 禁止存储时仍可切换语言 */ }
    document.documentElement.lang = value
  },
  { immediate: true },
)
