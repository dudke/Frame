import { request } from "@/api/Common/client";
import type { TodoAttachment, TodoTask, TodoChild, TodoReminder, TodoList, Page } from "../Shared/types";
const base = "/personal/todos/tasks";
export const tasksApi = {
  lists: () => request<TodoList[]>(base + "/list-options"),
  list: (query: URLSearchParams, signal?: AbortSignal) => request<Page<TodoTask>>(base + "?" + query, { signal }),
  detail: (id: string) => request<{ task: TodoTask; children: TodoChild[]; attachments: TodoAttachment[] }>(base + "/" + id),
  save: (id: string, body: unknown) =>
    request<string>(base + (id ? "/" + id : ""), { method: id ? "PUT" : "POST", body }),
  saveWithFiles: (body: FormData) => request<string>(base + "/capture", { method: "POST", body }),
  attachmentPath: (id: string, file: string) => base + "/" + id + "/attachments/" + file,
  action: (task: Pick<TodoTask, "id" | "version">, action: string, clientRequestId: string) =>
    request(base + "/" + task.id + "/action", {
      method: "POST",
      body: { version: task.version, action, clientRequestId },
    }),
  reminders: (page: number) =>
    request<Page<TodoReminder> & { unread: number }>(base + "/reminders?page=" + page),
  read: (id: string) => request(base + "/reminders/" + id + "/read", { method: "POST" }),
};
