import { createUuid } from '@/api/Common/uuid'
import { ref, onMounted, onBeforeUnmount, watch } from "vue";
import { onBeforeRouteLeave } from "vue-router";
import { ElMessageBox } from "element-plus";
import { t } from "@/i18n";
import { useAuthStore } from "@/stores/auth";
import { sessionsApi, type GameKind, type GameBoard, type GameSession } from "@/api/Games/Shared";
// 平台存档按 owner + game + rulesVersion 隔离；内存状态不跨账号复用。
export function useGameSession(game: GameKind, initial: () => number[]) {
  const auth = useAuthStore(),
    actor = String(auth.profile?.user.id || ""),
    session = ref<GameSession>(),
    board = ref<GameBoard>({ game, rulesVersion: 1, cells: [] }),
    score = ref(0),
    moves = ref(0),
    seconds = ref(0),
    busy = ref(false),
    error = ref(""),
    finished = ref(false);
  let disposed = false,
    timer: ReturnType<typeof setInterval> | undefined,
    pending: { id: string; body: unknown; finish: boolean } | undefined,
    startKey = createUuid(),
    startingBoard: GameBoard | undefined;
  const valid = () => !disposed && String(auth.profile?.user.id || "") === actor;
  function assign(row: GameSession) {
    if (!valid()) return;
    session.value = row;
    board.value = JSON.parse(row.board) as GameBoard;
    score.value = row.score;
    moves.value = row.moves;
    seconds.value = Math.max(seconds.value, row.durationSeconds);
    finished.value = !!row.endedAt;
  }
  async function load() {
    if (busy.value) return;
    busy.value = true;
    error.value = "";
    try {
      const row = await sessionsApi.active(game);
      if (valid()) {
        pending = undefined;
        seconds.value = 0;
        if (row) assign(row);
        else {
          session.value = undefined;
          board.value = { game, rulesVersion: 1, cells: [] };
          finished.value = false;
        }
      }
    } catch (cause) {
      if (valid()) error.value = cause instanceof Error ? cause.message : String(cause);
    } finally {
      busy.value = false;
    }
  }
  async function start() {
    if (busy.value || pending) return;
    busy.value = true;
    error.value = "";
    startingBoard ??= { game, rulesVersion: 1, cells: initial(), ...(game === "gomoku" ? {steps: []} : {}) };
    try {
      const row = await sessionsApi.start(game, startingBoard, startKey);
      if (valid()) {
        seconds.value = 0;
        assign(row);
        startKey = createUuid();
        startingBoard = undefined;
      }
    } catch (cause) {
      if (valid()) error.value = cause instanceof Error ? cause.message : String(cause);
    } finally {
      busy.value = false;
    }
  }
  async function flush() {
    if (!pending || busy.value || !valid()) return false;
    busy.value = true;
    error.value = "";
    const command = pending;
    try {
      const row = await sessionsApi.save(command.id, command.body, command.finish);
      if (valid()) {
        assign(row);
        pending = undefined;
      }
      return true;
    } catch (cause) {
      if (valid()) error.value = cause instanceof Error ? cause.message : String(cause);
      return false;
    } finally {
      busy.value = false;
    }
  }
  async function save(
    next = board.value,
    nextScore = score.value,
    nextMoves = moves.value,
    result?: string,
  ) {
    if (!session.value || finished.value || busy.value || pending || !valid()) return false;
    pending = {
      id: session.value.id,
      body: {
        clientRequestId: createUuid(),
        version: session.value.version,
        board: JSON.stringify(next),
        score: nextScore,
        moves: nextMoves,
        durationSeconds: seconds.value,
        result: result || null,
      },
      finish: !!result,
    };
    return flush();
  }
  async function restart() {
    if (busy.value) return;
    if (session.value && !finished.value) {
      try {
        await ElMessageBox.confirm(t("结束当前对局并重新开始？"), t("提示"));
      } catch {
        return;
      }
      if (!(await save(board.value, score.value, moves.value, "abandoned"))) return;
    }
    session.value = undefined;
    seconds.value = 0;
    await start();
  }
  async function leave() {
    if (!session.value || finished.value) return true;
    try {
      await ElMessageBox.confirm(t("退出游戏？当前对局将保留，之后可以继续。"), t("提示"));
      if (pending) return await flush();
      return await save();
    } catch {
      return false;
    }
  }
  onBeforeRouteLeave(leave);
  function beforeUnload(event: BeforeUnloadEvent) {
    if (pending || busy.value) {
      event.preventDefault();
      event.returnValue = "";
    }
  }
  window.addEventListener("beforeunload", beforeUnload);
  const stop = watch(
    () => auth.profile?.user.id,
    (id) => {
      if ((id && String(id) !== actor) || !id) {
        pending = undefined;
        session.value = undefined;
        board.value = { game, rulesVersion: 1, cells: [] };
        clearInterval(timer);
      }
    },
  );
  onMounted(() => {
    void load();
    timer = setInterval(() => {
      if (
        session.value &&
        !finished.value &&
        document.visibilityState === "visible" &&
        !busy.value &&
        !pending
      ) {
        seconds.value++;
        if (seconds.value % 15 === 0 && !pending) void save();
      }
    }, 1000);
  });
  onBeforeUnmount(() => {
    disposed = true;
    pending = undefined;
    session.value = undefined;
    board.value.cells = [];
    clearInterval(timer);
    stop();
    window.removeEventListener("beforeunload", beforeUnload);
  });
  return {
    auth,
    session,
    board,
    score,
    moves,
    seconds,
    busy,
    error,
    finished,
    load,
    start,
    save,
    restart,
    retry: flush,
  };
}
