<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import { computed, ref, watch, onMounted, onBeforeUnmount } from 'vue'
import { ElMessageBox } from 'element-plus'
import GomokuResult from './Shared/GomokuResult.vue'
import GomokuOnline from './Shared/GomokuOnline.vue'
import { t } from '@/i18n'
import { useRouter, useRoute } from 'vue-router'
import { turn, place, winner } from './rules'
import { chooseMove } from './ai'
import { useGameSession } from '../Shared/useGameSession'
const router = useRouter(),
  route = useRoute()
const mode = ref(route.query.mode === 'online' || route.query.matchId ? 'online' : 'local')
watch(() => [route.query.mode, route.query.matchId], () => {
  if (route.query.mode === 'online' || route.query.matchId) mode.value = 'online'
})
const opponent = ref<'ai' | 'local'>('ai'),
  difficulty = ref<'low' | 'medium' | 'high'>('medium'),
  thinkSeconds = ref(60)
const levels = [
  { code: 'low', label: '低' },
  { code: 'medium', label: '中' },
  { code: 'high', label: '高' },
] as const
const {
  auth,
  session,
  board,
  score,
  moves,
  seconds,
  busy,
  syncing,
  unsaved,
  error,
  finished,
  result,
  enabled,
  start,
  save,
  restart,
  begin,
  retry,
  load,
} = useGameSession(
  'gomoku',
  () => Array<number>(225).fill(0),
  () => ({
    opponent: opponent.value,
    difficulty: difficulty.value,
    thinkSeconds: thinkSeconds.value,
    turnDeadline: Date.now() + thinkSeconds.value * 1000,
  }),
)
const visible = ref(!document.hidden),
  thinking = ref(false),
  confirmingEnd = ref(false)
