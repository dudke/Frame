import { createUuid } from '@/api/Common/uuid'
import { request } from "@/api/Common/client";
import type { ChatUser, ContactsPage } from "../Shared/types";
const base = "/personal/chat/contacts";
export interface PendingContactNotice {id:string;version:number;name:string;userName:string;createdAt:string}
export const contactsApi = {
  detail: (id: string) => request<ChatUser>(base + "/" + encodeURIComponent(id)),
  notifications:()=>request<{total:number;items:PendingContactNotice[]}>(base+'/notifications'),
  list: (page: number) => request<ContactsPage>(base + "?page=" + page),
  find: (name: string) => request<ChatUser[]>(base + "/find?name=" + encodeURIComponent(name)),
  remark: (id: string, version: number, remark: string, clientRequestId: string) =>
    request(base + "/" + id + "/remark", { method: "PUT", body: { version, remark, clientRequestId } }),
  act: (action: string, targetUserId: string, version = 0) =>
    request(base + "/" + action, {
      method: "POST",
      body: { targetUserId, version, clientRequestId: createUuid() },
    }),
  handle: (id: string, version: number, accept: boolean) =>
    request(base + "/" + id + "/handle", {
      method: "POST",
      body: { version, accept, clientRequestId: createUuid() },
    }),
};
