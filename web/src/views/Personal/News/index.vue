<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { request } from '@/api/Common/client'
import type { FieldFilter } from '@/api/Common/admin'
import { queryField } from '@/components/Common/Resource/resource'
import FieldQuery from '@/components/Common/Resource/FieldQuery.vue'
import RichTextBody from '@/components/Common/Content/RichTextBody.vue'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'

interface Item { id?:string; title:string; chineseTitle:string|null; url:string; description:string; publishedAt:string|null; collectedAt?:string; rank?:number }
interface NewsPage { items:Item[]; total:number; updatedAt:string|null; failed:boolean }
const route = useRoute()
const github = computed(() => route.meta.resource === 'news-github')
const fields = [queryField('title','标题'), queryField('description','摘要'), queryField('collectedAt','采集时间','date')]
const items = ref<Item[]>([]), updatedAt = ref<string|null>(null), failed = ref(false), loading = ref(false), error = ref('')
const selected = ref<Item|null>(null), readme = ref(''), detailLoading = ref(false), detailError = ref('')
const filters = ref<FieldFilter[]>([]), current = ref(false)
let sequence = 0, detailSequence = 0
let loadAbort: AbortController | undefined, detailAbort: AbortController | undefined
const filtered = computed(() => items.value.filter(item => filters.value.every(filter => {
  if (filter.field === 'collectedAt') {
    const value = new Date(item.collectedAt || '').getTime()
    return filter.values.length === 2 && value >= Date.parse(filter.values[0]!) && value < Date.parse(filter.values[1]!)
  }
  const values = (filter.field === 'title' ? [item.title,item.chineseTitle || ''] : [item.description]).map(value => value.toLowerCase())
  const value = values.join(' ')
  const terms = filter.values.map(v => v.toLowerCase())
  if(filter.operator === 'eq') return terms.some(term => values.includes(term))
  if(filter.operator === 'notContains') return !value.includes(terms[0] || '')
  if(filter.operator === 'in') return terms.some(term => values.includes(term))
  return value.includes(terms[0] || '')
})))
async function load(live = false) {
  loadAbort?.abort()
  const controller = new AbortController(); loadAbort = controller
  const id = ++sequence; loading.value = true; error.value = ''
  const range = filters.value.find(filter => filter.field === 'collectedAt' && filter.values.length === 2)
  try {
    if (range) {
      const params = new URLSearchParams({pageSize:'50', from:range.values[0]!, to:range.values[1]!})
      if (github.value) params.set('history', 'true')
      const base = '/personal/news/' + (github.value ? 'github' : 'chatgpt')
      const all:Item[] = []; let page = 1, total = 0, result:NewsPage
      do {
        params.set('page', String(page++)); result = await request<NewsPage>(base + '?' + params, { signal: controller.signal })
        if (id !== sequence) return
        all.push(...result.items); total = result.total
      } while (all.length < total && result.items.length > 0)
      const now = new Date()
      if (github.value && Date.parse(range.values[0]!) <= now.getTime() && now.getTime() < Date.parse(range.values[1]!)) {
        const today = await request<Item[]>('/personal/news/github/today', { timeout: 30000, signal: controller.signal })
        if (id !== sequence) return
        all.unshift(...today.map((item, index) => ({ ...item, collectedAt: now.toISOString(), rank:index+1 })))
      }
      items.value = all; updatedAt.value = result!.updatedAt; failed.value = result!.failed; current.value = false
    } else if (github.value && live) {
      const data = await request<Item[]>('/personal/news/github/today', { timeout: 30000, signal: controller.signal })
      if(id !== sequence) return
      items.value = data.map((item, index) => ({...item, collectedAt:new Date().toISOString(), rank:index+1})); updatedAt.value = new Date().toISOString(); failed.value = false; current.value = true
    } else {
      const data = await request<NewsPage>('/personal/news/' + (github.value ? 'github' : 'chatgpt') + '?pageSize=5', { signal: controller.signal })
      if(id !== sequence) return
      items.value = data.items; updatedAt.value = data.updatedAt; failed.value = data.failed; current.value = false
    }
  } catch { if(id === sequence) error.value = live ? '资讯获取失败，请稍后重试。' : '资讯加载失败，请稍后重试。' }
  finally { if(id === sequence) loading.value = false }
}
function search(value:FieldFilter[]) { detailAbort?.abort(); filters.value = value; selected.value = null; detailSequence++; void load(github.value) }

