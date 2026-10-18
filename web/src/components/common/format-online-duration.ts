/** 将在线秒数显示为时分秒 小时累计超过二十四小时不归零 */
export function formatOnlineDuration(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—'
  const seconds = Math.max(0, Math.floor(Number(value)))
  if (!Number.isFinite(seconds)) return '—'
  return [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60, seconds % 60]
    .map(part => String(part).padStart(2, '0')).join(':')
}
