import { request } from "@/api/Common/client";
import type { GameRecord } from "../Shared";
export const recordsApi = {
  list: (query: URLSearchParams) =>
    request<{ items: GameRecord[]; total: number }>("/games/records?" + query),
  remove: (row: GameRecord) =>
    request("/games/records/" + row.id + "/delete", {
      method: "POST",
      body: { clientRequestId: crypto.randomUUID(), version: row.version },
    }),
};
