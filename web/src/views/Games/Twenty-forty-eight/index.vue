<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import { ref, computed, watch, onBeforeUnmount } from 'vue'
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
  syncing,
  unsaved,
  error,
  finished,
  start,
  save,
  restart,
  retry,
  load,
} = useGameSession('twenty-forty-eight', initial2048)
const won = computed(() => board.value.cells.some((value) => value >= 2048))
const victory = computed(() => won.value && !board.value.continued && !finished.value)
const resultVisible = ref(false)
const playable = computed(
  () =>
    !!session.value &&
    !finished.value &&
    !busy.value &&
    !error.value &&
    !victory.value &&
    auth.can('games-twenty-forty-eight:play'),
)
type Tile = { id: number; index: number; value: number; fresh?: boolean; merged?: boolean }
const visualTiles = ref<Tile[]>([])
let tileId = 0,
  animating = false,
  queued: Direction | undefined,
  animationTimer: ReturnType<typeof setTimeout> | undefined
let touch: { x: number; y: number } | undefined
function render() {
  visualTiles.value = board.value.cells.flatMap((value, index) =>
    value ? [{ id: ++tileId, index, value }] : [],
  )
}
function settle() {
  clearTimeout(animationTimer)
  animating = false
  queued = undefined
  render()
}
watch(
  board,
  () => {
    if (!animating) render()
  },
  { flush: 'sync' },
)
watch(busy, (value) => {
  if (value) settle()
})
watch(finished, (value) => {
  resultVisible.value = value
})
function move(direction: Direction) {
  if (!playable.value) return
  if (animating) {
    queued = direction
    return
  }
  const next = slide(board.value.cells, direction)
  if (!next.changed) return
  const cells = spawn(next.cells),
    outcome = !canMove(cells) ? (cells.some((x) => x >= 2048) ? 'won' : 'lost') : undefined
  const moving = next.motions.map(({ from, to }) => ({
    ...visualTiles.value.find((tile) => tile.index === from)!,
    index: to,
  }))
  animating = true
  visualTiles.value = moving
  save({ ...board.value, cells }, score.value + next.score, moves.value + 1, outcome)
  animationTimer = setTimeout(() => {
    animating = false
    visualTiles.value = cells.flatMap((value, index) => {
      if (!value) return []
      const existing = moving.find((tile) => tile.index === index)
      return [
        {
          id: existing?.id || ++tileId,
          index,
          value,
          fresh: !existing,
          merged: moving.filter((tile) => tile.index === index).length > 1,
        },
      ]
    })
    const direction = queued
    queued = undefined
    if (direction && !document.hidden) move(direction)
  }, 110)
}
function key(event: KeyboardEvent) {
  if (
    !(event.target instanceof HTMLElement) ||
    event.target.closest('input,textarea,select,[contenteditable=true]') ||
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
    move(direction)
  }
}
function touchStart(event: TouchEvent) {
  const point = event.touches.length === 1 ? event.touches[0] : undefined
  touch = point ? { x: point.clientX, y: point.clientY } : undefined
}
function touchEnd(event: TouchEvent) {
  const origin = touch,
    point = event.changedTouches[0]
  touch = undefined
  if (!origin || !point) return
  const dx = point.clientX - origin.x,
    dy = point.clientY - origin.y
  if (Math.max(Math.abs(dx), Math.abs(dy)) > 18)
    move(Math.abs(dx) > Math.abs(dy) ? (dx > 0 ? 'right' : 'left') : dy > 0 ? 'down' : 'up')
}
function continueGame() {
  save({ ...board.value, continued: true })
}
function finish() {
  save(board.value, score.value, moves.value, 'won')
}
function tileStyle(tile: Tile) {
  return {
    left: `${(tile.index % 4) * 25}%`,
    top: `${Math.floor(tile.index / 4) * 25}%`,
    background: `hsl(${Math.max(15, 45 - Math.log2(tile.value) * 2)},75%,${Math.max(40, 92 - Math.log2(tile.value) * 4)}%)`,
    color: tile.value >= 16 ? 'white' : 'var(--el-text-color-primary)',
  }
}
onBeforeUnmount(() => clearTimeout(animationTimer))
</script>
<template>
  <section class="game">
    <el-button
      v-if="auth.can('games-records:read')"
      class="action-history"
      @click="router.push({ path: '/games/records', query: { game: 'twenty-forty-eight' } })"
      ><AppIcon name="logs" :size="16" />{{ t('历史记录') }}</el-button
    >
    <h2>2048</h2>
    <p>
      {{
        t('方向键或滑动移动，相同数字合并；每个方块一次移动最多合并一次。获得 2048 后可以继续。')
      }}
    </p>
    <el-alert
      :title="t('个人娱乐记录，由客户端上报，不作为可信竞技成绩')"
      type="info"
      :closable="false"
    />
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div class="toolbar">
      <span
        >{{ t('分数') }} {{ score }} · {{ t('最大数字') }} {{ Math.max(0, ...board.cells) }} ·
        {{ t('步数') }} {{ moves }} · {{ seconds }}s</span
      >
      <el-button
        v-if="!session"
        class="action-play"
        :loading="busy"
        :disabled="!auth.can('games-twenty-forty-eight:play')"
        @click="start"
        ><AppIcon name="play" :size="16" />{{ t('开始游戏') }}</el-button
      >
      <el-button
        v-else
        class="action-restart"
        :loading="busy"
        :disabled="!auth.can('games-twenty-forty-eight:play')"
        @click="restart"
        ><AppIcon name="restart" :size="16" />{{ t('重新开始') }}</el-button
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
    <div
      class="board"
      tabindex="0"
      :aria-label="t('点击棋盘后使用方向键，也可滑动棋盘')"
      @keydown="key"
      @touchstart="touchStart"
      @touchend="touchEnd"
      @touchcancel="touch = undefined"
      @touchmove.prevent
    >
      <div v-for="index in 16" :key="index" class="slot" />
      <div class="tile-layer">
        <div
          v-for="tile in visualTiles"
          :key="tile.id"
          class="tile"
          :class="{ fresh: tile.fresh, merged: tile.merged }"
          :style="tileStyle(tile)"
        >
          {{ tile.value }}
        </div>
      </div>
    </div>
    <p v-if="!session">{{ t('点击开始游戏') }}</p>
    <div class="directions">
      <el-button
        v-for="(label, direction) in { left: '←', up: '↑', down: '↓', right: '→' }"
        :key="direction"
        type="primary"
        plain
        :disabled="!playable"
        :aria-label="t({ left: '向左', right: '向右', up: '向上', down: '向下' }[direction])"
        @click="move(direction)"
        ><AppIcon name="arrow" :size="16" />{{ label }}</el-button
      >
    </div>
    <el-dialog
      :model-value="victory"
      :title="t('达到 2048！')"
      :close-on-click-modal="false"
      :close-on-press-escape="false"
      :show-close="false"
      width="min(400px,92vw)"
    >
      <p>{{ t('已获得 2048，可以继续挑战。') }}</p>
      <el-alert v-if="error" :title="error" type="error" :closable="false" />
      <template #footer
        ><el-button v-if="error" type="warning" :loading="syncing" @click="retry"
          ><AppIcon name="restart" :size="16" />{{ t('重试保存') }}</el-button
        ><el-button type="primary" :disabled="busy || !!error" @click="continueGame"
          ><AppIcon name="play" :size="16" />{{ t('继续游戏') }}</el-button
        ><el-button type="success" :disabled="busy || !!error" @click="finish"
          ><AppIcon name="check" :size="16" />{{ t('结束并保存成绩') }}</el-button
        ></template
      >
    </el-dialog>
    <el-dialog
      v-model="resultVisible"
      :title="t(won ? '挑战成功' : '本局结束')"
      width="min(400px,92vw)"
      :close-on-click-modal="false"
      ><p>{{ t('分数') }} {{ score }} · {{ t('步数') }} {{ moves }} · {{ seconds }}s</p>
      <p>
        {{
          t(error ? '成绩尚未同步，请关闭弹窗后重试保存' : unsaved ? '成绩正在同步' : '成绩已保存')
        }}
      </p>
      <template #footer
        ><el-button type="primary" @click="resultVisible = false"
          ><AppIcon name="check" :size="16" />{{ t('知道了') }}</el-button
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
  position: relative;
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 10px;
  padding: 10px;
  box-sizing: border-box;
  background: var(--el-border-color);
  border-radius: 12px;
  max-width: 480px;
  aspect-ratio: 1;
  outline-color: var(--el-color-primary);
  touch-action: none;
}
.slot {
  background: var(--el-fill-color);
  border-radius: 8px;
}
.tile-layer {
  position: absolute;
  inset: 5px;
  pointer-events: none;
}
.tile {
  position: absolute;
  width: calc(25% - 10px);
  height: calc(25% - 10px);
  margin: 5px;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 8px;
  font-size: clamp(18px, 4vw, 36px);
  font-weight: 700;
  overflow: hidden;
  transition:
    left 110ms ease,
    top 110ms ease;
}
.fresh {
  animation: appear 140ms ease;
}
.merged {
  animation: merge 160ms ease;
}
@keyframes appear {
  from {
    opacity: 0;
    transform: scale(0.6);
  }
  to {
    opacity: 1;
    transform: scale(1);
  }
}
@keyframes merge {
  50% {
    transform: scale(1.12);
  }
}
</style>
