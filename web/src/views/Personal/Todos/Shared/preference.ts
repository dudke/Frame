const key = (user: string) => 'frame.todos.defaultList.' + user
export const defaultTodoList = (user?: string) => user ? localStorage.getItem(key(user)) || '' : ''
export function setDefaultTodoList(user: string, id: string) {
  if (id) localStorage.setItem(key(user), id)
  else localStorage.removeItem(key(user))
}
