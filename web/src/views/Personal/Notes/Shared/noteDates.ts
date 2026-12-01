export function applyNoteDates(query: URLSearchParams, start: string, end: string) {
  if (start) query.set('from', new Date(start + 'T00:00:00').toISOString())
  if (end) {
    const until = new Date(end + 'T00:00:00')
    until.setDate(until.getDate() + 1)
    query.set('until', until.toISOString())
  }
}
