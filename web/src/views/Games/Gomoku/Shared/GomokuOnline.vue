<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, onMounted, onBeforeUnmount, ref } from 'vue'
import GomokuResult from './GomokuResult.vue'
import { request } from '@/api/Common/client'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
type Match = {
  id: string
  version: number
  status: string
  opponentName: string
  opponentId: string
  myColor: number
  incoming: boolean
  cells: number[]
  moves: number
  winner: number
  lastIndex: number
}
type Friend = { targetUserId: string; name: string; userName: string; blocked: boolean }
type MatchSummary = Pick<Match, 'id' | 'version' | 'status' | 'opponentName' | 'opponentId' | 'incoming'>
const auth = useAuthStore(),
  rows = ref<MatchSummary[]>([]),
  active = ref<Match>(),
  page = ref(1),
  total = ref(0),
  busy = ref(false),
  loading = ref(false),
  error = ref(''),
  friend = ref(''),
  friends = ref<Friend[]>([]),
  friendPage = ref(1),
  friendTotal = ref(0),
  friendKeyword = ref(''),
  friendLoading = ref(false)
const base = '/games/gomoku/online',
  canPlay = computed(() => auth.can('games-gomoku:play')),
  myTurn = computed(
    () =>
      active.value?.status === 'active' &&
      (active.value.moves % 2 === 0 ? 1 : 2) === active.value.myColor,
  )
const labels: Record<string, string> = {
  pending: '等待接受',
  active: '进行中',
  declined: '已拒绝',
  cancelled: '已取消',
  expired: '已过期',
  finished: '已结束',
}
let timer: ReturnType<typeof setTimeout> | undefined,
  disposed = false,
  fetching = false,
  friendVersion = 0,
  selectionVersion = 0
