import { ref } from "vue";
import { HubConnectionBuilder, LogLevel, type HubConnection } from "@microsoft/signalr";
import { notificationAccessToken, notificationHubUrl } from "@/api/Common/client";
import { contactsApi, type PendingContactNotice } from '../Contacts';
import { useAuthStore } from '@/stores/auth';
import { messagesApi } from "../Messages";
export const chatUnread = ref(0),
  chatConnected = ref(false);
export const chatActor=ref("");
export const contactRequestTotal=ref(0),contactRequests=ref<PendingContactNotice[]>([]);
const listeners = new Set<() => void>();
let hub: HubConnection | undefined,
  actor = "",
  generation = 0,
  timer: ReturnType<typeof setTimeout> | undefined,
  fallback: ReturnType<typeof setInterval> | undefined,
  syncing: Promise<void> | undefined,
  syncAgain = false;
export function onChatChanged(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
export function syncChat(changed = false): Promise<void> {
  if (!actor) return Promise.resolve();
  if (syncing) {
    // 焦点、初始化等重复读取共享任务；真实变更在读取期间发生时才补拉。
    if (changed) syncAgain = true;
    return syncing;
  }
  const version = generation;
  syncing = (async () => {
    try {
      const auth=useAuthStore();
      const [messages,contacts]=await Promise.allSettled([
        auth.can('chat-messages:read')?messagesApi.unread():Promise.resolve({unread:0}),
        auth.can('chat-contacts:read')?contactsApi.notifications():Promise.resolve({total:0,items:[] as PendingContactNotice[]}),
      ]);
      if (version === generation) {
        if(!auth.can('chat-messages:read'))chatUnread.value=0;else if(messages.status==='fulfilled')chatUnread.value=messages.value.unread;
        if(!auth.can('chat-contacts:read')){contactRequestTotal.value=0;contactRequests.value=[];}
        else if(contacts.status==='fulfilled'){contactRequestTotal.value=contacts.value.total;contactRequests.value=contacts.value.items;}
        for (const listener of listeners) listener();
      }
    } finally {
      if (version === generation) {
        syncing = undefined;
        if (syncAgain) {
          syncAgain = false;
          void syncChat().catch(() => {});
        }
      }
    }
  })();
  return syncing;
}
export async function stopChat() {
  generation++;
  actor = "";
  chatActor.value="";
  syncing = undefined;
  syncAgain = false;
  chatUnread.value = 0;
  contactRequestTotal.value=0;contactRequests.value=[];
  chatConnected.value = false;
  clearTimeout(timer);
  clearInterval(fallback);
  const old = hub;
  hub = undefined;
  await old?.stop();
}
export async function startChat(user: string, revoke: () => void, deny: () => void) {
  if (actor === user && hub) {await syncChat();return;}
  const stopping = stopChat(),
    version = generation;
  await stopping;
  if (version !== generation) return;
  actor = user;
  chatActor.value=user;
  const connection = new HubConnectionBuilder()
    .withUrl(notificationHubUrl.replace("/hubs/notifications", "/hubs/chat"), {
      accessTokenFactory: notificationAccessToken,
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.None)
    .build();
  hub = connection;
  connection.on("chatChanged", () => {
    if (version === generation) void syncChat(true).catch(() => {});
  });
  connection.on("sessionRevoked", () => {
    if (version === generation) {
      revoke();
      void stopChat();
    }
  });
  connection.on("chatAccessRevoked", () => {
    if (version === generation) {
      deny();
      void stopChat();
    }
  });
  connection.onreconnecting(() => {
    if (version === generation) chatConnected.value = false;
  });
  connection.onreconnected(() => {
    if (version === generation) {
      chatConnected.value = true;
      void syncChat().catch(() => {});
    }
  });
  async function connect() {
    if (version !== generation) return;
    clearTimeout(timer);
    try {
      await connection.start();
      if (version === generation) {
        chatConnected.value = true;
        await syncChat().catch(() => {});
      } else await connection.stop();
    } catch {
      if (version === generation)
        timer = setTimeout(() => {
          void connect();
        }, 10000);
    }
  }
  connection.onclose(() => {
    if (version === generation) {
      chatConnected.value = false;
      timer = setTimeout(() => {
        void connect();
      }, 10000);
    }
  });
  // 离线补拉只同步会话/未读和当前会话增量，不轮询全量历史。
  fallback = setInterval(() => {
    if (!chatConnected.value && !document.hidden) void syncChat().catch(() => {});
  }, 30000);
  await connect();
}
