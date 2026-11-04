<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, ref } from 'vue'
import GomokuResult from './Shared/GomokuResult.vue'
import GomokuOnline from './Shared/GomokuOnline.vue'
import { t } from '@/i18n'
import { useRouter } from 'vue-router'
import { turn, place, winner } from './rules'
import { useGameSession } from '../Shared/useGameSession'
const router = useRouter()
const mode = ref('local')
const {
  auth,
  session,
  board,
  score,
  moves,
  seconds,
  busy,
  error,
  finished,
  start,
  save,
  restart,
  retry,
  load,
} = useGameSession('gomoku', () => Array<number>(225).fill(0))
const current = computed(() => (board.value.cells.length ? turn(board.value.cells) : 1)),
  victor = computed(() => winner(board.value.cells))
async function play(index: number) {
  if (
    busy.value ||
    finished.value ||
    error.value ||
    !session.value ||
    !auth.can('games-gomoku:play')
  )
    return
  const next = place(board.value.cells, index, current.value)
  if (!next) return
  const result =
    next.winner === 1 ? 'black' : next.winner === 2 ? 'white' : next.draw ? 'draw' : undefined
  await save({ ...board.value, cells: next.cells, steps: board.value.steps ? [...board.value.steps, {index, seconds: seconds.value}] : null }, score.value, moves.value + 1, result)
}
</script>
<template>
  <section class="game">
    <el-button class="action-history"
      v-if="auth.can('games-records:read')"
      @click="$router.push({ path: '/games/records', query: { game: 'gomoku' } })"
      ><AppIcon name="logs" :size="16" />{{ t('历史记录') }}</el-button
    >
    <h2>{{ t('五子棋') }}</h2>
    <el-tabs v-model="mode"
      ><el-tab-pane name="local" ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('本地双人')}}</span></template></el-tab-pane><el-tab-pane

        name="online"
    ><template #label><span class="tab-label"><AppIcon name="menus" :size="16"/>{{t('好友联机')}}</span></template></el-tab-pane></el-tabs>
    <GomokuOnline v-if="mode === 'online'" />
    <template v-else>
      <p>
        {{
          t(
            '同设备本地双人，自由规则：黑先，轮流落子，任意方向连续五子获胜，满盘无胜者为和棋；不设禁手。',
          )
        }}
      </p>
      <el-alert
        :title="t('个人娱乐记录，由客户端上报，不作为可信竞技成绩')"
        type="info"
        :closable="false"
      /><el-alert v-if="error" :title="error" type="error" :closable="false" />
      <GomokuResult v-if="finished" :title="victor===1?'黑棋获胜':victor===2?'白棋获胜':'和棋'" :winner="victor" :moves="moves" />
      <div class="toolbar">
        <span
          >{{
            t(
              finished
                ? victor === 1
                  ? '黑棋获胜'
                  : victor === 2
                    ? '白棋获胜'
                    : '和棋'
                : current === 1
                  ? '黑棋落子'
                  : '白棋落子',
            )
          }}
          · {{ t('步数') }} {{ moves }} · {{ seconds }}s</span
        ><el-button class="action-play"
          v-if="!session"
          :loading="busy"
          :disabled="!auth.can('games-gomoku:play')"
          @click="start"
          ><AppIcon name="play" :size="16" />{{ t('开始游戏') }}</el-button
        ><el-button class="action-restart" v-else :loading="busy" @click="restart"><AppIcon name="restart" :size="16" />{{ t('重新开始') }}</el-button
        ><el-button class="action-nav" @click="router.push('/games/lobby')"><AppIcon name="back" :size="16" />{{ t('退出游戏') }}</el-button
        ><el-button class="action-save" v-if="error" @click="retry"><AppIcon name="check" :size="16" />{{ t('重试保存') }}</el-button
        ><el-button class="action-reset" v-if="error" @click="load"><AppIcon name="refresh" :size="16" />{{ t('重新加载存档') }}</el-button>
      </div>
      <div class="board" :aria-label="t('五子棋棋盘')">
        <button
          v-for="(cell, index) in board.cells"
          :key="index"
          :disabled="!!cell || finished || busy"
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
</style>
