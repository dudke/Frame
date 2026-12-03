// 自由五子棋：邻域候选、攻防排序与限时搜索；分片执行，避免占住交互线程。
type Candidate = { index: number; attack: number; defense: number; rank: number }
const SIZE = 15,
  DIRECTIONS: [number, number][] = [
    [0, 1],
    [1, 0],
    [1, 1],
    [1, -1],
  ]
const inside = (r: number, c: number) => r >= 0 && r < SIZE && c >= 0 && c < SIZE
export function wins(cells: number[], index: number, color: number) {
  const r = Math.floor(index / SIZE),
    c = index % SIZE
  return DIRECTIONS.some(([dr, dc]) => {
    let count = 1
    for (const sign of [-1, 1]) {
      let y = r + dr * sign,
        x = c + dc * sign
      while (inside(y, x) && cells[y * SIZE + x] === color) {
        count++
        y += dr * sign
        x += dc * sign
      }
    }
    return count >= 5
  })
}
function potential(cells: number[], index: number, color: number) {
  const r = Math.floor(index / SIZE),
    c = index % SIZE
  let score = 0
  for (const [dr, dc] of DIRECTIONS) {
    let count = 1,
      open = 0
    for (const sign of [-1, 1]) {
      let y = r + dr * sign,
        x = c + dc * sign
      while (inside(y, x) && cells[y * SIZE + x] === color) {
        count++
        y += dr * sign
        x += dc * sign
      }
      if (inside(y, x) && !cells[y * SIZE + x]) open++
    }
    if (count >= 5) return 1000000
    if (open) score += (open === 2 ? [0, 8, 80, 1800, 50000] : [0, 2, 12, 120, 6000])[count]!
    // 五格窗口额外识别跳三、跳四，不能只看连续棋子。
    for (let offset = -4; offset <= 0; offset++) {
      let stones = 0,
        blocked = false
      for (let n = 0; n < 5; n++) {
        const y = r + (offset + n) * dr,
          x = c + (offset + n) * dc
        if (!inside(y, x) || (cells[y * SIZE + x] && cells[y * SIZE + x] !== color)) {
          blocked = true
          break
        }
        if (offset + n === 0 || cells[y * SIZE + x] === color) stones++
      }
      if (!blocked) score += [0, 1, 6, 60, 2500, 1000000][stones]!
    }
  }
  return score
}
function candidates(cells: number[], color: number) {
  const nearby = new Set<number>()
  cells.forEach((value, index) => {
    if (!value) return
    const r = Math.floor(index / SIZE),
      c = index % SIZE
    for (let dr = -2; dr <= 2; dr++)
      for (let dc = -2; dc <= 2; dc++) {
        const y = r + dr,
          x = c + dc
        if (inside(y, x) && !cells[y * SIZE + x]) nearby.add(y * SIZE + x)
      }
  })
  if (!nearby.size) return cells[112] ? [] : [{ index: 112, attack: 8, defense: 8, rank: 8 }]
  return Array.from(nearby, (index) => {
    const attack = potential(cells, index, color),
      defense = potential(cells, index, 3 - color)
    return {
      index,
      attack,
      defense,
      rank: Math.max(attack, defense * 1.08) + Math.min(attack, defense) * 0.15,
    }
  }).sort(
    (a, b) =>
      b.rank - a.rank ||
      Math.abs((a.index % 15) - 7) +
        Math.abs(Math.floor(a.index / 15) - 7) -
        Math.abs((b.index % 15) - 7) -
        Math.abs(Math.floor(b.index / 15) - 7),
  )
}
function choices(ranked: Candidate[], width: number) {
  const win = ranked.filter((x) => x.attack >= 1000000)
  if (win.length) return win.slice(0, 1)
  const block = ranked.filter((x) => x.defense >= 1000000)
  return block.length ? block : ranked.slice(0, width)
}
function* search(
  cells: number[],
  color: number,
  depth: number,
  alpha: number,
  beta: number,
  ply: number,
  width: number,
): Generator<void, number, unknown> {
  yield
  const ranked = candidates(cells, color)
  if (!ranked.length) return 0
  if (ranked.some((x) => x.attack >= 1000000)) return 10000000 - ply
  if (!depth) {
    let attack = 0,
      defense = 0
    for (const item of ranked) {
      attack = Math.max(attack, item.attack)
      defense = Math.max(defense, item.defense)
    }
    return attack - defense * 1.1
  }
  let best = -Infinity
  for (const item of choices(ranked, width)) {
    cells[item.index] = color
    const value = -(yield* search(cells, 3 - color, depth - 1, -beta, -alpha, ply + 1, width))
    cells[item.index] = 0
    best = Math.max(best, value)
    alpha = Math.max(alpha, value)
    if (alpha >= beta) break
  }
  return best
}
export function chooseMove(
  source: number[],
  level: 'low' | 'medium' | 'high',
  cancelled: () => boolean,
): Promise<number> {
  const cells = source.slice()
  return new Promise<number>((resolve) => {
    let best = -1,
      nodes = 0
    const deadline = Date.now() + (level === 'high' ? 550 : 240)
    function* work(): Generator<void, void, unknown> {
      const ranked = candidates(cells, 2),
        roots = choices(ranked, level === 'high' ? 10 : 8)
      if (!roots.length) return
      best = roots[0]!.index
      if (roots[0]!.attack >= 1000000 || roots[0]!.defense >= 1000000) return
      if (level === 'low') {
        const relaxed = roots.slice(0, 3)
        best = relaxed[Math.floor(Math.random() * relaxed.length)]!.index
        return
      }
      // 仅采用完整搜索层的结果，时间耗尽仍保留上一层的可用着法。
      for (let depth = 1; depth <= (level === 'high' ? 3 : 2); depth++) {
        let value = -Infinity,
          selected = best
        for (const item of roots) {
          cells[item.index] = 2
          const score = -(yield* search(
            cells,
            1,
            depth - 1,
            -Infinity,
            Infinity,
            1,
            level === 'high' ? 7 : 6,
          ))
          cells[item.index] = 0
          if (score > value) {
            value = score
            selected = item.index
          }
        }
        best = selected
      }
    }
    const iterator = work()
    function chunk() {
      if (cancelled()) {
        resolve(-1)
        return
      }
      const until = Date.now() + 6
      do {
        if (iterator.next().done) {
          resolve(best)
          return
        }
        nodes++
      } while (Date.now() < until && Date.now() < deadline && nodes < 1800)
      if (Date.now() >= deadline || nodes >= 1800) resolve(best)
      else setTimeout(chunk, 0)
    }
    setTimeout(chunk, 80)
  })
}
