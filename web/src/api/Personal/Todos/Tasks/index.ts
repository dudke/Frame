import { request } from "@/api/Common/client";
import type { TodoTask, TodoChild, TodoReminder, TodoList, Page } from "../Shared/types";
const base = "/personal/todos/tasks";
export const tasksApi = {
  lists: () => request<TodoList[]>(base + "/list-options"),
  list: (query: URLSearchParams) => request<Page<TodoTask>>(base + "?" + query),
  detail: (id: string) => request<{ task: TodoTask; children: TodoChild[] }>(base + "/" + id),
  save: (id: string, body: unknown) =>
    request<string>(base + (id ? "/" + id : ""), { method: id ? "PUT" : "POST", body }),
  action: (task: TodoTask, action: string, clientRequestId: string) =>
    request(base + "/" + task.id + "/action", {
      method: "POST",
      body: { version: task.version, action, clientRequestId },
    }),
  reminders: (page: number) =>
    request<Page<TodoReminder> & { unread: number }>(base + "/reminders?page=" + page),
  read: (id: string) => request(base + "/reminders/" + id + "/read", { method: "POST" }),
};
