import { createUuid } from '@/api/Common/uuid'
import { computed, ref, onMounted, onBeforeUnmount, watch } from 'vue'
import { onBeforeRouteLeave } from 'vue-router'
import { ElMessageBox } from 'element-plus'
import { t } from '@/i18n'
import { useAuthStore } from '@/stores/auth'
import { sessionsApi, type GameKind, type GameBoard, type GameSession } from '@/api/Games/Shared'

type Snapshot = {
  board: string
  score: number
  moves: number
  durationSeconds: number
  result: string | null
}
type Command = {
  id: string
  body: Snapshot & { clientRequestId: string; version: number }
  finish: boolean
}
type Recovery = {
  session: GameSession
  snapshot: Snapshot
  pending?: Command
  latest?: Snapshot
  finished: boolean
}
// 意外卸载时保留本次浏览器进程内的未同步进度，重新进入后复用原命令重试。
const recovering = new Map<string, Recovery>()
// 与小程序一致：一个不可变在途命令 + 一个可合并的最新快照，旧响应不覆盖新棋盘。
export function useGameSession(
  game: GameKind,
  initial: () => number[],
  settings: () => Partial<GameBoard> = () => ({}),
) {
  const auth = useAuthStore(),
    actor = String(auth.profile?.user.id || '')
  const recoveryKey = actor + ':' + game
  const session = ref<GameSession>(),
    board = ref<GameBoard>({ game, rulesVersion: 1, cells: [] })
  const score = ref(0),
    moves = ref(0),
    seconds = ref(0),
    busy = ref(false),
    syncing = ref(false)
  const error = ref(''),
    finished = ref(false),
    unsaved = ref(false),
    result = ref('')
  const enabled = ref(true)
  const canPlay = computed(() => auth.can('games-' + game + ':play'))
  let disposed = false,
    pending: Command | undefined,
    latest: Snapshot | undefined
  let sending: Promise<boolean> | undefined,
    startKey = createUuid(),
    startingBoard: GameBoard | undefined
  let timer: ReturnType<typeof setInterval> | undefined,
    saveTimer: ReturnType<typeof setTimeout> | undefined
  let lastTick = Date.now(),
    lastTimeSave = 0
  const valid = () => !disposed && String(auth.profile?.user.id || '') === actor
  function assign(row: GameSession) {
    session.value = row
    board.value = JSON.parse(row.board) as GameBoard
    score.value = row.score
    moves.value = row.moves
    seconds.value = row.durationSeconds
    finished.value = !!row.endedAt
    result.value = ''
    lastTimeSave = row.durationSeconds
  }
  async function load() {
    if (!valid() || busy.value || syncing.value || !canPlay.value) return
    if (unsaved.value) {
      try {
        await ElMessageBox.confirm(t('仍有未同步的进度，确定放弃并读取云端存档？'), t('提示'))
      } catch {
        return
      }
    }
    if (!valid() || syncing.value || busy.value) return
    busy.value = true
    error.value = ''
    pending = undefined
    latest = undefined
    clearTimeout(saveTimer)
    saveTimer = undefined
    unsaved.value = false
    try {
      const recovery = recovering.get(recoveryKey)
      if (recovery) {
        session.value = recovery.session
        board.value = JSON.parse(recovery.snapshot.board) as GameBoard
        score.value = recovery.snapshot.score
        moves.value = recovery.snapshot.moves
        seconds.value = recovery.snapshot.durationSeconds
        finished.value = recovery.finished
        result.value = recovery.snapshot.result || ''
        pending = recovery.pending
        latest = recovery.latest
        unsaved.value = true
        error.value = t('上次的进度尚未同步，请重试')
        recovering.delete(recoveryKey)
        return
      }
      const row = await sessionsApi.active(game)
      if (!valid()) return
      startingBoard = undefined
      startKey = createUuid()
      if (row) assign(row)
      else {
        session.value = undefined
        board.value = { game, rulesVersion: 1, cells: [] }
        score.value = moves.value = seconds.value = 0
        finished.value = false
        result.value = ''
      }
    } catch (cause) {
      if (valid()) error.value = String(cause)
    } finally {
      busy.value = false
    }
  }
  function flush(): Promise<boolean> {
    clearTimeout(saveTimer)
    saveTimer = undefined
    if (sending) return sending
    if (!valid() || !canPlay.value) return Promise.resolve(false)
    if (!pending && !latest) return Promise.resolve(true)
    syncing.value = true
    sending = (async () => {
      try {
        while ((pending || latest) && valid() && canPlay.value) {
          if (!pending) {
            if (!session.value || !latest) return false
            const snapshot = latest
            latest = undefined
            pending = {
              id: session.value.id,
              body: { ...snapshot, clientRequestId: createUuid(), version: session.value.version },
              finish: !!snapshot.result,
            }
          }
          const command = pending
          const row = await sessionsApi.save(command.id, command.body, command.finish)
          if (!valid()) return false
          session.value = row
          pending = undefined
          if (command.finish) {
            finished.value = true
            result.value = command.body.result || ''
          }
        }
        if (pending || latest || !valid()) return false
        error.value = ''
        unsaved.value = false
        return true
      } catch (cause) {
        clearTimeout(saveTimer)
        saveTimer = undefined
        if (valid()) error.value = cause instanceof Error ? cause.message : String(cause)
        return false
      } finally {
        syncing.value = false
        sending = undefined
      }
    })()
    return sending
  }
  function queueSave(nextResult?: string) {
    if (!session.value || !valid() || !canPlay.value) return
    latest = {
      board: JSON.stringify(board.value),
      score: score.value,
      moves: moves.value,
      durationSeconds: seconds.value,
      result: nextResult || latest?.result || null,
    }
    unsaved.value = true
    if (!saveTimer && !error.value)
      saveTimer = setTimeout(
        () => {
          saveTimer = undefined
          void flush()
        },
        nextResult ? 0 : 320,
      )
  }
  // 返回值表示已接收本地走棋；是否保存成功由 syncing / unsaved / error 单独展示。
  function save(
    next = board.value,
    nextScore = score.value,
    nextMoves = moves.value,
    nextResult?: string,
  ) {
    if (!session.value || finished.value || busy.value || error.value || !valid() || !canPlay.value)
      return false
    board.value = next
    score.value = nextScore
    moves.value = nextMoves
    finished.value = !!nextResult
    result.value = nextResult || ''
    queueSave(nextResult)
    return true
  }
  async function begin(overrides: Partial<GameBoard> = {}) {
    if (!valid() || busy.value || !canPlay.value) return
    busy.value = true
    try {
      if (!(await flush())) return
      if (session.value && !finished.value) {
        try {
          await ElMessageBox.confirm(t('结束当前对局并重新开始？'), t('提示'))
        } catch {
          return
        }
        if (!valid()) return
        queueSave('abandoned')
        if (!(await flush())) return
        finished.value = true
        result.value = 'abandoned'
      }
      startingBoard ??= {
        game,
        rulesVersion: 1,
        cells: initial(),
        ...(game === 'gomoku' ? { steps: [] } : {}),
        ...settings(),
        ...overrides,
      }
      const row = await sessionsApi.start(game, startingBoard, startKey)
      if (!valid()) return
      assign(row)
      error.value = ''
      startKey = createUuid()
      startingBoard = undefined
    } catch (cause) {
      if (valid()) error.value = String(cause)
    } finally {
      busy.value = false
      lastTick = Date.now()
    }
  }
  const start = () => begin()
  const restart = () => begin()
  async function retry() {
    if (!pending && !latest) {
      if (startingBoard) await begin()
      else await load()
      return !error.value
    }
    return flush()
  }
  async function leave() {
    if (busy.value) return false
    if (!session.value || (finished.value && !unsaved.value)) return true
    busy.value = true
    try {
      await ElMessageBox.confirm(t('退出游戏？当前对局将保留，之后可以继续。'), t('提示'))
      if (!finished.value && !error.value) queueSave()
      return await flush()
    } catch {
      return false
    } finally {
      busy.value = false
    }
  }
  onBeforeRouteLeave(leave)
  function beforeUnload(event: BeforeUnloadEvent) {
    if (unsaved.value || busy.value) {
      event.preventDefault()
      event.returnValue = ''
    }
  }
  function visibility() {
    lastTick = Date.now()
    if (document.hidden && session.value && !finished.value && !error.value) {
      queueSave()
      void flush()
    }
  }
  const stop = watch(
    () => auth.profile?.user.id,
    () => {
      if (!valid()) {
        recovering.delete(recoveryKey)
        pending = latest = undefined
        session.value = undefined
        board.value = { game, rulesVersion: 1, cells: [] }
        clearInterval(timer)
        clearTimeout(saveTimer)
      }
    },
  )
  watch(enabled, (value) => {
    lastTick = Date.now()
    if (!value && valid() && session.value) {
      if (!finished.value && !error.value && !busy.value) queueSave()
      void flush()
    }
  })
  onMounted(() => {
    void load()
    window.addEventListener('beforeunload', beforeUnload)
    document.addEventListener('visibilitychange', visibility)
    timer = setInterval(() => {
      const now = Date.now(),
        elapsed = Math.floor((now - lastTick) / 1000)
      if (!elapsed) return
      lastTick += elapsed * 1000
      if (
        !valid() ||
        !enabled.value ||
        !session.value ||
        finished.value ||
        document.hidden ||
        busy.value ||
        error.value
      )
        return
      seconds.value += elapsed
      if (seconds.value >= lastTimeSave + 15) {
        lastTimeSave = seconds.value
        queueSave()
      }
    }, 1000)
  })
  onBeforeUnmount(() => {
    if (String(auth.profile?.user.id || '') === actor && session.value && (pending || latest)) {
      recovering.set(recoveryKey, {
        session: session.value,
        pending,
        latest,
        finished: finished.value,
        snapshot: {
          board: JSON.stringify(board.value),
          score: score.value,
          moves: moves.value,
          durationSeconds: seconds.value,
          result: result.value || null,
        },
      })
    }
    disposed = true
    clearInterval(timer)
    clearTimeout(saveTimer)
    stop()
    window.removeEventListener('beforeunload', beforeUnload)
    document.removeEventListener('visibilitychange', visibility)
  })
  return {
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
    result,
    enabled,
    load,
    start,
    save,
    restart,
    begin,
    retry,
  }
}