const current = computed(() => (board.value.cells.length ? turn(board.value.cells) : 1))
const victor = computed(() => board.value.timeoutWinner || winner(board.value.cells))
const remaining = computed(() => {
  void seconds.value
  return board.value.turnDeadline
    ? Math.max(0, Math.ceil((board.value.turnDeadline - Date.now()) / 1000))
    : null
})
const playable = computed(
  () =>
    mode.value === 'local' &&
    visible.value &&
    !!session.value &&
    !finished.value &&
    !busy.value &&
    !confirmingEnd.value &&
    !error.value &&
    auth.can('games-gomoku:play'),
)
const title = computed(() =>
  result.value === 'abandoned'
    ? '已结束游玩'
    : !victor.value
      ? '和棋'
      : board.value.opponent === 'ai'
        ? victor.value === 1
          ? '你获胜了'
          : '电脑获胜'
        : victor.value === 1
          ? '黑棋获胜'
          : '白棋获胜',
)
watch(board, (value) => {
  if (!session.value) return
  opponent.value = value.opponent === 'ai' ? 'ai' : 'local'
  difficulty.value = value.difficulty || 'medium'
  thinkSeconds.value = value.thinkSeconds || 60
})
watch(
  mode,
  (value) => {
    enabled.value = value === 'local'
  },
  { immediate: true },
)
function finishTimeout() {
  if (!playable.value || !board.value.turnDeadline || board.value.turnDeadline > Date.now())
    return false
  const color = current.value === 1 ? 2 : 1
  save(
    { ...board.value, timeoutWinner: color },
    score.value,
    moves.value,
    color === 1 ? 'black' : 'white',
  )
  return true
}
watch([seconds, playable], () => {
  finishTimeout()
})
function placeAt(index: number) {
  if (!playable.value || finishTimeout()) return
  const next = place(board.value.cells, index, current.value)
  if (!next) return
  const outcome =
    next.winner === 1 ? 'black' : next.winner === 2 ? 'white' : next.draw ? 'draw' : undefined
  save(
    {
      ...board.value,
      cells: next.cells,
      ...(board.value.turnDeadline
        ? { turnDeadline: Date.now() + (board.value.thinkSeconds || 60) * 1000 }
        : {}),
      steps: board.value.steps ? [...board.value.steps, { index, seconds: seconds.value }] : null,
    },
    score.value,
    moves.value + 1,
    outcome,
  )
}
function play(index: number) {
  if (thinking.value || (board.value.opponent === 'ai' && current.value === 2)) return
  placeAt(index)
}
let revision = 0
// 与小程序共用同样的分片、候选排序和限时搜索规则；隐藏页面或切换模式取消旧搜索。
watch(
  [board, playable],
  async () => {
    const token = ++revision
    thinking.value = false
    if (!playable.value || board.value.opponent !== 'ai' || current.value !== 2) return
    const cells = board.value.cells
    thinking.value = true
    const cancelled = () => token !== revision || !playable.value || board.value.cells !== cells
    const index = await chooseMove(cells, board.value.difficulty || 'medium', cancelled)
    if (cancelled()) return
    thinking.value = false
    if (index >= 0) placeAt(index)
  },
  { flush: 'post' },
)
async function chooseSettings(next: {
  opponent?: 'ai' | 'local'
  difficulty?: 'low' | 'medium' | 'high'
}) {
  if (busy.value || !auth.can('games-gomoku:play')) return
  if (
    (!next.opponent || next.opponent === opponent.value) &&
    (!next.difficulty || next.difficulty === difficulty.value)
  )
    return
  if (session.value && !finished.value) await begin(next)
  else {
    if (next.opponent) opponent.value = next.opponent
    if (next.difficulty) difficulty.value = next.difficulty
  }
}
async function end() {
  if (!playable.value) return
  const id = session.value?.id
  confirmingEnd.value = true
  try {
    await ElMessageBox.confirm(t('确定结束本局？'), t('提示'))
    if (id === session.value?.id && !finished.value)
      save(board.value, score.value, moves.value, 'abandoned')
  } catch {
    return
  } finally {
    confirmingEnd.value = false
  }
}
function visibility() {
  visible.value = !document.hidden
}
onMounted(() => document.addEventListener('visibilitychange', visibility))
onBeforeUnmount(() => {
  revision++
  document.removeEventListener('visibilitychange', visibility)
})
</script>
<template>
  <section class="game">
    <el-button
      v-if="auth.can('games-records:read')"
      class="action-history"
      @click="router.push({ path: '/games/records', query: { game: 'gomoku' } })"
      ><AppIcon name="logs" :size="16" />{{ t('历史记录') }}</el-button
    >
    <h2>{{ t('五子棋') }}</h2>
    <el-tabs v-model="mode">
      <el-tab-pane name="local"
        ><template #label
          ><span class="tab-label"
            ><AppIcon name="games-gomoku" :size="16" />{{ t('人机与同屏') }}</span
          ></template
        ></el-tab-pane
      >
      <el-tab-pane name="online"
        ><template #label
          ><span class="tab-label"
            ><AppIcon name="chat-contacts" :size="16" />{{ t('好友联机') }}</span
          ></template
        ></el-tab-pane
      >
    </el-tabs>
    <GomokuOnline v-if="mode === 'online'" />
    <template v-else>
      <p>{{ t('黑棋先行，连续五子获胜，不设禁手。人机模式玩家执黑，超时判负。') }}</p>
      <el-alert
        :title="t('个人娱乐记录，由客户端上报，不作为可信竞技成绩')"
        type="info"
        :closable="false"
      />
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <div class="toolbar">
        <el-button
          :type="opponent === 'ai' ? 'success' : 'default'"
          :disabled="busy || !auth.can('games-gomoku:play')"
          @click="chooseSettings({ opponent: 'ai' })"
          ><AppIcon name="games" :size="16" />{{ t('人机对弈') }}</el-button
        >
        <el-button
          :type="opponent === 'local' ? 'primary' : 'default'"
          :disabled="busy || !auth.can('games-gomoku:play')"
          @click="chooseSettings({ opponent: 'local' })"
          ><AppIcon name="personal" :size="16" />{{ t('双人同屏') }}</el-button
        >
        <template v-if="opponent === 'ai'"
          ><el-button
            v-for="level in levels"
            :key="level.code"
            :type="difficulty === level.code ? 'warning' : 'default'"
            :disabled="busy || !auth.can('games-gomoku:play')"
            @click="chooseSettings({ opponent: 'ai', difficulty: level.code })"
            ><AppIcon name="settings" :size="16" />{{ t(level.label) }}</el-button
          ></template
        >
        <label v-if="!session || finished"
          >{{ t('思考时间（秒）') }}
          <el-input-number v-model="thinkSeconds" :min="10" :max="600" :disabled="busy"
        /></label>
      </div>
      <GomokuResult v-if="finished" :title="title" :winner="victor" :moves="moves" :seconds="seconds" />
      <div class="toolbar">
        <span
          >{{
            t(finished ? title : thinking ? '电脑思考中' : current === 1 ? '黑棋落子' : '白棋落子')
          }}
          · {{ t('步数') }} {{ moves }} · {{ seconds }}s</span
        >
        <span v-if="remaining !== null && !finished"
          >{{ t('本手剩余') }} {{ remaining }} {{ t('秒') }}</span
        >
        <el-button
          v-if="!session"
          class="action-play"
          :loading="busy"
          :disabled="!auth.can('games-gomoku:play')"
          @click="start"
          ><AppIcon name="play" :size="16" />{{ t('开始游戏') }}</el-button
        >
        <el-button
          v-else
          class="action-restart"
          :loading="busy"
          :disabled="!auth.can('games-gomoku:play')"
          @click="restart"
          ><AppIcon name="restart" :size="16" />{{ t('重新开始') }}</el-button
        >
        <el-button
          v-if="session && !finished"
          type="danger"
          plain
          :disabled="!playable"
          @click="end"
          ><AppIcon name="close" :size="16" />{{ t('结束本局') }}</el-button
        >
        <el-button class="action-nav" @click="router.push('/games/lobby')"
          ><AppIcon name="back" :size="16" />{{ t('退出游戏') }}</el-button
        >
        <el-button v-if="error" class="action-save" :loading="syncing" @click="retry"
          ><AppIcon name="check" :size="16" />{{ t('重试') }}</el-button
        >
        <RefreshButton v-if="error" :loading="busy" label="重新加载存档" @click="load" />
        <span role="status">{{
          t(
            error
              ? '同步失败，请重试'
              : syncing
                ? '正在保存'
                : unsaved
                  ? '等待保存'
                  : session
                    ? '已保存'
                    : '',
          )
        }}</span>
      </div>
      <div class="board" :aria-label="t('五子棋棋盘')">
        <button
          v-for="(cell, index) in board.cells"
          :key="index"
          :disabled="!!cell || !playable || thinking || (board.opponent === 'ai' && current === 2)"
          :class="{ last: index === board.steps?.at(-1)?.index }"
          :aria-label="`${Math.floor(index / 15) + 1},${(index % 15) + 1}`"
          @click="play(index)"
        >
          <span v-if="cell" :class="cell === 1 ? 'black' : 'white'" />
        </button>
      </div>
    </template>
  </section>
