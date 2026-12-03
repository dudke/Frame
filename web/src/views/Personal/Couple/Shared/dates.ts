import type { PeriodEntry } from '@/api/Personal/Couple/couple'
// 以 UTC 日序计算纯日期，避免夏令时及 YYYY-MM-DD 解析的时区偏移。
const dayMs = 86400000;
export function day(value:string) {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value || '')) return NaN;
    const [y = 0, m = 1, d = 1] = value.split('-').map(Number), time = Date.UTC(y, m - 1, d);
    return new Date(time).toISOString().slice(0, 10) === value ? time / dayMs : NaN;
}
export function date(value:number) { return Number.isFinite(value) ? new Date(value * dayMs).toISOString().slice(0, 10) : ''; }
export function today() { const d = new Date(); return [d.getFullYear(), String(d.getMonth() + 1).padStart(2, '0'), String(d.getDate()).padStart(2, '0')].join('-'); }
export function month(value:string) {
    const [y = 0, m = 1] = value.split('-').map(Number), first = Date.UTC(y, m - 1, 1) / dayMs;
    const count = new Date(Date.UTC(y, m, 0)).getUTCDate(), offset = new Date(first * dayMs).getUTCDay();
    return Array.from({ length: Math.ceil((offset + count) / 7) * 7 }, (_, i) => ({ key: i, date: i >= offset && i < offset + count ? date(first + i - offset) : '', number: i >= offset && i < offset + count ? i - offset + 1 : '' }));
}
export function shiftMonth(value:string, n:number) { const [y = 0, m = 1] = value.split('-').map(Number); return new Date(Date.UTC(y, m - 1 + n, 1)).toISOString().slice(0, 7); }
function median(values:number[]) { const sorted = values.slice().sort((a, b) => a - b), middle = Math.floor(sorted.length / 2); return sorted.length % 2 ? sorted[middle]! : Math.floor((sorted[middle - 1]! + sorted[middle]!) / 2 + 0.5); }
// 只预测最新记录之后的一次，不将预测当作真实历史，也不计算个人受孕百分比。
export function forecast(records:PeriodEntry[]) {
    const rows = records.filter(r => Number.isFinite(day(r.date))).slice().sort((a, b) => a.date.localeCompare(b.date));
    if (!rows.length) return null;
    const latest = rows[rows.length - 1]!, starts = [...new Set(rows.map(r => day(r.date)))];
    const intervals = starts.slice(1).map((n, i) => n - starts[i]!).slice(-6);
    const irregular = intervals.some(n => n < 21 || n > 35) || (intervals.length > 1 && Math.max(...intervals) - Math.min(...intervals) > 7);
    const length = intervals.length >= 3 && !irregular ? median(intervals) : Number(latest.cycleLength) || 28;
    const durations = rows.filter(r => r.endDate).slice(-6).map(r => day(r.endDate) - day(r.date) + 1).filter(n => n >= 1 && n <= 15);
    const duration = durations.length ? median(durations) : 5, start = day(latest.date) + length;
    return { start, end: start + duration - 1, length, duration, irregular,
        reliableHistory: intervals.length >= 3 && !irregular,
        // 宽泛的可能易孕窗口：预计下次经期前 21 至 9 天，仅为日历推测。
        fertileFrom: start - 21, fertileUntil: start - 9,
        startDate: date(start), endDate: date(start + duration - 1) };
}

