export type Stone = 1 | 2;
export function turn(cells: number[]): Stone {
  const black = cells.filter((x) => x === 1).length,
    white = cells.filter((x) => x === 2).length;
  if (black !== white && black !== white + 1) throw new Error("Invalid turn");
  return black === white ? 1 : 2;
}
export function winner(cells: number[]): 0 | 1 | 2 {
  for (let row = 0; row < 15; row++)
    for (let col = 0; col < 15; col++) {
      const stone = cells[row * 15 + col];
      if (stone !== 1 && stone !== 2) continue;
      for (const [dr, dc] of [
        [0, 1],
        [1, 0],
        [1, 1],
        [1, -1],
      ] as const) {
        let count = 1;
        for (let i = 1; i < 5; i++) {
          const r = row + dr * i,
            c = col + dc * i;
          if (r < 0 || r >= 15 || c < 0 || c >= 15 || cells[r * 15 + c] !== stone) break;
          count++;
        }
        if (count >= 5) return stone;
      }
    }
  return 0;
}
export function place(cells: number[], index: number, stone: Stone) {
  if (
    cells.length !== 225 ||
    !Number.isInteger(index) ||
    index < 0 ||
    index >= 225 ||
    cells[index] !== 0 ||
    winner(cells) ||
    !cells.includes(0) ||
    turn(cells) !== stone
  )
    return null;
  const next = [...cells];
  next[index] = stone;
  return { cells: next, winner: winner(next), draw: !winner(next) && !next.includes(0) };
}
