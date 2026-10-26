<script setup lang="ts">
import { h, ref } from 'vue'
import { ElButton } from 'element-plus'
import { t } from '@/i18n'
import ResourceList from '@/components/Common/Resource/ResourceList.vue'
import { useResourceList } from '@/components/Common/Resource/useResourceList'
import type { Module } from '@/components/Common/Resource/resource'
import type { Row } from '@/api/Common/admin'
import { accountRequests } from '@/views/Personal/Shared/accountResource'

import { useRoute } from 'vue-router'
import { watch } from 'vue'
import { recordsApi } from '@/api/Games/Records'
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
  title: '我的记录',
  description: '',
  group: '小游戏',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'game' }, { key: 'result' }, { key: 'endedAt' }],
  columns: [
    { key: 'game', label: '游戏', width: 150 },
    { key: 'result', label: '结果', width: 120 },
    { key: 'score', label: '分数', width: 110 },
    { key: 'moves', label: '步数', width: 100 },
    { key: 'durationSeconds', label: '用时（秒）', width: 130 },
    { key: 'startedAt', label: '开始时间', format: 'date', width: 190 },
    { key: 'endedAt', label: '结束时间', format: 'date', width: 190 },
  ],
}
const requests = accountRequests('/games/records')
const state = useResourceList(module, {
  organizationScope: false,
  maxPageSize: 100,
  initialFilters: gameFilter,
  requests: {
    ...requests,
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
    col.key === 'game'
      ? t(gameName(String(value)))
      : col.key === 'result'
        ? t(gameResult(String(value)))
        : undefined,
  actionWidth: 70,
  actions: (row) =>
    auth.can('games-records:delete')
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
            () => t('删除'),
          ),
        ]
      : [],
})
watch(
  () => route.query.game,
  () => state.search(gameFilter()),
)
</script>
<template><ResourceList :state="state" /></template>
