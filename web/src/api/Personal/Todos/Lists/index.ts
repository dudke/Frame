import { request } from "@/api/Common/client";
import type { TodoList } from "../Shared/types";
const base = "/personal/todos/lists";
export const listsApi = {
  list: () => request<TodoList[]>(base),
  save: (id: string, body: unknown) =>
    request(base + (id ? "/" + id : ""), { method: id ? "PUT" : "POST", body }),
  remove: (id: string, body: unknown) =>
    request(base + "/" + id + "/delete", { method: "POST", body }),
};
