<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { h, ref, reactive, onBeforeUnmount, watch } from 'vue'
import { useRouter,useRoute } from 'vue-router'
import { ElAvatar, ElButton, ElTag, ElMessage, ElMessageBox } from 'element-plus'
import { t } from '@/i18n'
import { request } from '@/api/Common/client'
import type { Page, Row } from '@/api/Common/admin'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import { accountRequests } from '@/views/Personal/Shared/accountResource'
import { contactsApi } from '@/api/Personal/Chat/Contacts'
import { messagesApi } from '@/api/Personal/Chat/Messages'
import { onChatChanged,syncChat,contactRequestTotal } from '@/api/Personal/Chat/Shared/realtime'
import type { ChatUser } from '@/api/Personal/Chat/Shared/types'
import { useAuthStore } from '@/stores/auth'
const route=useRoute()
const auth = useAuthStore(),
  router = useRouter(),
  tab = ref(route.query.tab==='requests'?'requests':'contacts'),
  adding = ref(false),
  name = ref(''),
  found = ref<ChatUser[]>([])
const module = reactive<Module>({
  resource: 'chat-contacts',
  title: '联系人',
  group: '个人空间',
  description: '',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'name' }, { key: 'userName' }, { key: 'status' }],
  columns: [
    { key: 'name', label: '联系人', width: 230 },
    { key: 'userName', label: '登录账号', width: 180 },
    { key: 'status', label: '状态', width: 130 },
    { key: 'createdAt', label: '创建时间', format: 'date', width: 190 },
  ],
})
const blocksVisible=ref(false)
const preferences=reactive({showAvatars:true,confirmRemoval:true})
const preferenceKey=()=> 'frame.contacts.settings.'+String(auth.profile?.user.id||'')
try{Object.assign(preferences,JSON.parse(localStorage.getItem(preferenceKey())||'{}'))}catch{/* 存储不可用时使用默认设置 */}
watch(preferences,()=>{try{localStorage.setItem(preferenceKey(),JSON.stringify(preferences))}catch{/* 不影响当前设置 */}})
watch(()=>auth.profile?.user.id,()=>{blocksVisible.value=false;tab.value='contacts';Object.assign(preferences,{showAvatars:true,confirmRemoval:true});try{Object.assign(preferences,JSON.parse(localStorage.getItem(preferenceKey())||'{}'))}catch{}})
const baseColumns = [...module.columns]
const requests = accountRequests('/personal/chat/contacts', '/personal/chat/contacts/page')
const labels: Record<string, string> = {
  active: '已添加',
  pending: '待处理',
  accepted: '已同意',
  rejected: '已拒绝',
  blocked: '已屏蔽',
}
const state = useResourceList(module, {
  organizationScope: false,
  canRow: action=>action!=='detail'||tab.value!=='settings',
  maxPageSize: 100,
  requests: {
    ...requests,
    fields: async () =>
      (await requests.fields()).map((f) => ({
        ...f,
        choices:
          f.key === 'status'
            ? Object.entries(labels).map(([value, label]) => ({ value, label: t(label) }))
            : f.choices,
      })),
    page: async (q, signal) => {
      const params = new URLSearchParams({
        tab: tab.value === 'settings' ? 'blocks' : tab.value,
        page: String(q.page),
        pageSize: String(q.pageSize),
      })
      if (q.filters?.length) params.set('filters', JSON.stringify(q.filters))
      return request<Page>('/personal/chat/contacts/page?' + params, { signal })
    },
  },
  cell: (row, col) =>
    col.key === 'name'
      ? h('div', { class: 'contact-identity' }, [
          preferences.showAvatars || tab.value === 'settings' ? h(ElAvatar, { size: 36, src: String(row.avatarData || '') }, () =>
            String(row.userName || row.name || '?').slice(0, 1),
          ) : null,
          h('strong', String(tab.value === 'settings' ? row.userName : row.name || '')),
        ])
      : col.key === 'status'
        ? h(
            ElTag,
            {
              type: row.blocked ? 'info' : row.status === 'pending' ? 'warning' : 'success',
              effect: 'light',
            },
            () => t(row.blocked ? '已屏蔽' : labels[String(row.status)] || String(row.status)),
          )
        : undefined,
  format: (value, col) =>
    col.key === 'incoming'
      ? tab.value === 'requests'
        ? t(value ? '收到的申请' : '发出的申请')
        : '—'
      : undefined,
  actionWidth: 180,
  actions: (row) => {
    const buttons = []
    const button = (
      label: string,
      type: 'primary' | 'success' | 'warning' | 'danger',
      click: () => void,
    ) =>
      h(ElButton, { link: true, type, disabled: !!state.busy.value, onClick: click }, () =>
        [h(AppIcon,{name:({'发消息':'mail','移除':'delete','屏蔽':'permissions','同意':'check','拒绝':'close','取消屏蔽':'logout'} as Record<string,string>)[label]||'settings',size:15}),t(label)],
      )
    if (tab.value === 'contacts') {
      if (auth.can('chat-messages:send') && !row.blocked)
        buttons.push(button('发消息', 'primary', () => open(row)))
      if (auth.can('chat-contacts:remove'))
        buttons.push(button('移除', 'danger', () => remove(row)))
      if (auth.can('chat-contacts:block') && !row.blocked)
        buttons.push(
          button('屏蔽', 'warning', () =>
            act('block', String(row.targetUserId), Number(row.blockVersion)),
          ),
        )
    } else if (
      tab.value === 'requests' &&
      row.incoming &&
      row.status === 'pending' &&
      auth.can('chat-contacts:handle')
    ) {
      buttons.push(button('同意', 'success', () => handle(row, true)))
      buttons.push(button('拒绝', 'danger', () => handle(row, false)))
    } else if (tab.value === 'settings' && auth.can('chat-contacts:block'))
      buttons.push(
        button('取消屏蔽', 'warning', () =>
          unblock(row),
        ),
      )
    return buttons
  },
})
watch(()=>route.query.tab,value=>{if(value==='requests')tab.value='requests'})
watch(tab, () => {
  module.columns = tab.value === 'settings' ? [{key:'name',label:'账号',width:320}] : tab.value === 'requests'
    ? [...baseColumns.slice(0,3),{key:'incoming',label:'申请方向',width:130},...baseColumns.slice(3)]
    : [...baseColumns]
  state.search([])
})
async function find() {
  await state.run('find', async () => {
    found.value = await contactsApi.find(name.value.trim())
  })
}
async function act(action: string, id: string, version = 0) {
  await state.run(action, async () => {
    await contactsApi.act(action, id, version)
    if (action === 'apply') {
      ElMessage.success(t('申请已发送'))
      adding.value = false
    }
    await state.load()
  })
}
async function remove(row: Row) {
  try {
    if(preferences.confirmRemoval) await ElMessageBox.confirm(t('确认移除此联系人？'), t('提示'), { type: 'warning' })
  } catch {
    return
  }
  await act('remove', String(row.targetUserId), Number(row.version))
}
async function unblock(row:Row){
  try{await ElMessageBox.confirm(t('确认将此账号移出屏蔽列表？'),t('取消屏蔽'),{type:'warning',confirmButtonText:t('确认移出'),cancelButtonText:t('取消')})}catch{return}
  await act('unblock',String(row.targetUserId),Number(row.blockVersion))
}
async function handle(row: Row, accept: boolean) {
  await state.run('handle', async () => {
    await contactsApi.handle(row.id, Number(row.version), accept)
    await state.load()
    await syncChat(true).catch(()=>{})
  })
}
async function open(row: Row) {
  await state.run('open', async () => {
    const conversation = await messagesApi.open(String(row.targetUserId))
    await router.push({ path: '/personal/chat/messages', query: { conversation } })
  })
}
function add() {
  found.value = []
  name.value = ''
  adding.value = true
}
const stop = onChatChanged(() => {
  void state.load()
})
onBeforeUnmount(stop)
</script>
<template>
  <section class="contacts-workspace">
    <el-tabs v-model="tab" class="contact-tabs"
      ><el-tab-pane name="contacts" ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('联系人')}}</span></template></el-tab-pane><el-tab-pane

        name="requests" ><template #label><span class="tab-label"><AppIcon name="plus" :size="16"/>{{t('联系人申请')}}<el-badge v-if="contactRequestTotal" :value="contactRequestTotal" :max="99" /></span></template></el-tab-pane><el-tab-pane name="settings" ><template #label><span class="tab-label"><AppIcon name="settings" :size="16"/>{{t('设置')}}</span></template></el-tab-pane></el-tabs
    >
    <div v-if="tab==='settings'" class="contact-settings content-card">
      <h3>{{t('联系人设置')}}</h3>
      <div class="setting-row"><div><strong>{{t('显示联系人头像')}}</strong><p>{{t('在联系人列表中显示头像，方便识别账号。')}}</p></div><el-switch v-model="preferences.showAvatars" :aria-label="t('显示联系人头像')" /></div>
      <div class="setting-row"><div><strong>{{t('移除联系人前确认')}}</strong><p>{{t('避免误操作移除联系人；取消屏蔽始终需要确认。')}}</p></div><el-switch v-model="preferences.confirmRemoval" :aria-label="t('移除联系人前确认')" /></div>
      <el-button class="blocked-entry action-reset" type="warning" plain @click="blocksVisible=!blocksVisible"><AppIcon name="close" :size="16" />{{t(blocksVisible?'收起屏蔽列表':'屏蔽账号')}}<span> →</span></el-button>
    </div>
    <ResourceList v-if="tab!=='settings'||blocksVisible" :state="state"
      ><template #after-query
        ><el-button class="action-create" v-if="tab!=='settings' && auth.can('chat-contacts:apply')" type="success" @click="add"><AppIcon name="plus" :size="16" />{{
          t('添加联系人')
        }}</el-button></template
      ></ResourceList
    ><el-dialog
      v-model="adding"
      :title="t('添加联系人')"
      width="min(560px,95vw)"
      align-center
      append-to-body
      :close-on-click-modal="false"
      ><p class="find-hint">{{ t('输入完整登录账号，查找后发送联系人申请') }}</p>
      <el-input
        v-model="name"
        :placeholder="t('输入完整账号')"
        maxlength="100"
        clearable
        @keyup.enter="find"
        ><template #append
          ><el-button class="action-query" :disabled="!name.trim() || !!state.busy.value" @click="find"><AppIcon name="search" :size="16" />{{
            t('查找账号')
          }}</el-button></template
        ></el-input
      >
      <div v-for="user in found" :key="user.id" class="found-contact">
        <el-avatar :size="44" :src="user.avatarData || undefined">{{
          user.name.slice(0, 1)
        }}</el-avatar>
        <div>
          <strong>{{ user.name }}</strong
          ><small>{{ user.userName }}</small>
        </div>
        <el-button class="action-create" type="success" :disabled="!!state.busy.value" @click="act('apply', user.id)"><AppIcon name="plus" :size="16" />{{
          t('申请联系人')
        }}</el-button>
      </div>
      <el-empty v-if="!found.length" :description="t('请先查找账号')" :image-size="70"
    /></el-dialog>
  </section>
