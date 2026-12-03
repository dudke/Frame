import { createUuid } from '@/api/Common/uuid'
import { request } from '@/api/Common/client'
import type { GameRecord, GameKind } from '../Shared'
import { personalOwnerHeaders } from '@/api/Personal/Shared/personal-access'
export interface GameReplay {
  board: string
  result: string
  startedAt: string
  endedAt: string
  game: GameKind
  score: number
  moves: number
  durationSeconds: number
}
export const recordsApi = {
  replay: (id: string) =>
    request<GameReplay>('/games/records/' + id + '/replay', {
      headers: personalOwnerHeaders('games-records'),
    }),
  list: (query: URLSearchParams) =>
    request<{ items: GameRecord[]; total: number }>('/games/records?' + query, {
      headers: personalOwnerHeaders('games-records'),
    }),
  remove: (row: GameRecord) =>
    request('/games/records/' + row.id + '/delete', {
      method: 'POST',
      body: { clientRequestId: createUuid(), version: row.version },
    }),
}