async function selectMatch(row: MatchSummary) {
  if (busy.value || disposed) return
  const version = ++selectionVersion
  try {
    const value = await request<Match>(base + '/' + row.id)
    if (!disposed && version === selectionVersion) active.value = value
  } catch (e) {
    if (!disposed && version === selectionVersion) error.value = String(e)
  }
}
async function load() {
  if (fetching || disposed) return
  fetching = true
  loading.value = true
  try {
    const data = await request<{ items: MatchSummary[]; total: number }>(base + '?page=' + page.value)
    if (disposed) return
    rows.value = data.items
    total.value = data.total
    if (active.value) {
      const id = active.value.id
      const summary = data.items.find((x) => x.id === id)
      if (summary?.version === active.value.version && summary.status === active.value.status) return
      const value = await request<Match>(base + '/' + id)
      if (!disposed && active.value?.id === id && value.version >= active.value.version) active.value = value
    }
  } catch (e) {
    if (!disposed) error.value = String(e)
  } finally {
    loading.value = false
    fetching = false
  }
}
async function contacts(reset = false) {
  if (reset) friendPage.value = 1
  const version = ++friendVersion
  friendLoading.value = true
  try {
    const filters = friendKeyword.value.trim()
      ? JSON.stringify([
          { field: 'name', operator: 'contains', values: [friendKeyword.value.trim()] },
        ])
      : ''
    const data = await request<{ items: Friend[]; total: number }>(
      '/personal/chat/contacts/page?' +
        new URLSearchParams({
          tab: 'contacts',
          page: String(friendPage.value),
          pageSize: '20',
          filters,
        }),
    )
    if (disposed || version !== friendVersion) return
    friends.value = data.items
    friendTotal.value = data.total
  } catch (e) {
    if (!disposed) error.value = String(e)
  } finally {
    if (version === friendVersion) friendLoading.value = false
  }
}
async function act(action: string, extra: Record<string, unknown> = {}) {
  if (busy.value || !canPlay.value) return
  busy.value = true
  error.value = ''
  try {
    const selected = active.value
    const result = await request<Match>(
      action === 'invite' ? base : base + '/' + selected?.id + '/' + action,
      {
        method: 'POST',
        body: { version: selected?.version, ...extra, clientRequestId: createUuid() },
      },
    )
    if (disposed) return
    active.value = result
    await load()
  } catch (e) {
    if (!disposed) {
      error.value = String(e)
      await load()
    }
  } finally {
    busy.value = false
  }
}
async function poll() {
  if (disposed) return
  if (!document.hidden && !busy.value) await load()
  if (!disposed) timer = setTimeout(poll, 2500)
}
onMounted(() => {
  void poll()
  if (auth.can('chat-contacts:read')) void contacts()
})
onBeforeUnmount(() => {
  disposed = true
  friendVersion++
  clearTimeout(timer)
})
</script>
<template>
  <div class="online">
    <el-alert
      :title="
        t('邀请好友后，对方在五子棋的好友联机页签接受邀请即可开始。黑棋先行，邀请十分钟内有效。')
      "
      type="info"
      :closable="false"
    />
    <el-alert v-if="error" :title="error" type="error" :closable="false" @close="error = ''" />
    <div class="online-layout">
      <aside class="match-panel">
        <div class="panel-head">
          <strong>{{ t('好友对局') }}</strong
          ><RefreshButton :loading="loading" @click="load" />
        </div>
        <div class="invite-bar" v-if="canPlay && auth.can('chat-contacts:read')">
          <el-select
            v-model="friend"
            filterable
            remote
            :remote-method="
              (query: string) => {
                friendKeyword = query
                contacts(true)
              }
            "
            :loading="friendLoading"
            :placeholder="t('选择好友')"
            @visible-change="(value: boolean) => value && contacts()"
          >
            <el-option
              v-for="item in friends"
              :key="item.targetUserId"
              :value="item.targetUserId"
              :label="item.name || item.userName"
              :disabled="item.blocked"
            />
            <template #header
              ><el-input
                v-model="friendKeyword"
                clearable
                :placeholder="t('搜索联系人名称')"
                @keyup.enter="contacts(true)"
                @clear="contacts(true)"
            /></template>
            <template #footer
              ><el-pagination
                small
                layout="prev, next"
                :total="friendTotal"
                :page-size="20"
                v-model:current-page="friendPage"
                @current-change="() => contacts()"
            /></template>
          </el-select>
          <el-button
            type="primary"
            :loading="busy"
            :disabled="!friend"
            @click="act('invite', { targetUserId: friend })"
            ><AppIcon name="arrow" :size="16" />{{ t('邀请') }}</el-button
          >
        </div>
        <el-empty v-if="!rows.length" :description="t('暂无好友对局')" />
        <button
          v-for="row in rows"
          :key="row.id"
          class="match-row"
          :class="{ selected: active?.id === row.id }"
          @click="selectMatch(row)"
        >
          <span class="avatar">{{ (row.opponentName || '?').slice(0, 1) }}</span
          ><span class="match-info"
            ><strong>{{ row.opponentName }}</strong
            ><small
              >{{ t(row.incoming ? '好友邀请' : '我的邀请') }} ·
              {{ t(labels[row.status] || row.status) }}</small
            ></span
          >
          <el-tag v-if="row.status === 'pending' && row.incoming" type="warning" size="small">{{
            t('待接受')
          }}</el-tag>
        </button>
        <el-pagination
          small
          layout="prev, pager, next"
          :total="total"
          :page-size="20"
          v-model:current-page="page"
          @current-change="load"
        />
      </aside>
      <main class="play-panel" v-if="active">
        <div class="panel-head">
          <strong
            >{{ active.opponentName }} ·
            {{ t(active.myColor === 1 ? '你执黑棋' : '你执白棋') }}</strong
          ><el-tag :type="myTurn ? 'success' : 'info'">{{
            t(
              active.status === 'active'
                ? myTurn
                  ? '轮到你落子'
                  : '等待好友落子'
                : labels[active.status] || active.status,
            )
          }}</el-tag>
        </div>
        <div class="actions" v-if="active.status === 'pending' && canPlay">
          <template v-if="active.incoming"
            ><el-button class="action-save" type="primary" :loading="busy" @click="act('respond', { accept: true })"><AppIcon name="check" :size="16" />{{
              t('接受邀请')
            }}</el-button
            ><el-button class="action-delete"
              type="danger"
              plain
              :disabled="busy"
              @click="act('respond', { accept: false })"
              ><AppIcon name="delete" :size="16" />{{ t('拒绝') }}</el-button
            ></template
          >
          <el-button class="action-close" v-else type="warning" plain :disabled="busy" @click="act('cancel')"><AppIcon name="close" :size="16" />{{
            t('取消邀请')
          }}</el-button>
        </div>
        <div class="online-board" :aria-label="t('联机五子棋棋盘')">
          <button
            v-for="(cell, index) in active.cells"
            :key="index"
            :disabled="!!cell || !myTurn || busy || !canPlay"
            :class="{ last: index === active.lastIndex }"
            :aria-label="`${Math.floor(index / 15) + 1},${(index % 15) + 1}`"
            @click="act('move', { index })"
          >
            <span v-if="cell" :class="cell === 1 ? 'black' : 'white'" />
          </button>
        </div>
        <div class="panel-head">
          <span>{{ t('步数') }} {{ active.moves }}</span
          ><el-popconfirm
            v-if="active.status === 'active' && canPlay"
            :title="t('确定认输并结束本局？')"
            @confirm="act('resign')"
            ><template #reference
              ><el-button class="action-delete" type="danger" plain :disabled="busy"><AppIcon name="delete" :size="16" />{{ t('认输') }}</el-button></template
            ></el-popconfirm
          >
        </div>
        <GomokuResult :key="active.id" v-if="active.status==='finished'" :title="active.winner===0?'和棋':active.winner===active.myColor?'你获胜了':'好友获胜'" :winner="active.winner" :moves="active.moves" />
      </main>
      <el-empty v-else class="play-panel" :description="t('选择好友对局，或发送新的邀请')" />
    </div>
  </div>
