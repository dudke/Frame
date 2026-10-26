import { request } from "@/api/Common/client";
import type { TodoHistory, TodoChild, Page } from "../Shared/types";
export const historyApi = {
  list: (page: number) => request<Page<TodoHistory>>("/personal/todos/history?page=" + page),
  detail: (id: string) =>
    request<{ history: TodoHistory; children: TodoChild[] }>("/personal/todos/history/" + id),
};
