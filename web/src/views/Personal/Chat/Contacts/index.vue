<script setup lang="ts">
import { h, ref, reactive, onBeforeUnmount, watch } from 'vue'
import { useRouter } from 'vue-router'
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
import { onChatChanged } from '@/api/Personal/Chat/Shared/realtime'
import type { ChatUser } from '@/api/Personal/Chat/Shared/types'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore(),
  router = useRouter(),
  tab = ref('contacts'),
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
        tab: tab.value,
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
          h(ElAvatar, { size: 36, src: String(row.avatarData || '') }, () =>
            String(row.name || '?').slice(0, 1),
          ),
          h('strong', String(row.name || '')),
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
        t(label),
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
    } else if (tab.value === 'blocks' && auth.can('chat-contacts:block'))
      buttons.push(
        button('取消屏蔽', 'warning', () =>
          act('unblock', String(row.targetUserId), Number(row.blockVersion)),
        ),
      )
    return buttons
  },
})
watch(tab, () => {
  module.columns = tab.value === 'requests'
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
    await ElMessageBox.confirm(t('确认移除此联系人？'), t('提示'), { type: 'warning' })
  } catch {
    return
  }
  await act('remove', String(row.targetUserId), Number(row.version))
}
async function handle(row: Row, accept: boolean) {
  await state.run('handle', async () => {
    await contactsApi.handle(row.id, Number(row.version), accept)
    await state.load()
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
      ><el-tab-pane :label="t('联系人')" name="contacts" /><el-tab-pane
        :label="t('联系人申请')"
        name="requests" /><el-tab-pane :label="t('我的屏蔽')" name="blocks" /></el-tabs
    ><ResourceList :state="state"
      ><template #after-query
        ><el-button v-if="auth.can('chat-contacts:apply')" type="success" @click="add">{{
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
          ><el-button :disabled="!name.trim() || !!state.busy.value" @click="find">{{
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
        <el-button type="success" :disabled="!!state.busy.value" @click="act('apply', user.id)">{{
          t('申请联系人')
        }}</el-button>
      </div>
      <el-empty v-if="!found.length" :description="t('请先查找账号')" :image-size="70"
    /></el-dialog>
  </section>
</template>
<style scoped>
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