async function open(item:Item) {
  detailAbort?.abort()
  const controller = new AbortController(); detailAbort = controller
  selected.value = item; readme.value = ''; detailError.value = ''; detailLoading.value = false
  const id = ++detailSequence
  if (!github.value) return
  detailLoading.value = true
  try { const text = await request<string>('/personal/news/github/readme?repository=' + encodeURIComponent(item.title), { timeout: 30000, signal: controller.signal }); if(id === detailSequence) readme.value = text }
  catch { if(id === detailSequence) detailError.value = 'README 获取失败，请通过项目链接查看。' }
  finally { if(id === detailSequence) detailLoading.value = false }
}
function start() { detailAbort?.abort(); sequence++; detailSequence++; selected.value=null; filters.value=[]; items.value=[]; void load(github.value) }
watch(github, start)
onMounted(start)
onBeforeUnmount(() => { sequence++; detailSequence++; loadAbort?.abort(); detailAbort?.abort() })
function date(value?:string|null) { if (!value) return '—'; const d = new Date(value); return Number.isNaN(d.getTime()) ? value : d.toLocaleString() }
</script>
<template>
  <section class="resource-page page-list-layout news-page">
    <header class="page-heading"><div><h2>{{ github ? 'GitHub 热点' : 'ChatGPT 热点' }}</h2><p>{{ github ? '默认查看当前 GitHub 日榜；可按采集时间查询历史快照。' : 'OpenAI 官方资讯，按发布时间显示最近五条。' }}</p></div><span v-if="updatedAt" class="updated">最近采集：{{ date(updatedAt) }}</span></header>
    <el-alert v-if="failed" title="资讯源暂时不可用，正在显示已保存的数据。" type="warning" :closable="false" show-icon />
    <el-alert v-if="error" :title="error" type="error" :closable="false" show-icon />
    <FieldQuery :fields="fields" :available-fields="fields" :default-count="3" :preference-key="github ? 'query:news-github-v2' : 'query:news-chatgpt-v2'" @search="search">
      <template #actions><el-button @click="load(github)" :loading="loading"><AppIcon name="refresh" :size="16" />刷新列表</el-button></template>
    </FieldQuery>
    <div class="news-split">
      <section class="list-panel" aria-label="热点列表">
        <header class="panel-heading"><div><h3>{{ github ? (current ? '当前 GitHub 日榜' : '历史采集记录') : 'OpenAI 官方资讯' }}</h3><p>{{ github ? 'GitHub Trending 排名 · 北京时间' : '按发布时间排序，非热度排名' }}</p></div><span class="item-count">{{ filtered.length }} 条</span></header>
        <div class="list-scroll" v-loading="loading">
          <el-empty v-if="!filtered.length && !loading" :description="'没有找到相关资讯'" />
          <article v-for="(item,index) in filtered" :key="item.id || item.url" class="item" :class="{ active: selected?.url === item.url }" @click="open(item)" @keydown.enter="open(item)" @keydown.space.prevent="open(item)" tabindex="0" role="button" :aria-pressed="selected?.url === item.url">
            <span class="rank">{{ String(item.rank || index+1).padStart(2,'0') }}</span>
            <div class="item-body"><div class="item-title">{{ item.chineseTitle || item.title }}</div><div v-if="item.chineseTitle" class="original">{{ item.title }}</div><div v-else-if="!github" class="translation-state">中文翻译暂不可用</div><p>{{ item.description || '点击查看详情' }}</p><span class="meta">{{ github ? '采集于 ' + date(item.collectedAt) : '发布于 ' + date(item.publishedAt) }}</span></div>
            <span class="arrow" aria-hidden="true">›</span>
          </article>
        </div>
      </section>
      <section class="detail-panel" aria-label="热点详情">
        <header class="panel-heading"><div><h3>详情</h3><p v-if="selected">{{ github ? '项目介绍与 README' : '资讯摘要与原文' }}</p></div><el-tag v-if="selected" effect="plain">{{ github ? 'GITHUB' : 'OPENAI' }}</el-tag></header>
        <div v-if="selected" class="detail-scroll" v-loading="detailLoading">
          <div class="detail-content"><h2>{{ selected.chineseTitle || selected.title }}</h2><div class="detail-original" v-if="selected.chineseTitle">{{ selected.title }}</div><p class="detail-intro">{{ selected.description }}</p><a class="source-link" :href="selected.url" target="_blank" rel="noopener noreferrer">{{ github ? '访问 GitHub 项目' : '阅读 OpenAI 官方原文' }} ↗</a>
            <div class="detail-divider"></div><h3>{{ github ? '项目 README' : '资讯摘要' }}</h3><el-alert v-if="detailError" :title="detailError" type="warning" :closable="false" /><RichTextBody v-else-if="github && readme" :content="readme" /><p v-else-if="!github" class="article-summary">{{ selected.chineseTitle || selected.title }}<br>{{ selected.description || '请查看官方原文了解详情。' }}</p><el-empty v-else-if="!detailLoading" description="暂无 README" />
          </div>
        </div>
        <div v-else class="empty-detail"></div>
      </section>
    </div>
  </section>
