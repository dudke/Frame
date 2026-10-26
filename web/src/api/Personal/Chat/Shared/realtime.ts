import { ref } from "vue";
import { HubConnectionBuilder, LogLevel, type HubConnection } from "@microsoft/signalr";
import { notificationAccessToken, notificationHubUrl } from "@/api/Common/client";
import { messagesApi } from "../Messages";
export const chatUnread = ref(0),
  chatConnected = ref(false);
const listeners = new Set<() => void>();
let hub: HubConnection | undefined,
  actor = "",
  generation = 0,
  timer: ReturnType<typeof setTimeout> | undefined,
  fallback: ReturnType<typeof setInterval> | undefined,
  syncing = false,
  syncAgain = false;
export function onChatChanged(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
export async function syncChat() {
  if (!actor) return;
  if (syncing) {
    syncAgain = true;
    return;
  }
  const version = generation;
  syncing = true;
  try {
    const data = await messagesApi.unread();
    if (version === generation) {
      chatUnread.value = data.unread;
      for (const listener of listeners) listener();
    }
  } finally {
    if (version === generation) {
      syncing = false;
      if (syncAgain) {
        syncAgain = false;
        void syncChat().catch(() => {});
      }
    }
  }
}
export async function stopChat() {
  generation++;
  actor = "";
  syncing = false;
  syncAgain = false;
  chatUnread.value = 0;
  chatConnected.value = false;
  clearTimeout(timer);
  clearInterval(fallback);
  const old = hub;
  hub = undefined;
  await old?.stop();
}
export async function startChat(user: string, revoke: () => void, deny: () => void) {
  if (actor === user && hub) return;
  const stopping = stopChat(),
    version = generation;
  await stopping;
  if (version !== generation) return;
  actor = user;
  const connection = new HubConnectionBuilder()
    .withUrl(notificationHubUrl.replace("/hubs/notifications", "/hubs/chat"), {
      accessTokenFactory: notificationAccessToken,
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.None)
    .build();
  hub = connection;
  connection.on("chatChanged", () => {
    void syncChat().catch(() => {});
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
    void syncChat().catch(() => {});
  }, 30000);
  await connect();
}
