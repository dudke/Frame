// 前台共享一份提醒快照；按账号、组织隔离已读邀请，系统通知沿用服务端已读状态。
const http = require('./request'), session = require('./session');
let visible = false, timer, pending, scope = '', revision = 0, seen = new Set(), announced = new Set(), banner = null;
let snapshot = { care: [], contacts: [], invitations: [], couples: [], games: [], systemCount: 0, chatUnread: 0, notebooks: [], todoLists: [], unread: 0, error: '' };
const listeners = new Set();
function identity() {
    const app = getApp();
    const profile = app && app.globalData && app.globalData.profile;
    const userId = profile && profile.user && profile.user.id;
    return userId != null && http.getTokens() ? String(userId) + ':' + String(profile.organizationId || '') : '';
}
function emit() { listeners.forEach(fn => fn(Object.assign({}, snapshot, { banner }))); }
function reset() { revision++; scope = ''; pending = null; seen = new Set(); announced = new Set(); banner = null; snapshot = { care: [], contacts: [], invitations: [], couples: [], games: [], systemCount: 0, chatUnread: 0, notebooks: [], todoLists: [], unread: 0, error: '' }; emit(); }
function key(kind, row) { return kind + ':' + row.id + (kind === 'game' ? row.status === 'pending' ? ':invite' : ':accepted' : ''); }
function notices() {
    return snapshot.care.filter(row => !row.readAt).map(row => ({ key: key('care', row), title: row.title || '关怀提醒', content: row.content || '共享空间有新的提醒，点击查看', targetUrl: row.targetUrl || '', focus: 'care-' + row.id })).concat(snapshot.contacts.map(row => ({ key: key('contact', row), title: '新的好友申请', content: (row.name || row.userName) + ' 申请添加你为好友', focus: 'contact-' + row.id })))
        .concat(snapshot.invitations.map(row => ({ key: key('accounting', row), title: '共同记账邀请', content: row.inviter + ' 邀请你共同记账', focus: 'accounting-' + row.id })))
        .concat(snapshot.notebooks.map(row => ({ key: key('notebook', row), title: '便签本邀请', content: (row.notebookName || '便签本') + ' 邀请你共同编辑便签', focus: 'notebook-' + row.id })))
        .concat(snapshot.todoLists.map(row => ({ key: key('todoList', row), title: '清单邀请', content: (row.listName || '清单') + ' 邀请你共同编辑待办', focus: 'todoList-' + row.id })))
        .concat(snapshot.couples.map(row => ({ key: key('couple', row), title: '共享空间邀请', content: row.firstName + ' 邀请你加入共享空间', focus: 'couple-' + row.id })))
        .concat(snapshot.games.map(row => ({ key: key('game', row), title: row.status === 'pending' ? '五子棋对局邀请' : '五子棋好友已就位', content: row.name + (row.status === 'pending' ? ' 邀请你一起对弈' : ' · 点击进入对局'), focus: 'game-' + row.id })));
}
function recount() { snapshot.unread = snapshot.systemCount + notices().filter(item => item.key.startsWith('care:') || !seen.has(item.key)).length; }
function dismiss() { banner = null; emit(); }
function withReadState(kind, rows) {
    return rows.map(row => Object.assign({}, row, { isRead: seen.has(key(kind, row)) }));
}
function openInvitation(kind, id) {
    if (!scope || scope !== identity()) return;
    const item = notices().find(notice => notice.focus === kind + '-' + id && !notice.key.startsWith('care:'));
    if (!item) return;
    if (!seen.has(item.key)) {
        seen = new Set(notices().map(notice => notice.key).filter(value => seen.has(value)));
        seen.add(item.key);
        wx.setStorageSync('frame.notification-opened.' + scope, Array.from(seen));
        recount();
        if (banner && banner.key === item.key) dismiss();
        else emit();
    }
    return item;
}
async function refresh() {
    const actor = identity();
    if (!actor) { if (scope) reset(); return snapshot; }
    if (scope !== actor) { reset(); scope = actor; seen = new Set(wx.getStorageSync('frame.notification-opened.' + scope) || []); }
    if (pending) return pending;
    const version = revision, profile = getApp().globalData.profile;
    const task = (async () => {
        const results = await Promise.allSettled([
            profile.organizationId ? http.request('/notifications/unread-count') : Promise.resolve(0),
            session.can('chat-contacts:read') ? http.request('/personal/chat/contacts/notifications') : Promise.resolve({ items: [] }),
            session.can('accounting-accounts:read') ? http.request('/personal/accounting/accounts/invitations') : Promise.resolve([]),
            session.can('couple:read') ? http.request('/personal/couple/invitations') : Promise.resolve([]),
            session.can('games-gomoku:read') ? http.request('/games/gomoku/online/notifications') : Promise.resolve([]),
            session.can('couple:read') ? http.request('/personal/couple/reminders') : Promise.resolve([]),
            session.can('chat-messages:read') ? http.request('/personal/chat/messages/unread') : Promise.resolve({ unread: 0 }),
            session.can('notebooks:read') ? http.request('/personal/notes/notebooks/invitations') : Promise.resolve([]),
            session.can('todos-lists:read') ? http.request('/personal/todos/lists/invitations') : Promise.resolve([])
        ]);
        if (version !== revision || actor !== identity()) return snapshot;
        const value = (index, fallback) => results[index].status === 'fulfilled' ? results[index].value : fallback;
        const names = ['系统通知', '联系人通知', '记账邀请', '共享空间邀请', '游戏邀请', '关怀提醒', '聊天未读', '便签本邀请', '清单邀请'];
        const errors = results.flatMap((result, index) => result.status === 'rejected' ? [names[index] + '：' + (result.reason.message || '读取失败')] : []);
        const oldCount = snapshot.systemCount;
        snapshot = { chatUnread: value(6, { unread: snapshot.chatUnread }).unread, notebooks: value(7, snapshot.notebooks), todoLists: value(8, snapshot.todoLists), care: value(5, []), systemCount: value(0, 0), contacts: value(1, { items: [] }).items, invitations: value(2, []), couples: value(3, []), games: value(4, []), error: errors.join('；'), unread: 0 };
        recount();
        const fresh = notices().filter(item => !seen.has(item.key) && !announced.has(item.key));
        fresh.forEach(item => announced.add(item.key));
        if (fresh.length) banner = Object.assign({ stamp: Date.now() }, fresh[0]);
        else if (snapshot.systemCount > oldCount && !banner) banner = { title: '有新的系统通知', content: '点击查看具体消息', focus: '', stamp: Date.now() };
        emit(); return snapshot;
    })();
    pending = task;
    try { return await task; } finally { if (pending === task) pending = null; }
}
function push(message) {
    if (!visible || !identity()) return;
    banner = { title: message.title || '新通知', content: (message.content || '点击查看通知详情').slice(0, 80), targetUrl: message.targetUrl || '', focus: message.id ? (message.targetUrl ? 'care-' : 'notice-') + message.id : '', stamp: Date.now() };
    if (message.targetUrl && message.id) announced.add("care:" + message.id);
    emit(); void refresh();
}
function show() { visible = true; clearInterval(timer); timer = setInterval(() => { void refresh(); }, 15000); void refresh(); }
function hide() { visible = false; clearInterval(timer); timer = null; dismiss(); }
function subscribe(fn) { listeners.add(fn); fn(Object.assign({}, snapshot, { banner })); return () => listeners.delete(fn); }
module.exports = { refresh, show, hide, reset, subscribe, withReadState, openInvitation, dismiss, push };