</template>
<style scoped>
.news-page{gap:0;min-height:0}.page-heading{display:flex;justify-content:space-between;align-items:end;gap:16px;margin-bottom:14px;flex-shrink:0}.page-heading h2{font-size:23px;margin:0 0 7px}.page-heading p,.updated{font-size:13px;color:var(--el-text-color-secondary);margin:0}.news-split{display:grid;grid-template-columns:minmax(300px, 38%) minmax(0, 1fr);gap:16px;flex:1;min-height:0;margin-top:16px}.list-panel,.detail-panel{display:flex;flex-direction:column;min-width:0;min-height:0;background:var(--el-bg-color);border:1px solid var(--el-border-color-light);border-radius:10px;overflow:hidden}.panel-heading{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:17px 20px;border-bottom:1px solid var(--el-border-color-light);flex-shrink:0}.panel-heading h3{font-size:15px;margin:0;color:var(--el-text-color-primary)}.panel-heading p{font-size:12px;color:var(--el-text-color-secondary);margin:6px 0 0}.item-count{font-size:12px;color:var(--el-text-color-secondary);white-space:nowrap}.list-scroll,.detail-scroll{overflow:auto;min-height:0;flex:1}.list-scroll{padding:10px}.item{display:flex;gap:12px;align-items:flex-start;padding:15px 14px;border:1px solid transparent;border-radius:8px;cursor:pointer;transition:background .2s,border-color .2s}.item+.item{margin-top:4px}.item:hover,.item:focus-visible{background:var(--el-fill-color-light);outline:none}.item.active{background:var(--el-color-primary-light-9);border-color:var(--el-color-primary-light-7)}.rank{display:grid;place-items:center;width:34px;height:34px;flex-shrink:0;border-radius:8px;background:var(--el-color-primary-light-9);color:var(--el-color-primary);font-size:13px;font-weight:700}.item.active .rank{background:var(--el-bg-color)}.item-body{flex:1;min-width:0}.item-title{font-size:14px;line-height:1.5;font-weight:650;overflow-wrap:anywhere;color:var(--el-text-color-primary)}.original,.translation-state,.meta{font-size:12px;color:var(--el-text-color-secondary)}.original,.translation-state{margin-top:5px;overflow-wrap:anywhere}.item p{margin:7px 0;color:var(--el-text-color-regular);font-size:12px;line-height:1.6;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}.arrow{align-self:center;font-size:22px;color:var(--el-text-color-placeholder)}.detail-content{max-width:920px;padding:25px 30px 36px;overflow-wrap:anywhere}.detail-content h2{font-size:22px;line-height:1.4;margin:0 0 9px;color:var(--el-text-color-primary)}.detail-original,.detail-intro{color:var(--el-text-color-secondary);font-size:13px;line-height:1.7}.source-link{display:inline-block;margin-top:8px;color:var(--el-color-primary);font-weight:600;font-size:13px}.detail-divider{height:1px;background:var(--el-border-color-light);margin:24px 0}.detail-content h3{font-size:15px;margin:0 0 18px}.article-summary{line-height:1.8;white-space:pre-wrap;color:var(--el-text-color-regular)}.empty-detail{flex:1}@media(max-width:800px){.page-heading{align-items:start;flex-direction:column}.news-split{grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(220px,40%) minmax(260px,1fr);overflow:auto}.list-panel,.detail-panel{min-height:220px}.detail-content{padding:20px}}
</style>
