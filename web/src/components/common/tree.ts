// 树形选择和菜单管理共用 不修改接口返回的对象
import type { Row } from '@/api/common/admin'
export interface TreeRow extends Row {
  label: string
  children?: TreeRow[]
}
// 将平面记录转换为树形结构
export function buildTree(rows: Row[]): TreeRow[] {
  const nodes = new Map(
    rows.map((row) => [
      row.id,
      { ...row, label: String(row.name || row.displayName || row.id), children: [] } as TreeRow,
    ]),
  )
  const roots: TreeRow[] = []
  for (const row of rows) {
    const node = nodes.get(row.id)!,
      parent = nodes.get(String(row.parentId || ''))
    if (parent && parent !== node) parent.children!.push(node)
    else roots.push(node)
  }
  const sort = (items: TreeRow[]) => {
    items.sort((a, b) => Number(a.sort || 0) - Number(b.sort || 0) || a.id.localeCompare(b.id))
    for (const item of items) if (item.children?.length) sort(item.children)
  }
  sort(roots)
  return roots
}
