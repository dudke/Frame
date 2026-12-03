<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, onMounted, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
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
  thinkSeconds: number
  round: number
  choiceDeadline: string | null
  turnDeadline: string | null
  pausedAt?: string | null
  startedAt: string | null
  endedAt: string | null
  pausedSeconds: number
  pauseRequested?: boolean
  canRespondPause?: boolean
  serverNow: string
  ownerFirst: number | null
  opponentFirst: number | null
  ownerConfirmed: boolean
  opponentConfirmed: boolean
  message: string
}
type Friend = { targetUserId: string; name: string; userName: string; blocked: boolean }
type MatchSummary = Pick<
  Match,
  'id' | 'version' | 'status' | 'opponentName' | 'opponentId' | 'incoming'
>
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
const friendDialog = ref(false),
  route = useRoute(),
  actor = auth.profile?.user.id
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
  paused: '已暂停',
  declined: '已拒绝',
  cancelled: '已取消',
  expired: '已过期',
  finished: '已结束',
  ready: '准备就绪',
  choosing: '选择先手',
  confirming: '等待双方确认',
}
const now = ref(Date.now()),
  clockOffset = ref(0)
const countdown = computed(() => {
  const match = active.value
  if (!match) return 0
  const deadline = match.status === 'choosing' ? match.choiceDeadline : match.turnDeadline
  const current = match.pausedAt ? Date.parse(match.pausedAt) : now.value + clockOffset.value
  return deadline ? Math.max(0, Math.ceil((Date.parse(deadline) - current) / 1000)) : 0
})
const seconds = computed(() => {
  const match = active.value
  if (!match?.startedAt) return 0
  const end = match.pausedAt || match.endedAt
  return Math.max(0, Math.floor(((end ? Date.parse(end) : now.value + clockOffset.value) -
    Date.parse(match.startedAt)) / 1000 - (match.pausedSeconds || 0)))
})
const notifiedChoices = new Set<string>()
async function confirmChoice(value: Match) {
  const key = value.id + ':' + value.round
  if (!canPlay.value || notifiedChoices.has(key) ||
    (value.incoming ? value.opponentConfirmed : value.ownerConfirmed)) return
  notifiedChoices.add(key)
  try {
    await ElMessageBox.alert(t(value.message || '请重新选择先手'), t('请重新选择先手'), {
      confirmButtonText: t('确认重选'), closeOnClickModal: false,
    })
    if (!disposed && active.value?.id === value.id && active.value.round === value.round &&
      active.value.status === 'confirming') await act('confirm')
  } catch { /* 关闭弹窗后仍可通过棋盘上的确认按钮继续。 */ }
}
function assign(value: Match) {
  if (active.value?.id === value.id && value.version < active.value.version) return
  if (active.value?.id === value.id && active.value.thinkSeconds !== value.thinkSeconds)
    ElMessage.info(t('思考时间已改为') + ' ' + value.thinkSeconds + ' ' + t('秒'))
  if (value.serverNow) clockOffset.value = Date.parse(value.serverNow) - Date.now()
  active.value = value
  rows.value = rows.value.map((row) =>
    row.id === value.id ? { ...row, version: value.version, status: value.status } : row,
  )
  if (value.status === 'confirming') void confirmChoice(value)
}
function changeThink(value: number | undefined) {
  if (value !== undefined) void act('settings', { thinkSeconds: value })
}
let clock: ReturnType<typeof setInterval> | undefined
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
    if (!disposed && version === selectionVersion) assign(value)
  } catch (e) {
    if (!disposed && version === selectionVersion) error.value = String(e)
  }
}
async function load(refreshList = true) {
  if (fetching || disposed) return
  fetching = true
  loading.value = true
  const selection = selectionVersion
  try {
    if (refreshList || !active.value) {
      const data = await request<{ items: MatchSummary[]; total: number }>(
        base + '?page=' + page.value,
      )
      if (disposed) return
      rows.value = data.items
      total.value = data.total
      if (!active.value && !busy.value && selection === selectionVersion) {
        const current = data.items.find(row =>
          ['pending', 'ready', 'choosing', 'confirming', 'active', 'paused'].includes(row.status))
        if (current) await selectMatch(current)
      }
    }
    if (active.value) {
      const id = active.value.id
      const selection = selectionVersion
      const value = await request<Match>(base + '/' + id)
      if (
        !disposed &&
        !busy.value &&
        selection === selectionVersion &&
        active.value?.id === id &&
        value.version >= active.value.version
      )
        assign(value)
    }
  } catch (e) {
    if (!disposed) error.value = String(e)
  } finally {
    loading.value = false
    fetching = false
  }
}
async function contacts(reset = false) {
  if (disposed || !auth.can('chat-contacts:read')) return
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
function openFriends() {
  friendDialog.value = true
  void contacts(true)
}
let command: { fingerprint: string; body: Record<string, unknown> } | undefined
async function act(action: string, extra: Record<string, unknown> = {}) {
  if (disposed || busy.value || !canPlay.value) return
  const selected = active.value
  if (action !== 'invite' && !selected) return
  const index = extra.index
  if (
    action === 'move' &&
    (!selected ||
      !myTurn.value ||
      typeof index !== 'number' ||
      !Number.isInteger(index) ||
      index < 0 ||
      index >= 225 ||
      selected.cells[index])
  )
    return
  const fingerprint = JSON.stringify([
    action,
    action === 'invite' ? null : selected?.id,
    action === 'invite' ? null : selected?.version,
    extra,
  ])
  if (command?.fingerprint !== fingerprint)
    command = {
      fingerprint,
      body: {
        version: selected?.version,
        ...extra,
        ...(action === 'choose' || action === 'confirm' ? { round: selected?.round } : {}),
        clientRequestId: createUuid(),
      },
    }
  busy.value = true
  selectionVersion++
  error.value = ''
  if (action === 'move' && selected && typeof index === 'number') {
    const cells = selected.cells.slice()
    cells[index] = selected.myColor
    active.value = { ...selected, cells, moves: selected.moves + 1, lastIndex: index }
  }
  try {
    const result = await request<Match>(
      action === 'invite' ? base : base + '/' + selected?.id + '/' + action,
      {
        method: 'POST',
        body: command.body,
      },
    )
    if (disposed) return
    assign(result)
    command = undefined
    if (action === 'invite') friendDialog.value = false
    await load()
  } catch (e) {
    if (!disposed) {
      error.value = String(e)
      if (selected) {
        active.value = selected
        try {
          const current = await request<Match>(base + '/' + selected.id)
          if (!disposed) assign(current)
        } catch {
          /* 保留原幂等命令供重试。 */
        }
      }
    }
  } finally {
    busy.value = false
  }
}
async function poll() {
  if (disposed) return
  if (!document.hidden && !busy.value) {
    const inProgress =
      active.value && ['choosing', 'confirming', 'active', 'paused'].includes(active.value.status)
    await load(!inProgress || !rows.value.length)
  }
  if (!disposed)
    timer = setTimeout(
      poll,
      active.value && ['choosing', 'confirming', 'active', 'paused'].includes(active.value.status)
        ? 1000
        : 3000,
    )
}
watch(
  () => auth.profile?.user.id,
  (id) => {
    if (id !== actor) {
      disposed = true
      active.value = undefined
      rows.value = []
      friends.value = []
      clearTimeout(timer)
      clearInterval(clock)
    }
  },
)
onMounted(async () => {
  clock = setInterval(() => {
    now.value = Date.now()
  }, 250)
  await openLinkedMatch()
  void poll()
})
async function openLinkedMatch() {
  const id = route.query.matchId
  if (typeof id === 'string') {
    const selection = ++selectionVersion
    try {
      const match = await request<Match>(base + '/' + encodeURIComponent(id))
      if (!disposed && selection === selectionVersion) assign(match)
    } catch (cause) {
      if (!disposed && selection === selectionVersion) error.value = String(cause)
    }
  }
}
watch(() => route.query.matchId, openLinkedMatch)
onBeforeUnmount(() => {
  disposed = true
  friendVersion++
  clearTimeout(timer)
  clearInterval(clock)
})
</script>
<template>
  <div class="online">
    <el-alert
      :title="t('好友接受后，任一方可选择随机或指定先手开始对局。黑棋先行，邀请十分钟内有效。')"
      type="info"
      :closable="false"
    />
    <el-alert v-if="error" :title="error" type="error" :closable="false" @close="error = ''" />
    <div class="online-layout">
      <aside class="match-panel">
        <div class="panel-head">
          <strong>{{ t('好友对局') }}</strong
          ><RefreshButton :loading="loading" @click="load()" />
        </div>
        <el-button
          v-if="canPlay && auth.can('chat-contacts:read')"
          type="success"
          @click="openFriends"
          ><AppIcon name="chat-contacts" :size="16" />{{ t('邀请好友') }}</el-button
        >
        <el-dialog
          v-model="friendDialog"
          :title="t('邀请好友')"
          width="min(480px,92vw)"
          append-to-body
        >
          <el-alert v-if="error" :title="error" type="error" :closable="false" />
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
              @click="act('invite', { targetUserId: friend, setup: true })"
              ><AppIcon name="arrow" :size="16" />{{ t('邀请') }}</el-button
            >
          </div>
        </el-dialog>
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
          @current-change="() => load()"
        />
      </aside>
      <main class="play-panel" v-if="active">
        <div class="panel-head">
          <strong
            >{{ active.opponentName }} ·
            {{
              t(active.myColor === 1 ? '你执黑棋' : active.myColor === 2 ? '你执白棋' : '先手待定')
            }}</strong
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
            ><el-button
              class="action-save"
              type="primary"
              :loading="busy"
              @click="act('respond', { accept: true })"
              ><AppIcon name="check" :size="16" />{{ t('接受邀请') }}</el-button
            ><el-button
              class="action-delete"
              type="danger"
              plain
              :disabled="busy"
              @click="act('respond', { accept: false })"
              ><AppIcon name="delete" :size="16" />{{ t('拒绝') }}</el-button
            ></template
          >
          <el-button
            class="action-close"
            v-else
            type="warning"
            plain
            :disabled="busy"
            @click="act('cancel')"
            ><AppIcon name="close" :size="16" />{{ t('取消邀请') }}</el-button
          >
        </div>
        <div v-if="active.status === 'ready' && canPlay" class="setup-actions">
          <span>{{ t('思考时间（秒）') }}</span
          ><el-input-number
            :model-value="active.thinkSeconds"
            :min="10"
            :max="600"
            :disabled="busy"
            @change="changeThink"
          />
          <el-button type="success" :disabled="busy" @click="act('start', { mode: 'random' })"
            ><AppIcon name="play" :size="16" />{{ t('随机先行') }}</el-button
          >
          <el-button type="primary" :disabled="busy" @click="act('start', { mode: 'specified' })"
            ><AppIcon name="personal" :size="16" />{{ t('指定先行') }}</el-button
          >
        </div>
        <el-alert
          v-if="active.message"
          :title="t(active.canRespondPause ? '好友申请暂停，请选择同意或拒绝' : active.message)"
          :closable="false"
          type="info"
        />
        <div v-if="active.status === 'choosing' && canPlay" class="setup-actions">
          <span>{{ t('选择先手') }} · {{ countdown }} {{ t('秒') }}</span>
          <el-button
            :type="
              (active.incoming ? active.opponentFirst : active.ownerFirst) ===
              (active.incoming ? 2 : 1)
                ? 'success'
                : 'primary'
            "
            :disabled="busy || countdown === 0"
            @click="act('choose', { first: active.incoming ? 2 : 1 })"
            ><AppIcon name="personal" :size="16" />{{ t('我先行') }}</el-button
          >
          <el-button
            :type="
              (active.incoming ? active.opponentFirst : active.ownerFirst) ===
              (active.incoming ? 1 : 2)
                ? 'success'
                : 'warning'
            "
            :disabled="busy || countdown === 0"
            @click="act('choose', { first: active.incoming ? 1 : 2 })"
            ><AppIcon name="personal" :size="16" />{{ t('好友先行') }}</el-button
          >
        </div>
        <el-button
          v-if="active.status === 'confirming' && canPlay"
          type="success"
          :disabled="busy || (active.incoming ? active.opponentConfirmed : active.ownerConfirmed)"
          @click="act('confirm')"
          ><AppIcon name="check" :size="16" />{{
            t(
              (active.incoming ? active.opponentConfirmed : active.ownerConfirmed)
                ? '已确认，等待好友'
                : '确认重新选择',
            )
          }}</el-button
        >
        <div
          v-if="['active', 'paused'].includes(active.status) && active.turnDeadline"
          class="setup-actions"
        >
          {{ t('本手剩余') }} {{ countdown }} {{ t('秒') }}
        </div>
        <div v-if="canPlay && ['active', 'paused'].includes(active.status)" class="setup-actions">
          <el-button
            v-if="active.status === 'paused'"
            type="success"
            :disabled="busy"
            @click="act('resume')"
            ><AppIcon name="play" :size="16" />{{ t('继续对弈') }}</el-button
          >
          <el-button
            v-else-if="!active.pauseRequested"
            type="warning"
            :disabled="busy"
            @click="act('pause')"
            ><AppIcon name="pause" :size="16" />{{ t('申请暂停') }}</el-button
          >
          <template v-else-if="active.canRespondPause">
            <el-button
              type="success"
              :disabled="busy"
              @click="act('pause-response', { accept: true })"
              ><AppIcon name="check" :size="16" />{{ t('同意暂停') }}</el-button
            >
            <el-button
              type="danger"
              plain
              :disabled="busy"
              @click="act('pause-response', { accept: false })"
              ><AppIcon name="close" :size="16" />{{ t('拒绝暂停') }}</el-button
            >
          </template>
        </div>
        <el-button
          v-if="['ready', 'choosing', 'confirming'].includes(active.status) && canPlay"
          type="warning"
          plain
          :disabled="busy"
          @click="act('cancel')"
          ><AppIcon name="close" :size="16" />{{ t('退出本次准备') }}</el-button
        >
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
          <span>{{ t('步数') }} {{ active.moves }} · {{ t('用时') }} {{ seconds }} {{ t('秒') }}</span
          ><el-popconfirm
            v-if="['active', 'paused'].includes(active.status) && canPlay"
            :title="t('确定认输并结束本局？')"
            @confirm="act('resign')"
            ><template #reference
              ><el-button class="action-delete" type="danger" plain :disabled="busy"
                ><AppIcon name="delete" :size="16" />{{ t('认输') }}</el-button
              ></template
            ></el-popconfirm
          >
        </div>
        <GomokuResult
          :key="active.id"
          v-if="active.status === 'finished'"
          :title="
            active.winner === 0
              ? '和棋'
              : active.winner === active.myColor
                ? '你获胜了'
                : '好友获胜'
          "
          :winner="active.winner"
          :moves="active.moves"
          :seconds="seconds"
          :message="active.message"
        />
      </main>
      <el-empty v-else class="play-panel" :description="t('选择好友对局，或发送新的邀请')" />
    </div>
  </div>
</template>
<style scoped>
.setup-actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 12px;
  margin: 16px 0;
}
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
