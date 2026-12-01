import type { Notebook } from '@/api/Personal/Notes/notes'

const key = (user: string, kind: 'default' | 'recent') => 'frame.notes.' + kind + ':' + user
export function storeNoteBook(user: string, kind: 'default' | 'recent', id: string) {
  try { localStorage.setItem(key(user, kind), id) } catch { /* 浏览器禁用存储时仍可使用 */ }
}
export function explicitNoteBook(books:Notebook[],user:string){
  try {
    const id=localStorage.getItem(key(user,'default'))
    return books.some(book=>book.id===id)?id:null
  } catch { return null }
}
export function chosenNoteBook(books: Notebook[], user: string, includeRecent = true) {
  try {
    for (const kind of includeRecent ? ['default', 'recent'] as const : ['default'] as const) {
      const id = localStorage.getItem(key(user, kind))
      if (books.some(book => book.id === id)) return id
    }
  } catch { /* 使用可用便签本 */ }
  return books.find(book => book.name.trim() === '旧OA' && book.createdByUserId === user)?.id ?? null
}

export const notebookIcons = [
  { id: 'book', label: '便签本', icon: 'notes' },
  { id: 'work', label: '工作', icon: 'settings' },
  { id: 'home', label: '生活', icon: 'home' },
  { id: 'star', label: '收藏', icon: 'trophy' },
  { id: 'archive', label: '档案', icon: 'folder' },
]
