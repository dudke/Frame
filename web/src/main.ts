// 前端应用初始化 组件及表格指令注册
import { createApp } from 'vue'
import { createPinia } from 'pinia'
import {
  ElAlert,
  ElAvatar,
  ElBadge,
  ElCard,
  ElDrawer,
  ElImageViewer,
  ElAutoResizer,
  ElButton,
  ElCascader,
  ElBreadcrumb,
  ElBreadcrumbItem,
  ElCheckbox,
  ElCheckboxGroup,
  ElConfigProvider,
  ElDescriptions,
  ElDescriptionsItem,
  ElDialog,
  ElDropdown,
  ElDropdownItem,
  ElDropdownMenu,
  ElEmpty,
  ElForm,
  ElFormItem,
  ElInput,
  ElInputNumber,
  ElLoading,
  ElOption,
  ElPagination,
  ElPopover,
  ElSelect,
  ElSwitch,
  ElTable,
  ElTableColumn,
  ElTableV2,
  ElTabs,
  ElTabPane,
  ElTag,
  ElTooltip,
  ElTreeV2,
  ElDatePicker,
} from 'element-plus'
import 'element-plus/dist/index.css'
import './styles.css'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import App from '@/App.vue'
import router from './router'
import { useAuthStore } from './stores/auth'
import { resizableTable } from '@/components/Common/table'

const app = createApp(App)
const pinia = createPinia()
app.use(pinia)
app.use(router)
app.directive('resizable-columns', resizableTable)
app.component('RefreshButton', RefreshButton)
// 只注册实际使用的组件 避免把整套组件库打进产物
for (const component of [
  ElAlert,
  ElAvatar,
  ElBadge,
  ElCard,
  ElDrawer,
  ElImageViewer,
  ElAutoResizer,
  ElButton,
  ElCascader,
  ElBreadcrumb,
  ElBreadcrumbItem,
  ElCheckbox,
  ElCheckboxGroup,
  ElConfigProvider,
  ElDescriptions,
  ElDescriptionsItem,
  ElDialog,
  ElDropdown,
  ElDropdownItem,
  ElDropdownMenu,
  ElEmpty,
  ElForm,
  ElFormItem,
  ElInput,
  ElInputNumber,
  ElOption,
  ElPagination,
  ElPopover,
  ElSelect,
  ElSwitch,
  ElTable,
  ElTableColumn,
  ElTableV2,
  ElTabs,
  ElTabPane,
  ElTag,
  ElTooltip,
  ElTreeV2,
  ElDatePicker,
]) {
  app.use(component)
}
app.use(ElLoading)
window.addEventListener('frame:session-expired', () => {
  useAuthStore(pinia).clear()
  if (router.currentRoute.value.path !== '/login')
    void router.replace({ path: '/login', query: { redirect: router.currentRoute.value.fullPath } })
})
app.mount('#app')
