<!-- 基于授权菜单的面包屑及页面切换。 -->
<script setup lang="ts">
// 面包屑使用实际菜单祖先 目录通过下拉切换有权访问的页面
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import { navigation } from '@/modules/navigation'
import { t } from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const entries = computed(() => navigation(auth.profile))
const current = computed(() => entries.value.find((entry) => entry.path.split('?')[0] === route.path))
const trail = computed(
  () => current.value?.trail || [{ id: 'overview', label: String(route.meta.title || '工作台') }],
)
// 取得当前位置可以切换的菜单项
function choices(index: number) {
  if (!current.value) return entries.value
  const key = trail.value[index < trail.value.length - 1 ? index : index - 1]?.id
  return key
    ? entries.value.filter((entry) => entry.trail.some((part) => part.id === key))
    : entries.value
}
// 跳转到选择的已授权页面
function switchPage(path: string) {
  if (path === '/' || entries.value.some((entry) => entry.path === path)) void router.push(path)
}
</script>
<template>
  <nav class="menu-breadcrumb" :aria-label="t('菜单路径')">
    <RouterLink to="/" class="breadcrumb-home" :title="t('工作台')" :aria-label="t('工作台')"
      ><AppIcon name="home" :size="16"
    /></RouterLink>
    <template v-for="(part, index) in trail" :key="part.id">
      <span class="breadcrumb-divider">/</span>
      <el-dropdown trigger="click" @command="switchPage">
        <button
          type="button"
          class="breadcrumb-switch"
          :class="{ current: index === trail.length - 1 }"
          :aria-label="t('切换菜单：{0}', [part.label])"
          :aria-current="index === trail.length - 1 ? 'page' : undefined"
        >
          {{ t(part.label) }}<AppIcon name="chevron" :size="12" />
        </button>
        <template #dropdown
          ><el-dropdown-menu>
            <el-dropdown-item command="/">{{ t('工作台') }}</el-dropdown-item>
            <el-dropdown-item
              v-for="entry in choices(index)"
              :key="entry.resource"
              :command="entry.path"
              :disabled="entry.path.split('?')[0] === route.path"
            >
              {{ entry.trail.map((item) => t(item.label)).join(' / ') }}
            </el-dropdown-item>
          </el-dropdown-menu></template
        >
      </el-dropdown>
    </template>
  </nav>
</template>
