module.exports = [
    ['anniversary', '纪念日', '♡', 'calendar'], ['birthday', '生日', '♧', 'calendar'], ['event', '日程安排', '▦', 'calendar'],
    ['wish', '共同心愿', '☆', 'plans'], ['gift', '礼物计划', '◇', 'plans'],
    ['period', '生理周期', '◒', 'period'], ['pregnancy', '孕期记录', '♡', 'pregnancy'],
    ['album', '回忆册', '▧', 'album'], ['capsule', '时间胶囊', '◷', 'capsule'], ['question', '自由问答', '？', 'question'],
    ['profile', '个人档案', '☺', 'profile'], ['home', '伴侣详情', '∞', 'home']
].map(([id, name, icon, group]) => ({ id, name, icon, group, code: 'couple' }));