</template>
<style scoped>
.game {
  padding: 20px;
  max-width: 900px;
  margin: auto;
}
.toolbar {
  display: flex;
  gap: 12px;
  align-items: center;
  flex-wrap: wrap;
  margin: 16px 0;
}
.board {
  display: grid;
  grid-template-columns: repeat(15, 1fr);
  max-width: 600px;
  background: #d8ad68;
  padding: 12px;
  border-radius: 10px;
  min-height: 100px;
}
.board button {
  position: relative;
  aspect-ratio: 1;
  background:
    linear-gradient(transparent 48%, #8c6838 49%, #8c6838 51%, transparent 52%),
    linear-gradient(90deg, transparent 48%, #8c6838 49%, #8c6838 51%, transparent 52%);
  border: 0;
  padding: 2px;
  cursor: pointer;
  min-width: 0;
}
.board span {
  display: block;
  width: 92%;
  height: 92%;
  border-radius: 50%;
  box-shadow: 1px 2px 3px #0005;
}
.black {
  background: radial-gradient(at 35% 30%, #555, #080808);
}
.white {
  background: radial-gradient(at 35% 30%, #fff, #ddd);
}
.last::after {
  content: '';
  position: absolute;
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: #e86142;
  left: calc(50% - 2.5px);
  top: calc(50% - 2.5px);
}
</style>
