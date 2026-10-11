<script setup lang="ts">
import { t } from '@/i18n'
import LanguageSwitch from '@/components/LanguageSwitch.vue'
import MenuBreadcrumb from '@/components/MenuBreadcrumb.vue'

import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { canOpen, navigation } from '@/navigation'
import { moduleByResource } from '@/modules'
import AppIcon from '@/components/AppIcon.vue'
import PasswordDialog from '@/components/PasswordDialog.vue'
import WidthHandle from '@/components/WidthHandle.vue'
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const sidebarOpen = ref(false)
const collapsed = ref(false)
const sidebarWidth = ref(232)
const expandedGroups = ref<string[]>([])
function toggleGroup(group: string) {
  expandedGroups.value = expandedGroups.value.includes(group)
    ? expandedGroups.value.filter((value) => value !== group)
    : [...expandedGroups.value, group]
}
const passwordVisible = ref(false)
const refreshing = ref(false)
const entries = computed(() => navigation(auth.profile))
const groups = ['系统管理', '组织管理', '日志审计']
watch(
  () => route.path,
  (path) => {
    const current = entries.value.find((entry) => entry.path === path)
    if (current && !expandedGroups.value.includes(current.group))
      expandedGroups.value.push(current.group)
  },
  { immediate: true },
)
const userName = computed(() => auth.profile?.user.displayName || auth.profile?.user.userName || '')
watch(
  () => auth.profile,
  (profile) => {
    const current = moduleByResource(String(route.params.resource))
    if (profile && current && !canOpen(current, profile)) void router.replace('/403')
  },
)
async function command(action: string) {
  if (action === 'password') passwordVisible.value = true
  if (action === 'refresh') {
    refreshing.value = true
    try {
      await auth.loadProfile()
      await router.replace(route.fullPath)
      ElMessage.success(t('权限已更新'))
    } catch (cause) {
      ElMessage.error(cause instanceof Error ? cause.message : t('刷新失败'))
    } finally {
      refreshing.value = false
    }
  }
  if (action === 'logout') {
    try {
      await auth.logout()
    } catch (cause) {
      ElMessage.warning(
        cause instanceof Error ? cause.message : t('服务暂不可用，本机登录状态已清除'),
      )
    } finally {
      await router.replace('/login')
    }
  }
}
async function passwordSaved() {
  auth.clear()
  await router.replace('/login')
}
</script>
<template>
  <div
    class="admin-shell"
    :class="{ 'sidebar-collapsed': collapsed }"
    :style="{ '--sidebar-width': `${sidebarWidth}px` }"
  >
    <div v-if="sidebarOpen" class="sidebar-backdrop" @click="sidebarOpen = false" />
    <aside class="sidebar" :class="{ open: sidebarOpen }">
      <WidthHandle
        v-show="!collapsed"
        storage-key="frame.sidebar.width"
        :initial="232"
        :minimum="180"
        :maximum="480"
        label="拖动调整菜单宽度"
        @change="sidebarWidth = $event"
      />
      <RouterLink to="/" class="sidebar-brand" @click="sidebarOpen = false"
        ><span class="brand-mark">F</span
        ><span>Frame<span class="brand-subtitle">ADMIN WORKSPACE</span></span></RouterLink
      >
      <nav class="sidebar-nav" :aria-label="t('主导航')">
        <RouterLink
          to="/"
          class="nav-entry"
          :class="{ active: route.path === '/' }"
          @click="sidebarOpen = false"
          :title="t('工作台')"
          ><AppIcon name="home" /><span>{{ t('工作台') }}</span></RouterLink
        >
        <div
          v-for="group in groups.filter((value) => entries.some((entry) => entry.group === value))"
          :key="group"
          class="nav-group"
        >
          <button
            class="nav-group-title group-toggle"
            :aria-expanded="expandedGroups.includes(group)"
            :title="t(group)"
            @click="toggleGroup(group)"
          >
            <AppIcon
              class="nav-group-icon"
              :name="
                group === '系统管理' ? 'settings' : group === '组织管理' ? 'organizations' : 'logs'
              "
            />
            <span>{{ t(group) }}</span
            ><AppIcon
              name="chevron"
              :size="14"
              :class="{ rotated: expandedGroups.includes(group) }"
            />
          </button>
          <RouterLink
            v-for="entry in entries.filter(
              (item) => item.group === group && expandedGroups.includes(group),
            )"
            :key="entry.resource"
            :to="entry.path"
            class="nav-entry"
            :title="t(entry.label)"
            :class="{ active: route.path === entry.path }"
            @click="sidebarOpen = false"
            ><AppIcon :name="entry.readonly ? 'logs' : entry.resource" /><span>{{
              t(entry.label)
            }}</span></RouterLink
          >
        </div>
      </nav>
      <div class="sidebar-footer">
        <span class="connection-dot" /><span>{{ t('Frame 管理平台') }}</span
        ><span class="sidebar-version">v1.0</span>
      </div>
    </aside>
    <div class="main-shell">
      <header class="topbar">
        <div class="topbar-left">
          <button
            class="collapse-menu"
            :aria-label="t(collapsed ? '展开侧栏' : '折叠侧栏')"
            :title="t(collapsed ? '展开侧栏' : '折叠侧栏')"
            :aria-expanded="!collapsed"
            @click="collapsed = !collapsed"
          >
            <AppIcon :name="collapsed ? 'sidebar-expand' : 'sidebar-collapse'" :size="20" />
          </button>
          <button class="mobile-menu" :aria-label="t('展开导航')" @click="sidebarOpen = true">
            <AppIcon name="menu" /><span>{{ t('展开导航') }}</span></button
          ><MenuBreadcrumb />
        </div>
        <div class="topbar-right">
          <LanguageSwitch />
          <el-dropdown @command="command" trigger="click"
            ><button class="profile-trigger">
              <span class="profile-avatar">{{ t(userName.slice(0, 1) || 'F') }}</span
              ><span class="profile-text"
                >{{ userName }}<small>{{ auth.profile?.user.userName }}</small></span
              ><AppIcon name="chevron" :size="15" /></button
            ><template #dropdown
              ><el-dropdown-menu
                ><el-dropdown-item command="refresh" :disabled="refreshing">{{
                  t('刷新权限')
                }}</el-dropdown-item
                ><el-dropdown-item command="password">{{ t('修改密码') }}</el-dropdown-item
                ><el-dropdown-item command="logout" divided>{{
                  t('退出登录')
                }}</el-dropdown-item></el-dropdown-menu
              ></template
            ></el-dropdown
          >
        </div>
      </header>
      <main class="workspace-main">
        <RouterView :key="String(route.params.resource || route.name)" />
      </main>
      <footer class="workspace-footer">{{ t('Frame · 简洁、有序、可追溯') }}</footer>
    </div>
    <PasswordDialog v-model="passwordVisible" @saved="passwordSaved" />
  </div>
</template>
