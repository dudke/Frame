<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { request } from '@/api/Common/client'

interface Item { id:string; title:string; chineseTitle:string|null; url:string; description:string; publishedAt:string|null; collectedAt:string; rank:number }
interface NewsPage { items:Item[]; total:number; updatedAt:string|null; failed:boolean }
const route = useRoute()
const github = computed(() => route.meta.resource === 'news-github')
const data = ref<NewsPage|null>(null)
const loading = ref(false)
const error = ref('')
const keyword = ref('')
const appliedKeyword = ref('')
const dates = ref<[Date, Date] | null>(null)
const history = ref(false)
const page = ref(1)
const pageSize = 10
let timer: ReturnType<typeof setInterval> | undefined
let sequence = 0
async function load() {
  const id = ++sequence
  loading.value = true
  const params = new URLSearchParams({ page: String(page.value), pageSize: String(pageSize) })
  if (appliedKeyword.value) params.set('keyword', appliedKeyword.value)
  if (github.value) params.set('history', String(history.value))
  if (dates.value) {
    const start = new Date(dates.value[0]); start.setHours(0, 0, 0, 0)
    const end = new Date(dates.value[1]); end.setHours(0, 0, 0, 0); end.setDate(end.getDate() + 1)
    params.set('from', start.toISOString()); params.set('to', end.toISOString())
  }
  try {
    const result = await request<NewsPage>('/personal/news/' + (github.value ? 'github' : 'chatgpt') + '?' + params)
    if (id === sequence) { data.value = result; error.value = '' }
  } catch { if (id === sequence) error.value = '资讯加载失败，请稍后重试。' }
  finally { if (id === sequence) loading.value = false }
}
function search() { appliedKeyword.value = keyword.value.trim(); page.value = 1; void load() }
function reset() { keyword.value = ''; appliedKeyword.value = ''; dates.value = null; history.value = false; page.value = 1; void load() }
function changePage(value:number) { if (value === page.value) return; page.value = value; void load() }
function start() {
  if (timer) clearInterval(timer)
  keyword.value = ''; appliedKeyword.value = ''; dates.value = null; history.value = false; page.value = 1; data.value = null
  void load()
  timer = setInterval(load, github.value ? 300000 : 60000)
}
watch(github, start)
onMounted(start)
onUnmounted(() => { sequence++; if (timer) clearInterval(timer) })
function date(value:string) { const d = new Date(value); return Number.isNaN(d.getTime()) ? value : d.toLocaleString() }
</script>
<template>
  <section class="news-page" v-loading="loading && !data">
    <div class="hero" :class="{ openai: !github }">
      <div class="hero-copy"><div class="eyebrow">{{ github ? 'GITHUB TRENDING' : 'OPENAI NEWS' }}</div><h1>{{ github ? 'GitHub 每日热点' : 'ChatGPT 重点资讯' }}</h1><p>{{ github ? '发现正在受到关注的开源项目，回看每日趋势。' : '关注 OpenAI 官方发布的 ChatGPT 动态。' }}</p><div class="hero-meta"><span>{{ github ? '北京时间每日采集' : '每分钟检查' }}</span><span>{{ data?.updatedAt ? '最近采集 ' + date(data.updatedAt) : '等待首次采集' }}</span></div></div>
      <div class="hero-mark" aria-hidden="true">{{ github ? '⌘' : '✳' }}</div>
    </div>
    <div class="content">
      <div class="filters">
        <div class="filter-heading"><div><h2>资讯检索</h2><p>按关键词和采集日期查找</p></div><el-button @click="load" :loading="loading">刷新列表</el-button></div>
        <div class="filter-controls">
          <el-input v-model="keyword" placeholder="搜索标题或摘要" clearable @keyup.enter="search" />
          <el-date-picker v-model="dates" type="daterange" range-separator="至" start-placeholder="采集开始日期" end-placeholder="采集结束日期" />
          <el-select v-if="github" v-model="history" aria-label="榜单范围"><el-option label="最新榜单" :value="false" /><el-option label="全部历史榜单" :value="true" /></el-select>
          <el-button type="primary" @click="search">查询</el-button><el-button @click="reset">重置</el-button>
        </div>
      </div>
      <el-alert v-if="data?.failed" class="notice" title="资讯源暂时不可用，以下为已保存的内容。" type="warning" :closable="false" show-icon />
      <el-alert v-if="error" class="notice" :title="error" type="error" :closable="false" show-icon />
      <div class="list-heading"><div><h2>{{ github ? (history ? '历史榜单' : '最新榜单') : '最新资讯' }}</h2><span>共 {{ data?.total ?? 0 }} 条</span></div><span class="source">{{ github ? '数据来源 GitHub' : '数据来源 OpenAI' }}</span></div>
      <el-empty v-if="data && !data.items.length" description="没有找到相关资讯" />
      <div class="news-list" v-loading="loading && !!data">
        <article v-for="item in data?.items" :key="item.id" class="news-card">
          <div v-if="github" class="rank">{{ String(item.rank).padStart(2, '0') }}</div>
          <div v-else class="article-mark">✳</div>
          <div class="article-content"><div class="article-top"><span class="tag">{{ github ? '开源项目' : '官方资讯' }}</span><time>{{ github ? '采集于 ' + date(item.collectedAt) : (item.publishedAt ? '发布于 ' + date(item.publishedAt) : '采集于 ' + date(item.collectedAt)) }}</time></div><a :href="item.url" target="_blank" rel="noopener noreferrer">{{ item.chineseTitle || item.title }} <span aria-hidden="true">↗</span></a><div v-if="item.chineseTitle" class="original-title">{{ item.title }}</div><span v-else class="summary-pending">中文标题待生成</span><p>{{ item.description || '查看原文了解更多内容。' }}</p></div>
        </article>
      </div>
      <div v-if="data && data.total > pageSize" class="pagination"><el-pagination background layout="prev, pager, next" :current-page="page" :page-size="pageSize" :total="data.total" @current-change="changePage" /></div>
    </div>
  </section>
