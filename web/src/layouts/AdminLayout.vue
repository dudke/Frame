<!-- 后台导航、菜单折叠、账号操作与页面布局。 -->
<script setup lang="ts">
import SetCredentialsDialog from '@/components/Common/Authorization/SetCredentialsDialog.vue'
import AvatarPreview from '@/components/Common/Files/AvatarPreview.vue'
import { recordMenuVisit } from '@/modules/menu-visits'
import { t } from '@/i18n'
import LanguageSwitch from '@/components/Common/Ui/LanguageSwitch.vue'
import NotificationCenter from '@/components/Common/Notifications/NotificationCenter.vue'
import { appearance, refreshAppearance } from '@/stores/appearance'
import MenuBreadcrumb from '@/components/Common/Navigation/MenuBreadcrumb.vue'

import { computed, ref, watch, onMounted, onUnmounted } from 'vue'
import { organizationOptions, selectedOrganizationIds, establishGlobalScope, rowOrganizations } from '@/api/Common/management-context'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { useAuthStore } from '@/stores/auth'
import { canOpen, navigation, accountHome } from '@/modules/navigation'
import { moduleByResource } from '@/modules/navigation'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import ChatEntry from '@/views/Personal/Chat/Shared/ChatEntry.vue'
import ProfileDialog from '@/views/Personal/Profile/Shared/ProfileDialog.vue'
import OrganizationApplicationDialog from '@/views/Personal/Shared/OrganizationApplicationDialog.vue'
import { authApi, type PersonalProfile } from '@/api/Common/admin'
import PasswordDialog from '@/components/Common/Authorization/PasswordDialog.vue'
import WidthHandle from '@/components/Common/Ui/WidthHandle.vue'
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const sidebarOpen = ref(false)
const organizationLoading = ref(true)
const selectedOrganizationNames = computed(()=>organizationOptions.value.filter(item=>selectedOrganizationIds.value.includes(item.id)).map(item=>item.name))
const scopeVersion = ref(0)
const personalPage = computed(() => (route.path.startsWith('/personal/') || route.path.startsWith('/games/') || route.path === '/403' || route.path === '/404'))
// 更新组织运行资源并同步界面
function refreshRuntimeResources(event: Event) {
  if (!selectedOrganizationIds.value.length) return
  const organizationId = (event as CustomEvent<{organizationId:string}>).detail.organizationId
  if (organizationId && selectedOrganizationIds.value.length === 1 && selectedOrganizationIds.value[0] !== organizationId) return
  void refreshAppearance().catch(cause => ElMessage.error(cause instanceof Error ? cause.message : t('配置读取失败')))
}
window.addEventListener('frame:runtime-resources-changed', refreshRuntimeResources)
onUnmounted(() => window.removeEventListener('frame:runtime-resources-changed', refreshRuntimeResources))
// 切换当前组织并重新加载授权数据
async function changeOrganization() {
  if (selectedOrganizationIds.value.length===1 && selectedOrganizationIds.value[0]!==auth.profile?.organizationId) {
    try{await auth.switchOrganization(selectedOrganizationIds.value[0]!)}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('组织读取失败'));selectedOrganizationIds.value=auth.profile?.organizationId?[auth.profile.organizationId]:[];return}
  }
  rowOrganizations.clear()
  establishGlobalScope(String(route.meta.resource || 'dashboard'))
  if (!selectedOrganizationIds.value.length) {scopeVersion.value++;return}
  void refreshAppearance().catch(cause => ElMessage.error(cause instanceof Error ? cause.message : t('配置读取失败')))
  scopeVersion.value++
  if(route.meta.resource)recordMenuVisit(String(route.meta.resource))
}
onMounted(async()=>{
  try {
    organizationOptions.value=auth.profile?.organizations || []
    selectedOrganizationIds.value=[organizationOptions.value.find(item=>item.id===auth.profile?.organizationId)?.id || ''].filter(Boolean)
    await changeOrganization()
  } catch(cause) {ElMessage.error(cause instanceof Error?cause.message:t('组织读取失败'))}
  finally {organizationLoading.value=false}
})
watch(()=>route.meta.resource,()=>establishGlobalScope(String(route.meta.resource || 'dashboard')))
const collapsed = ref(false)
const sidebarWidth = ref(232)
const expandedGroups = ref<string[]>([])
function toggleGroup(group: string) {
  expandedGroups.value = expandedGroups.value.includes(group)
    ? expandedGroups.value.filter((value) => value !== group)
    : [...expandedGroups.value, group]
}
const applicationVisible = ref(false)
const profileVisible = ref(false)
const avatarData = ref('')
let avatarVersion = 0
// 头像独立加载 旧请求不得覆盖刚保存的图片
async function refreshProfileAvatar(){
  const current=++avatarVersion
  try{const profile=await authApi.personalProfile();if(current===avatarVersion)avatarData.value=profile.avatarData || ''}
  catch(cause){if(current===avatarVersion)ElMessage.warning(cause instanceof Error?cause.message:t('资料读取失败'))}
}
// 保存后立即刷新头像并使旧读取失效
function profileSaved(profile:PersonalProfile){avatarVersion++;avatarData.value=profile.avatarData || ''}
onMounted(()=>{void refreshProfileAvatar();window.addEventListener('frame:profile-updated',refreshProfileAvatar)})
onUnmounted(()=>{avatarVersion++;window.removeEventListener('frame:profile-updated',refreshProfileAvatar)})
const passwordVisible = ref(false)
const refreshing = ref(false)
const entries = computed(() => navigation(auth.profile))
const expandedSubmenus=ref<string[]>(['个人记账'])
// 二级业务目录只展示用户获权的子页面
function submenus(group:string){return [...new Set(entries.value.filter(entry=>entry.group===group&&entry.parent).map(entry=>entry.parent!))]}
// 切换二级业务目录
function toggleSubmenu(name:string){expandedSubmenus.value=expandedSubmenus.value.includes(name)?expandedSubmenus.value.filter(value=>value!==name):[...expandedSubmenus.value,name]}
const groups = computed(() => [
  ...new Set([
    '平台管理',
    '系统管理',
    '组织管理',
    '日志审计',

    ...entries.value.map((entry) => entry.group).filter(group=>group!=='配置与功能'),
  ]),
  '配置与功能',
])
watch(
  () => route.path,
  (path) => {
    const current = entries.value.find((entry) => entry.path.split('?')[0] === path)
    if (current && !expandedGroups.value.includes(current.group))
      expandedGroups.value.push(current.group)
  },
  { immediate: true },
)
const userName = computed(() => auth.profile?.user.displayName || auth.profile?.user.userName || '')
watch(
  () => auth.profile,
  (profile) => {
    const current = moduleByResource(String(route.meta.resource))
    if (profile && current && !canOpen(current, profile)) void router.replace('/403')
  },
)
async function command(action: string) {
  if(action==='personal-space'||action==='leave-organization'){
    try{
      if(action==='leave-organization')await ElMessageBox.confirm(t('退出组织后保留账号和个人数据，重新加入需要组织授权。'),t('退出当前组织'))
      await auth.switchOrganization(action==='leave-organization'?auth.profile?.organizationId||'0':'0',action==='leave-organization')
      await router.replace(accountHome(auth.profile))
    }catch(cause){if(cause!=='cancel'&&cause!=='close')ElMessage.error(cause instanceof Error?cause.message:t('操作失败'))}
  }
  if (action === 'organization-application') applicationVisible.value=true
  if (action === 'profile') profileVisible.value = true
  if (action === 'password') passwordVisible.value = true
  if (action === 'refresh') {
    refreshing.value = true
    try {
      await auth.loadProfile()
      organizationOptions.value=auth.profile?.organizations || []
      selectedOrganizationIds.value=selectedOrganizationIds.value.filter(id=>organizationOptions.value.some(item=>item.id===id))
      changeOrganization()
      await router.replace(route.fullPath)
      ElMessage.success(t('权限已更新'))
    } catch (cause) {
      ElMessage.error(cause instanceof Error ? cause.message : t('刷新失败'))
    } finally {
      refreshing.value = false
    }
  }
  if (action === 'logout') {
    const revocation = auth.logout().catch(cause => {
      ElMessage.warning(cause instanceof Error ? cause.message : t('服务暂不可用，本机登录状态已清除'))
    })
    await router.replace('/login')
    await revocation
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
      <RouterLink to="/dashboard" class="sidebar-brand" @click="sidebarOpen = false"
        ><span class="brand-mark">{{ appearance.systemName.slice(0, 1) }}</span
        ><span class="sidebar-brand-text"><span class="sidebar-brand-title" :title="appearance.systemName">{{ appearance.systemName }}</span><span class="brand-subtitle">ADMIN WORKSPACE</span></span></RouterLink
      >
      <nav class="sidebar-nav" :aria-label="t('主导航')">
        <RouterLink
          to="/dashboard"
          class="nav-entry"
          :class="{ active: route.path === '/dashboard' }"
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
                ({'平台管理':'platform','系统管理':'system','组织管理':'organization','日志审计':'audit','配置与功能':'tools'} as Record<string,string>)[group] || 'menus'
              "
            />
            <span>{{ t(group) }}</span
            ><AppIcon
              name="chevron"
              :size="14"
              :class="{ rotated: expandedGroups.includes(group) }"
            />
          </button>
          <div class="nav-group-children" :class="{expanded:expandedGroups.includes(group)}" :inert="!expandedGroups.includes(group)">
            <div class="nav-group-links">
          <RouterLink
            v-for="entry in entries.filter(
              (item) => item.group === group && !item.parent,
            )"
            :key="entry.resource"
            :to="entry.path"
            class="nav-entry"
            :title="t(entry.label)"
            :class="{ active: route.path === entry.path.split('?')[0] }"
            @click="sidebarOpen = false"
            ><AppIcon :name="entry.generated ? 'code' : entry.resource" /><span>{{
              t(entry.label)
            }}</span></RouterLink
          >
          <div v-for="parent in submenus(group)" :key="parent" class="nav-submenu">
            <button class="nav-submenu-heading" :aria-expanded="expandedSubmenus.includes(parent)" :title="t(parent)" @click="toggleSubmenu(parent)"><AppIcon name="accounting"/><span>{{t(parent)}}</span><AppIcon name="chevron" :size="12" :class="{rotated:expandedSubmenus.includes(parent)}"/></button>
            <div v-if="expandedSubmenus.includes(parent)" class="nav-submenu-links"><RouterLink v-for="entry in entries.filter(item=>item.group===group&&item.parent===parent)" :key="entry.resource" :to="entry.path" class="nav-entry" :title="t(entry.label)" :class="{active:route.path===entry.path.split('?')[0]}" @click="sidebarOpen=false"><AppIcon :name="entry.resource" :size="17"/><span>{{t(entry.label)}}</span></RouterLink></div>
          </div>
            </div>
          </div>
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
          <el-select v-if="organizationOptions.length > 1 || (!auth.profile?.organizationId && organizationOptions.length > 0)" v-model="selectedOrganizationIds" multiple :clearable="false"
            :loading="organizationLoading" :disabled="organizationLoading" :placeholder="t('选择组织')"
            :aria-label="t('组织')" class="global-organization-select" @change="changeOrganization">
            <template #tag><span v-if="selectedOrganizationNames.length" class="organization-selection" :title="selectedOrganizationNames.join('、')">{{selectedOrganizationNames.length===1?selectedOrganizationNames[0]:t('已选 {0} 个组织',[selectedOrganizationNames.length])}}</span></template>
            <el-option v-for="organization in organizationOptions" :key="organization.id" :label="organization.name" :value="organization.id"/>
          </el-select>
          <div class="topbar-utilities"><LanguageSwitch /><ChatEntry /><NotificationCenter v-if="auth.profile?.organizationId" /></div>
          <el-dropdown @command="command" trigger="click"
            ><div class="profile-trigger" role="button" tabindex="0">
              <AvatarPreview :src="avatarData" :name="userName" :size="36"/><span class="profile-text"
                >{{ userName }}<small>{{ auth.profile?.user.userName }}</small></span
              ><AppIcon name="chevron" :size="15" /></div
            ><template #dropdown
              ><el-dropdown-menu
                ><el-dropdown-item command="profile">{{t('个人资料')}}</el-dropdown-item
                ><el-dropdown-item command="organization-application">{{t('申请注册组织')}}</el-dropdown-item><el-dropdown-item command="refresh" :disabled="refreshing">{{
                  t('刷新权限')
                }}</el-dropdown-item
                ><el-dropdown-item v-if="auth.profile?.organizationId" command="personal-space">{{t('进入个人空间')}}</el-dropdown-item><el-dropdown-item v-if="auth.profile?.organizationId" command="leave-organization">{{t('退出当前组织')}}</el-dropdown-item><el-dropdown-item command="password">{{ t('修改密码') }}</el-dropdown-item
                ><el-dropdown-item command="logout" divided>{{
                  t('退出登录')
                }}</el-dropdown-item></el-dropdown-menu
              ></template
            ></el-dropdown
          >
        </div>
      </header>
      <main class="workspace-main">
        <RouterView v-if="!organizationLoading && (personalPage || selectedOrganizationIds.length)" :key="String(route.meta.resource || route.name)+':'+(personalPage ? auth.profile?.user.id : scopeVersion)" />
        <el-empty v-else-if="!organizationLoading" :description="t('请选择至少一个组织')" />
      </main>
      <footer class="workspace-footer">{{ t('Frame · 简洁、有序、可追溯') }}</footer>
    </div>
    <SetCredentialsDialog/><OrganizationApplicationDialog v-model="applicationVisible"/><ProfileDialog v-model="profileVisible" @saved="profileSaved" />
    <PasswordDialog v-model="passwordVisible" @saved="passwordSaved" />
  </div>
</template>
<style scoped>
.nav-submenu-heading{display:flex;align-items:center;gap:10px;width:100%;border:0;background:transparent;color:inherit;padding:11px 13px;cursor:pointer;text-align:left;font:inherit;font-size:13px;height:38px}.nav-submenu-heading span{flex:1}.nav-submenu-heading .rotated{transform:rotate(90deg)}.nav-submenu-links{margin-left:22px;padding-left:6px;border-left:0}.nav-submenu-links .nav-entry{font-size:13px}
.organization-selection{display:block;max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:13px;color:var(--el-text-color-regular)}
.sidebar-brand-text{min-width:0}.sidebar-brand-title{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
</style>
