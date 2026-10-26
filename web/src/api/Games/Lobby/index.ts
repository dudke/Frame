import { request } from "@/api/Common/client";
import type { GameRecord } from "../Shared";
export const lobbyApi = {
  get: () =>
    request<{
      recent: GameRecord[];
      best2048: number;
      gomokuFinished: number;
      bestGomokuMoves: number | null;
    }>("/games/lobby"),
};
