export interface TodoList {
  id: string;
  name: string;
  isOwner: boolean;
  isShared: boolean;
  sort: number;
  version: number;
}
export interface TodoChild {
  id: string;
  title: string;
  completed: boolean;
}
export interface TodoTask {
  id: string;
  title: string;
  notes: string;
  listId: string | null;
  priority: number;
  startAt: string | null;
  dueAt: string | null;
  remindAt: string | null;
  status: string;
  isPinned: boolean;
  archived: boolean;
  version: number;
  completedAt: string | null;
}
export interface TodoHistory {
  id: string;
  taskId: string;
  action: string;
  title: string;
  notes: string;
  status: string;
  createdAt: string;
  completedAt: string | null;
  listName: string;
  priority: number;
  dueAt: string | null;
  remindAt: string | null;
  archived: boolean;
}
export interface TodoReminder {
  id: string;
  taskId: string;
  title: string;
  deliveredAt: string;
  readAt: string | null;
}
export interface Page<T> {
  items: T[];
  total: number;
}

export interface TodoAttachment { id: string; fileName: string; length: string }
