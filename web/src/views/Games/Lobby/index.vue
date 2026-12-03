<script setup lang="ts">
import RefreshButton from '@/components/Common/Ui/RefreshButton.vue'
import { ref, onMounted, watch } from 'vue'
import { useRouter } from 'vue-router'
import { t } from '@/i18n'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import { personalOwners } from '@/api/Personal/Shared/personal-access'
import { lobbyApi } from '@/api/Games/Lobby'

import { useAuthStore } from '@/stores/auth'
import { useAccountWork } from '@/views/Personal/Shared/useAccountWork'
const { auth, busy, error, run } = useAccountWork(
    () =>
      String(personalOwners['games-records'].value) +
      ':' +
      useAuthStore().can('games-records:view-others'),
  ),
  router = useRouter(),
  best = ref(0),
  gomoku = ref(0),
  bestGomoku = ref<number | null>(null)
async function load() {
  await run(
    () => lobbyApi.get(),
    (data) => {
      best.value = data.best2048
      gomoku.value = data.gomokuFinished
      bestGomoku.value = data.bestGomokuMoves
    },
  )
}
function openGame(game: string) {
  if (auth.can('games-' + game + ':read')) void router.push('/games/' + game)
}
watch([personalOwners['games-records'], () => auth.can('games-records:view-others')], () => {
  best.value = 0
  gomoku.value = 0
  bestGomoku.value = null
  void load()
})
onMounted(load)
</script>
<template>
  <section class="lobby">
    <header class="lobby-header">
      <h2>{{ t('游戏大厅') }}</h2>
      <RefreshButton :loading="busy" @click="load" label="刷新" />
    </header>
    <el-alert v-if="error" :title="error" type="error" :closable="false" />
    <div class="cards">
      <el-card
        class="game-card"
        :class="{ unavailable: !auth.can('games-twenty-forty-eight:read') }"
        role="link"
        :tabindex="auth.can('games-twenty-forty-eight:read') ? 0 : -1"
        :aria-label="t('开始游戏') + ' · ' + t('2048')"
        :aria-disabled="!auth.can('games-twenty-forty-eight:read')"
        @click="openGame('twenty-forty-eight')"
        @keydown.enter.self.prevent="openGame('twenty-forty-eight')"
        @keydown.space.self.prevent="openGame('twenty-forty-eight')"
        ><div class="game-cover tiles" aria-hidden="true">
          <span>2</span><span>4</span><span>128</span><span>2048</span>
        </div>
        <h2>2048</h2>
        <p>
          {{ t('方向键移动，相同数字合并；每个方块一次移动最多合并一次。获得 2048 后可以继续。') }}
        </p>
        <p>{{ t('当前范围最佳') }}: {{ best }}</p> </el-card
      ><el-card
        class="game-card"
        :class="{ unavailable: !auth.can('games-gomoku:read') }"
        role="link"
        :tabindex="auth.can('games-gomoku:read') ? 0 : -1"
        :aria-label="t('开始游戏') + ' · ' + t('五子棋')"
        :aria-disabled="!auth.can('games-gomoku:read')"
        @click="openGame('gomoku')"
        @keydown.enter.self.prevent="openGame('gomoku')"
        @keydown.space.self.prevent="openGame('gomoku')"
        ><div class="game-cover board-art" aria-hidden="true">
          <i></i><i></i><i></i><i></i><i></i>
        </div>
        <h2>{{ t('五子棋') }}</h2>
        <p>
          {{ t('支持高、中、低三档人机、双人同屏和好友联机；黑棋先行，连续五子获胜。') }}
        </p>
        <p>{{ t('已完成胜负对局') }}: {{ gomoku }}</p>
        <p>{{ t('当前范围最佳（最少步数）') }}: {{ bestGomoku ?? '—' }}</p>
      </el-card>
    </div>
    <el-alert
      :title="t('个人娱乐记录，不用于竞技排名；本地对局由客户端上报，联机对局由服务器记录。')"
      type="info"
      :closable="false"
    />
    <PersonalViewer resource="games-records" />
  </section>
</template>
<style scoped>
.lobby-records-heading {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 16px;
  flex-wrap: wrap;
}
.lobby-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
}
.lobby-header h2 {
  margin: 0;
}

.game-card {
  cursor: pointer;
}
.game-card:focus-visible {
  outline: 3px solid var(--el-color-primary-light-5);
  outline-offset: 3px;
}
.game-card.unavailable {
  cursor: default;
}

.lobby {
  padding: 24px;
  max-width: 1400px;
  margin: auto;
}
.game-card {
  border-radius: 20px;
  overflow: hidden;
  transition:
    transform 0.2s,
    box-shadow 0.2s;
}
.game-card:hover {
  transform: translateY(-4px);
  box-shadow: 0 14px 40px #273d5c16;
}
.game-cover {
  height: 200px;
  border-radius: 14px;
  margin-bottom: 20px;
  display: flex;
  align-items: center;
  justify-content: center;
}
.tiles {
  background: linear-gradient(135deg, #fff1d3, #efd7ad);
  gap: 12px;
}
.tiles span {
  display: grid;
  place-items: center;
  width: 65px;
  height: 65px;
  border-radius: 12px;
  background: #fff8ec;
  color: #806c56;
  font-weight: 800;
  font-size: 28px;
  box-shadow: 0 8px 20px #c98a3533;
  transform: rotate(-8deg);
}
.tiles span:last-child {
  background: #efb348;
  color: white;
  transform: rotate(8deg);
  font-size: 24px;
}
.board-art {
  background-color: #e6c28c;
  background-image:
    linear-gradient(#a67c4544 1px, transparent 1px),
    linear-gradient(90deg, #a67c4544 1px, transparent 1px);
  background-size: 32px 32px;
  gap: 4px;
}
.board-art i {
  height: 28px;
  width: 28px;
  border-radius: 50%;
  background: radial-gradient(circle at 30% 25%, #666, #111);
  box-shadow: 2px 4px 5px #0003;
}
.board-art i:nth-child(even) {
  background: radial-gradient(circle at 30% 25%, #fff, #ddd);
  transform: translateY(32px);
}
.game-card p {
  line-height: 1.8;
  color: var(--el-text-color-secondary);
}

.cards {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
  gap: 20px;
  margin: 20px 0;
}
</style>
