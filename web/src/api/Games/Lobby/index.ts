import { request } from '@/api/Common/client'
import type { GameRecord } from '../Shared'
import { personalOwnerHeaders } from '@/api/Personal/Shared/personal-access'
export const lobbyApi = {
  get: () =>
    request<{
      recent: GameRecord[]
      best2048: number
      gomokuFinished: number
      bestGomokuMoves: number | null
    }>('/games/lobby?includeRecent=false', { headers: personalOwnerHeaders('games-records') }),
}