</template>
<style scoped>
.contact-settings{padding:24px}.setting-row{display:flex;align-items:center;justify-content:space-between;gap:20px;padding:16px 0;border-bottom:1px solid var(--el-border-color-lighter)}.setting-row p{font-size:13px;color:var(--el-text-color-secondary);margin:8px 0}.blocked-entry{margin-top:24px}

.contacts-workspace {
  height: 100%;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.contact-tabs {
  flex-shrink: 0;
  padding: 0 20px;
  background: var(--el-bg-color);
  border: 1px solid var(--el-border-color-light);
  border-radius: 12px;
}
.contact-tabs :deep(.el-tabs__header) {
  margin: 0;
}
.contact-tabs :deep(.el-tabs__item) {
  height: 52px;
  font-size: 14px;
}
.contacts-workspace > .resource-page {
  display: flex;
  flex-direction: column;
  flex: 1;
  min-height: 0;
}
.contacts-workspace :deep(.contact-identity) {
  display: flex;
  align-items: center;
  gap: 12px;
}
.contact-identity strong {
  font-weight: 500;
}
.find-hint {
  font-size: 13px;
  color: var(--el-text-color-secondary);
  margin: 0 0 16px;
}
.found-contact {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 20px 0;
}
.found-contact > div {
  flex: 1;
}
.found-contact small {
  display: block;
  margin-top: 5px;
  color: var(--el-text-color-secondary);
}
</style>