</template>
<style scoped>
.online {
  display: grid;
  gap: 16px;
}
.online-layout {
  display: grid;
  grid-template-columns: 280px minmax(0, 1fr);
  gap: 20px;
  align-items: start;
}
.match-panel,
.play-panel {
  padding: 18px;
  border: 1px solid var(--el-border-color-light);
  border-radius: 14px;
  background: var(--el-bg-color);
}
.panel-head {
  display: flex;
  gap: 12px;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 16px;
}
.invite-bar {
  display: flex;
  gap: 8px;
  margin-bottom: 16px;
}
.invite-bar .el-select {
  min-width: 0;
}
.match-row {
  width: 100%;
  display: flex;
  gap: 12px;
  align-items: center;
  padding: 12px;
  border: 0;
  border-radius: 10px;
  text-align: left;
  background: transparent;
  color: var(--el-text-color-primary);
  cursor: pointer;
  margin: 6px 0;
}
.match-row:hover,
.match-row.selected {
  background: var(--el-color-primary-light-9);
}
.avatar {
  display: grid;
  place-items: center;
  flex: 0 0 36px;
  height: 36px;
  border-radius: 12px;
  background: var(--el-color-primary-light-8);
  color: var(--el-color-primary);
}
.match-info {
  display: grid;
  gap: 6px;
  min-width: 0;
}
.match-info strong {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.match-info small {
  color: var(--el-text-color-secondary);
}
.actions {
  margin-bottom: 12px;
}
.online-board {
  display: grid;
  grid-template-columns: repeat(15, 1fr);
  width: 100%;
  max-width: 560px;
  box-sizing: border-box;
  padding: 12px;
  background: #d9b77e;
  border-radius: 10px;
  box-shadow: inset 0 0 20px #9d713b33;
  margin: 0 auto 16px;
}
.online-board button {
  position: relative;
  aspect-ratio: 1;
  border: 0;
  padding: 2px;
  background:
    linear-gradient(transparent 49%, #92704b 49%, #92704b 51%, transparent 51%),
    linear-gradient(90deg, transparent 49%, #92704b 49%, #92704b 51%, transparent 51%);
  cursor: pointer;
  min-width: 0;
}
.online-board button:disabled {
  cursor: default;
}
.online-board span {
  display: block;
  width: 100%;
  height: 100%;
  border-radius: 50%;
  box-shadow: 1px 2px 3px #0005;
}
.black {
  background: radial-gradient(circle at 35% 30%, #555, #111 70%);
}
.white {
  background: radial-gradient(circle at 35% 30%, #fff, #ddd 75%);
}
.last:after {
  content: '';
  position: absolute;
  width: 5px;
  height: 5px;
  background: #e86142;
  border-radius: 50%;
  left: calc(50% - 2.5px);
  top: calc(50% - 2.5px);
}
@media (max-width: 760px) {
  .online-layout {
    grid-template-columns: 1fr;
  }
  .play-panel {
    padding: 12px;
  }
}
</style>
