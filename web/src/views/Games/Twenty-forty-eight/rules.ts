export type Direction = 'left' | 'right' | 'up' | 'down'
export function spawn(cells: number[], random: () => number = Math.random) {
  const next = [...cells],
    empty = next.flatMap((value, index) => (value === 0 ? [index] : []))
  if (empty.length) next[empty[Math.floor(random() * empty.length)]!] = random() < 0.9 ? 2 : 4
  return next
}
export function initial2048() {
  return spawn(spawn(Array<number>(16).fill(0)))
}
// 保留每个来源方块的目标位置，用于滑动动画；合并后的方块不再次合并。
export function slide(cells: number[], direction: Direction) {
  if (cells.length !== 16) throw new Error('Invalid board')
  const next = Array<number>(16).fill(0),
    motions: { from: number; to: number }[] = []
  let score = 0
  for (let line = 0; line < 4; line++) {
    const indexes = Array.from({ length: 4 }, (_, i) =>
      direction === 'left'
        ? line * 4 + i
        : direction === 'right'
          ? line * 4 + 3 - i
          : direction === 'up'
            ? i * 4 + line
            : (3 - i) * 4 + line,
    )
    const sources = indexes.filter((i) => cells[i])
    let target = 0
    for (let i = 0; i < sources.length; i++) {
      const from = sources[i]!,
        to = indexes[target++]!
      next[to] = cells[from]!
      motions.push({ from, to })
      const following = sources[i + 1]
      if (following !== undefined && cells[from] === cells[following]) {
        next[to] = next[to]! * 2
        score += next[to]!
        motions.push({ from: following, to })
        i++
      }
    }
  }
  return {
    cells: next,
    score,
    motions,
    changed: next.some((value, index) => value !== cells[index]),
  }
}
export function canMove(cells: number[]) {
  return (['left', 'right', 'up', 'down'] as Direction[]).some(
    (direction) => slide(cells, direction).changed,
  )
}
