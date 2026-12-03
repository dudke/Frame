<script setup lang="ts">
import { h, ref } from 'vue'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import { personalOwnerHeaders, personalOwners } from '@/api/Personal/Shared/personal-access'
import GomokuReplay from '@/views/Games/Gomoku/Shared/GomokuReplay.vue'
import type { GameBoard } from '@/api/Games/Shared'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

import { useRoute } from 'vue-router'
import { watch } from 'vue'
import { request } from '@/api/Common/client'
import type { Page } from '@/api/Common/admin'
import { recordsApi, type GameReplay } from '@/api/Games/Records'
import { gameName, gameResult, type GameRecord } from '@/api/Games/Shared'
import { useAuthStore } from '@/stores/auth'
const auth = useAuthStore(),
  route = useRoute()
const gameFilter = () =>
  ['gomoku', 'twenty-forty-eight'].includes(String(route.query.game))
    ? [{ field: 'game', operator: 'eq', values: [String(route.query.game)] }]
    : []
const module: Module = {
  resource: 'games-records',
  title: '游戏记录',
  description: '',
  group: '小游戏',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'game' }, { key: 'result' }, { key: 'startedAt' }, { key: 'endedAt' }],
  columns: [
    { key: 'ownerName', label: '所属人', width: 160 },
    { key: 'game', label: '游戏', width: 150 },
    { key: 'result', label: '结果', width: 120 },
    { key: 'clientReported', label: '模式', width: 120 },
    { key: 'score', label: '分数', width: 110 },
    { key: 'moves', label: '步数', width: 100 },
    { key: 'durationSeconds', label: '用时（秒）', width: 130 },
    { key: 'startedAt', label: '开始时间', format: 'date', width: 190 },
    { key: 'endedAt', label: '结束时间', format: 'date', width: 190 },
  ],
}
const replay = ref<Omit<GameReplay, 'board'> & { board: GameBoard }>(),
  replayVisible = ref(false),
  online = ref('')
async function openReplay(id: string) {
  await state.run('replay', async () => {
    const scope = personalOwners['games-records'].value,
      actor = auth.profile?.user.id,
      allowed = auth.can('games-records:view-others')
    const data = await recordsApi.replay(id)
    if (
      scope !== personalOwners['games-records'].value ||
      actor !== auth.profile?.user.id ||
      allowed !== auth.can('games-records:view-others')
    )
      return
    replay.value = { ...data, board: JSON.parse(data.board) as GameBoard }
    replayVisible.value = true
  })
}
const requests = accountRequests('/games/records', '/games/records', () =>
  personalOwnerHeaders('games-records'),
)
const state = useResourceList(module, {
  organizationScope: false,
  maxPageSize: 100,
  initialFilters: gameFilter,
  requests: {
    ...requests,
    page: async (query, signal) => {
      const params = new URLSearchParams({
        page: String(query.page),
        pageSize: String(query.pageSize),
      })
      if (query.filters?.length) params.set('filters', JSON.stringify(query.filters))
      if (online.value) params.set('online', online.value)
      const data = await request<Page>('/games/records?' + params, {
        signal,
        headers: personalOwnerHeaders('games-records'),
      })
      return { ...data, page: query.page, pageSize: query.pageSize }
    },
    get: async (id) => state.rows.value.find((x) => x.id === id)!,
    fields: async () =>
      (await requests.fields()).map((f) => ({
        ...f,
        choices:
          f.key === 'game'
            ? ['twenty-forty-eight', 'gomoku'].map((value) => ({
                value,
                label: t(gameName(value)),
              }))
            : f.key === 'result'
              ? ['won', 'lost', 'black', 'white', 'draw', 'abandoned'].map((value) => ({
                  value,
                  label: t(gameResult(value)),
                }))
              : f.choices,
      })),
  },
  format: (value, col) =>
    col.key === 'clientReported'
      ? t(value ? '非联机' : '好友联机')
      : col.key === 'game'
        ? t(gameName(String(value)))
        : col.key === 'result'
          ? t(gameResult(String(value)))
          : undefined,
  actionWidth: 180,
  actions: (row) => [
    h(ElButton, { link: true, type: 'primary', onClick: () => openReplay(row.id) }, () => [
      h(AppIcon, { name: 'search', size: 15 }),
      t('查看详情'),
    ]),
    ...(auth.can('games-records:delete') &&
    String(row.ownerUserId) === String(auth.profile?.user.id)
      ? [
          h(
            ElButton,
            {
              link: true,
              type: 'danger',
              onClick: async () => {
                const { ElMessageBox } = await import('element-plus')
                try {
                  await ElMessageBox.confirm(t('确认删除此记录？'), t('提示'))
                } catch {
                  return
                }
                await state.run('delete', async () => {
                  await recordsApi.remove(row as unknown as GameRecord)
                  await state.load()
                })
              },
            },
            () => [h(AppIcon, { name: 'delete', size: 15 }), t('删除')],
          ),
        ]
      : []),
  ],
})
watch(online, () => {
  state.page.value = 1
  void state.load()
})
watch([personalOwners['games-records'], () => auth.can('games-records:view-others')], () => {
  state.rows.value = []
  replayVisible.value = false
  replay.value = undefined
  void state.search(gameFilter())
})
watch(
  () => route.query.game,
  () => state.search(gameFilter()),
)
</script>
<template>
  <ResourceList :state="state"
    ><template #query-conditions
      ><PersonalViewer resource="games-records" /><el-select
        v-model="online"
        :aria-label="t('联机模式')"
        style="width: 140px"
        ><el-option value="" :label="t('全部模式')" /><el-option
          value="true"
          :label="t('联机')" /><el-option
          value="false"
          :label="t('非联机')" /></el-select></template
  ></ResourceList>
  <el-dialog
    v-model="replayVisible"
    :title="t('游戏记录详情')"
    width="min(900px,96vw)"
    destroy-on-close
  >
    <template v-if="replay">
      <p>
        {{ t(gameName(replay.game)) }} · {{ t(gameResult(replay.result)) }} · {{ t('分数') }}
        {{ replay.score }} · {{ t('步数') }} {{ replay.moves }} · {{ replay.durationSeconds }}s
      </p>
      <p>
        {{ t('开始时间') }} {{ new Date(replay.startedAt).toLocaleString() }} · {{ t('结束时间') }}
        {{ new Date(replay.endedAt).toLocaleString() }}
      </p>
      <GomokuReplay
        v-if="replay.game === 'gomoku'"
        :board="replay.board"
        :result="replay.result"
        :started-at="replay.startedAt"
        :moves="replay.moves"
      />
      <div v-else class="final-2048" :aria-label="t('2048 终盘')">
        <div
          v-for="(cell, index) in replay.board.cells"
          :key="index"
          :class="{ filled: cell }"
          :style="
            cell
              ? {
                  background: `hsl(${Math.max(15, 45 - Math.log2(cell) * 2)},75%,${Math.max(40, 92 - Math.log2(cell) * 4)}%)`,
                  color: cell >= 16 ? 'white' : '#554b40',
                }
              : {}
          "
        >
          {{ cell || '' }}
        </div>
      </div>
    </template>
  </el-dialog>
</template>
<style scoped>
.final-2048 {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 10px;
  max-width: 480px;
  background: var(--el-border-color);
  padding: 10px;
  border-radius: 12px;
  margin: 20px auto;
}
.final-2048 > div {
  aspect-ratio: 1;
  display: grid;
  place-items: center;
  background: var(--el-fill-color);
  border-radius: 8px;
  font-size: clamp(18px, 4vw, 36px);
  font-weight: 700;
}
</style>
