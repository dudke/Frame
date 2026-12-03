import { request } from '@/api/Common/client'
export type GameKind = 'twenty-forty-eight' | 'gomoku'
export interface GameBoard {
  game: GameKind
  rulesVersion: 1
  cells: number[]
  continued?: boolean
  steps?: { index: number; seconds: number }[] | null
  thinkSeconds?: number
  turnDeadline?: number
  timeoutWinner?: number
  opponent?: 'ai' | 'local'
  difficulty?: 'low' | 'medium' | 'high'
  online?: boolean
  myColor?: number
}
export interface GameSession {
  id: string
  game: GameKind
  rulesVersion: number
  board: string
  score: number
  moves: number
  durationSeconds: number
  version: number
  startedAt: string
  endedAt: string | null
}
export interface GameRecord {
  ownerUserId: string
  ownerName: string
  id: string
  sessionId: string
  game: GameKind
  result: string
  score: number
  moves: number
  durationSeconds: number
  startedAt: string
  endedAt: string
  version: number
  clientReported: boolean
}
export const sessionsApi = {
  active: (game: GameKind) => request<GameSession | null>('/games/sessions/' + game),
  start: (game: GameKind, board: GameBoard, clientRequestId: string) =>
    request<GameSession>('/games/sessions', {
      method: 'POST',
      body: { game, board: JSON.stringify(board), rulesVersion: 1, clientRequestId },
    }),
  save: (id: string, body: unknown, finish = false) =>
    request<GameSession>('/games/sessions/' + id + (finish ? '/finish' : ''), {
      method: finish ? 'POST' : 'PUT',
      body,
    }),
}
export const gameName = (game: string) => (game === 'gomoku' ? '五子棋' : '2048')
export const gameResult = (result: string) =>
  ({
    won: '胜利',
    lost: '游戏结束',
    black: '黑棋获胜',
    white: '白棋获胜',
    draw: '和棋',
    abandoned: '已结束游玩',
  })[result] || result
