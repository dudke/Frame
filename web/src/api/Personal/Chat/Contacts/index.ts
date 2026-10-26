import { request } from "@/api/Common/client";
import type { ChatUser, ContactsPage } from "../Shared/types";
const base = "/personal/chat/contacts";
export const contactsApi = {
  list: (page: number) => request<ContactsPage>(base + "?page=" + page),
  find: (name: string) => request<ChatUser[]>(base + "/find?name=" + encodeURIComponent(name)),
  act: (action: string, targetUserId: string, version = 0) =>
    request(base + "/" + action, {
      method: "POST",
      body: { targetUserId, version, clientRequestId: crypto.randomUUID() },
    }),
  handle: (id: string, version: number, accept: boolean) =>
    request(base + "/" + id + "/handle", {
      method: "POST",
      body: { version, accept, clientRequestId: crypto.randomUUID() },
    }),
};
