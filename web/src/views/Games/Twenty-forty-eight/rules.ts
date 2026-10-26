export type Direction = "left" | "right" | "up" | "down";
export function spawn(cells: number[], random: () => number = Math.random) {
  const next = [...cells],
    empty = next.flatMap((value, index) => (value === 0 ? [index] : []));
  if (!empty.length) return next;
  next[empty[Math.floor(random() * empty.length)]!] = random() < 0.9 ? 2 : 4;
  return next;
}
export function initial2048() {
  return spawn(spawn(Array<number>(16).fill(0)));
}
// 压缩后只向前扫描；合并后的值不再参与同次移动。
export function slide(cells: number[], direction: Direction) {
  if (cells.length !== 16) throw new Error("Invalid board");
  const next = [...cells];
  let score = 0;
  for (let line = 0; line < 4; line++) {
    const indexes = Array.from({ length: 4 }, (_, offset) =>
      direction === "left"
        ? line * 4 + offset
        : direction === "right"
          ? line * 4 + 3 - offset
          : direction === "up"
            ? offset * 4 + line
            : (3 - offset) * 4 + line,
    );
    const values = indexes.map((index) => cells[index]!).filter(Boolean),
      merged: number[] = [];
    for (let i = 0; i < values.length; i++) {
      if (values[i] === values[i + 1]) {
        const value = values[i]! * 2;
        merged.push(value);
        score += value;
        i++;
      } else merged.push(values[i]!);
    }
    indexes.forEach((index, offset) => {
      next[index] = merged[offset] || 0;
    });
  }
  return { cells: next, score, changed: next.some((value, index) => value !== cells[index]) };
}
export function canMove(cells: number[]) {
  return (["left", "right", "up", "down"] as Direction[]).some(
    (direction) => slide(cells, direction).changed,
  );
}
