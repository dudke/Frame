<script setup lang="ts">
import { h, ref } from 'vue'
import PersonalViewer from '@/views/Personal/Shared/PersonalViewer.vue'
import {personalOwnerHeaders,personalOwners} from '@/api/Personal/Shared/personal-access'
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
  title: '游戏记录',
  description: '',
  group: '小游戏',
  readonly: true,
  fields: [],
  queryFields: [{ key: 'game' }, { key: 'result' }, { key: 'endedAt' }],
  columns: [
    {key:'ownerName',label:'所属人',width:160},
    { key: 'game', label: '游戏', width: 150 },
    { key: 'result', label: '结果', width: 120 },
    { key: 'score', label: '分数', width: 110 },
    { key: 'moves', label: '步数', width: 100 },
    { key: 'durationSeconds', label: '用时（秒）', width: 130 },
    { key: 'startedAt', label: '开始时间', format: 'date', width: 190 },
    { key: 'endedAt', label: '结束时间', format: 'date', width: 190 },
  ],
}
const replay=ref<{board:GameBoard;result:string;startedAt:string}>(),replayVisible=ref(false)
async function openReplay(id:string){await state.run('replay',async()=>{const scope=personalOwners['games-records'].value, actor=auth.profile?.user.id, allowed=auth.can('games-records:view-others');const data=await recordsApi.replay(id);if(scope!==personalOwners['games-records'].value||actor!==auth.profile?.user.id||allowed!==auth.can('games-records:view-others'))return;replay.value={...data,board:JSON.parse(data.board) as GameBoard};replayVisible.value=true})}
const requests = accountRequests('/games/records','/games/records',()=>personalOwnerHeaders('games-records'))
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
  actionWidth: 180,
  actions: (row) => [
    ...(row.game==='gomoku'?[h(ElButton,{link:true,type:'primary',onClick:()=>openReplay(row.id)},()=>[h(AppIcon,{name:'play',size:15}),t('回放棋谱')])]:[]),
    ...(auth.can('games-records:delete') && String(row.ownerUserId)===String(auth.profile?.user.id)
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
            () => [h(AppIcon,{name:'delete',size:15}),t('删除')],
          ),
        ]
      : []),
  ],
})
watch([personalOwners['games-records'],()=>auth.can('games-records:view-others')],()=>{state.rows.value=[];replayVisible.value=false;replay.value=undefined;void state.search(gameFilter())})
watch(
  () => route.query.game,
  () => state.search(gameFilter()),
)
</script>
<template><ResourceList :state="state"><template #query-conditions><PersonalViewer resource="games-records" /></template></ResourceList><el-dialog v-model="replayVisible" :title="t('五子棋回放')" width="min(900px,96vw)" destroy-on-close><GomokuReplay v-if="replay" :board="replay.board" :result="replay.result" :started-at="replay.startedAt" /></el-dialog></template>
