// 记录操作设备的时区，优先保留夏令时规则，旧运行环境回退到当日 UTC 偏移。
module.exports = function () {
    try { const zone = Intl.DateTimeFormat().resolvedOptions().timeZone; if (zone) return zone; } catch (_) {}
    const hours = -new Date().getTimezoneOffset() / 60;
    return (hours >= 0 ? '+' : '') + hours;
};