</template>
<style scoped>
.news-page{max-width:1160px;margin:auto;padding:28px; color:var(--el-text-color-primary)}.hero{position:relative;overflow:hidden;display:flex;align-items:center;justify-content:space-between;min-height:210px;padding:32px 40px;border-radius:18px;background:linear-gradient(120deg,#151d31,#27375a);color:#fff}.hero.openai{background:linear-gradient(120deg,#103a36,#286b5c)}.hero-copy{position:relative;z-index:1}.eyebrow{font-size:11px;letter-spacing:.18em;font-weight:700;color:#a9c2f4}.openai .eyebrow{color:#a6e2c9}h1{font-size:30px;letter-spacing:.02em;margin:13px 0}.hero p{color:#d0dbea;margin:0;line-height:1.6}.hero-meta{display:flex;gap:10px;flex-wrap:wrap;margin-top:22px}.hero-meta span{font-size:12px;color:#e5edf8;background:#ffffff1c;border:1px solid #ffffff24;border-radius:20px;padding:6px 12px}.hero-mark{font-size:130px;line-height:1;color:#ffffff1b;padding-right:28px}.content{padding-top:24px}.filters{padding:22px 24px;border:1px solid var(--el-border-color-light);background:var(--el-bg-color);border-radius:14px}.filter-heading,.list-heading,.article-top{display:flex;justify-content:space-between;align-items:center;gap:12px}.filter-heading h2,.list-heading h2{font-size:17px;margin:0}.filter-heading p{font-size:12px;color:var(--el-text-color-secondary);margin:7px 0 0}.filter-controls{display:flex;align-items:center;gap:10px;margin-top:18px}.filter-controls :deep(.el-input){max-width:250px}.filter-controls :deep(.el-date-editor){width:310px}.filter-controls :deep(.el-select){width:150px}.filter-controls :deep(.el-button+.el-button){margin-left:0}.notice{margin-top:16px}.list-heading{margin:30px 2px 14px}.list-heading>div{display:flex;gap:12px;align-items:baseline}.list-heading span{font-size:12px;color:var(--el-text-color-secondary)}.news-list{display:grid;gap:12px}.news-card{display:flex;gap:20px;padding:22px 24px;border:1px solid var(--el-border-color-light);border-radius:14px;background:var(--el-bg-color);transition:border-color .2s,transform .2s}.news-card:hover{border-color:var(--el-color-primary-light-5);transform:translateY(-2px)}.rank,.article-mark{display:grid;place-items:center;flex:0 0 48px;height:48px;border-radius:12px;background:var(--el-fill-color-light);color:var(--el-color-primary);font-size:19px;font-weight:700}.article-content{min-width:0;flex:1}.tag{font-size:11px;font-weight:600;color:var(--el-color-primary);background:var(--el-color-primary-light-9);border-radius:5px;padding:4px 8px}.article-top time{font-size:12px;color:var(--el-text-color-secondary)}.article-content a{display:inline-block;margin-top:12px;font-size:17px;font-weight:650;line-height:1.45;color:var(--el-text-color-primary);text-decoration:none;overflow-wrap:anywhere}.article-content a:hover{color:var(--el-color-primary)}.article-content a span{color:var(--el-color-primary)}.original-title,.summary-pending{display:block;margin-top:6px;font-size:12px;color:var(--el-text-color-secondary)}.article-content p{font-size:13px;line-height:1.7;color:var(--el-text-color-secondary);margin:9px 0 0}.pagination{display:flex;justify-content:center;margin:25px 0}@media(max-width:760px){.news-page{padding:14px}.hero{padding:26px;min-height:180px}.hero-mark{font-size:70px;padding:0}h1{font-size:24px}.filter-controls{flex-wrap:wrap}.filter-controls :deep(.el-input),.filter-controls :deep(.el-date-editor){max-width:none;width:100%}.news-card{padding:18px;gap:12px}.article-top{align-items:flex-start;flex-direction:column}}
</style>
