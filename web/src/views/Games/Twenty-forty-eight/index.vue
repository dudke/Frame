<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ref, computed, watch } from 'vue'
import { t } from '@/i18n'
import { useRouter } from 'vue-router'
import { slide, spawn, canMove, initial2048, type Direction } from './rules'
import { useGameSession } from '../Shared/useGameSession'
const router = useRouter()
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
} = useGameSession('twenty-forty-eight', initial2048)
const won = computed(() => board.value.cells.some((value) => value >= 2048)),
  victory = ref(false)
watch(
  [board, finished],
  () => {
    victory.value = won.value && !board.value.continued && !finished.value
  },
  { deep: true },
)
async function move(direction: Direction) {
  if (
    !session.value ||
    finished.value ||
    busy.value ||
    error.value ||
    victory.value ||
    !auth.can('games-twenty-forty-eight:play')
  )
    return
  const next = slide(board.value.cells, direction)
  if (!next.changed) return
  const cells = spawn(next.cells),
    result = !canMove(cells) ? (cells.some((x) => x >= 2048) ? 'won' : 'lost') : undefined
  const ok = await save(
    { ...board.value, cells },
    score.value + next.score,
    moves.value + 1,
    result,
  )
  if (ok && !result && won.value && !board.value.continued) victory.value = true
}
function key(event: KeyboardEvent) {
  if (
    (event.target as HTMLElement).closest('input,textarea,select,[contenteditable=true]') ||
    event.altKey ||
    event.ctrlKey ||
    event.metaKey
  )
    return
  const direction = (
    { ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down' } as Record<
      string,
      Direction
    >
  )[event.key]
  if (direction) {
    event.preventDefault()
    void move(direction)
  }
}
async function continueGame() {
  if (await save({ ...board.value, continued: true })) victory.value = false
}
</script>
<template>
  <section class="game">
    <el-button class="action-history"
      v-if="auth.can('games-records:read')"
      @click="$router.push({ path: '/games/records', query: { game: 'twenty-forty-eight' } })"
      ><AppIcon name="logs" :size="16" />{{ t('历史记录') }}</el-button
    >
    <h2>2048</h2>
    <p>{{ t('方向键移动，相同数字合并；每个方块一次移动最多合并一次。获得 2048 后可以继续。') }}</p>
    <el-alert
      :title="t('个人娱乐记录，由客户端上报，不作为可信竞技成绩')"
      type="info"
      :closable="false"
    /><el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div class="toolbar">
      <span>{{ t('分数') }} {{ score }} · {{ t('步数') }} {{ moves }} · {{ seconds }}s</span
      ><el-button class="action-play"
        v-if="!session"
        :loading="busy"
        :disabled="!auth.can('games-twenty-forty-eight:play')"
        @click="start"
        ><AppIcon name="play" :size="16" />{{ t('开始游戏') }}</el-button
      ><el-button class="action-restart" v-else :loading="busy" @click="restart"><AppIcon name="restart" :size="16" />{{ t('重新开始') }}</el-button
      ><el-button class="action-nav" @click="router.push('/games/lobby')"><AppIcon name="back" :size="16" />{{ t('退出游戏') }}</el-button
      ><el-button class="action-save" v-if="error" @click="retry"><AppIcon name="check" :size="16" />{{ t('重试保存') }}</el-button
      ><el-button class="action-reset" v-if="error" @click="load"><AppIcon name="refresh" :size="16" />{{ t('重新加载存档') }}</el-button>
    </div>
    <div class="board" tabindex="0" :aria-label="t('点击棋盘后使用方向键')" @keydown="key">
      <div
        v-for="(cell, index) in board.cells"
        :key="index"
        class="tile"
        :style="{
          background: cell
            ? 'hsl(' +
              Math.max(15, 45 - Math.log2(cell) * 2) +
              ',75%,' +
              Math.max(40, 92 - Math.log2(cell) * 4) +
              '%)'
            : 'var(--el-fill-color)',
          color: cell >= 16 ? 'white' : 'var(--el-text-color-primary)',
        }"
      >
        {{ cell || '' }}
      </div>
      <p v-if="!session">{{ t('点击开始游戏') }}</p>
    </div>
    <p>{{ t('点击棋盘后使用方向键') }}</p>
    <div class="directions">
      <el-button
        v-for="(label, direction) in { left: '←', up: '↑', down: '↓', right: '→' }"
        :key="direction"
        :disabled="busy || finished"
        @click="move(direction)"
        ><AppIcon name="arrow" :size="16" />{{ label }}</el-button
      >
    </div>
    <el-alert
      v-if="finished"
      :title="t(won ? '胜利' : '游戏结束')"
      type="success"
      :closable="false"
    />
    <el-dialog
      v-model="victory"
      :title="t('胜利')"
      :close-on-click-modal="false"
      :show-close="false"
      width="360px"
      ><p>{{ t('已获得 2048，可以继续挑战。') }}</p>
      <template #footer
        ><el-button :loading="busy" @click="continueGame"><AppIcon name="arrow" :size="16" />{{ t('继续游戏') }}</el-button
        ><el-button class="action-save"
          :loading="busy"
          @click="
            async () => {
              if (await save(board, score, moves, 'won')) victory = false
            }
          "
          ><AppIcon name="check" :size="16" />{{ t('结束并保存成绩') }}</el-button
        ></template
      ></el-dialog
    >
  </section>
</template>
<style scoped>
.game {
  padding: 20px;
  max-width: 900px;
  margin: auto;
}
.toolbar,
.directions {
  display: flex;
  gap: 12px;
  align-items: center;
  flex-wrap: wrap;
  margin: 16px 0;
}
.board {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 10px;
  padding: 10px;
  background: var(--el-border-color);
  border-radius: 12px;
  max-width: 480px;
  min-height: 200px;
  outline-color: var(--el-color-primary);
}
.tile {
  aspect-ratio: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 8px;
  font-size: clamp(20px, 4vw, 36px);
  font-weight: 700;
  overflow: hidden;
}
</style>
