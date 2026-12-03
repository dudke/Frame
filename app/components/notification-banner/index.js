const notifications = require('../../services/notifications');
Component({
    data: { notice: null },
    lifetimes: {
        attached() { this.active = true; this.unsubscribe = notifications.subscribe(value => { if (this.active) this.receive(value.banner); }); },
        detached() { if (this.unsubscribe) this.unsubscribe(); clearTimeout(this.timer); }
    },
    pageLifetimes: {
        show() { this.active = true; if (this.unsubscribe) this.unsubscribe(); this.unsubscribe = notifications.subscribe(value => this.receive(value.banner)); },
        hide() { this.active = false; clearTimeout(this.timer); this.setData({ notice: null }); }
    },
    methods: {
        receive(notice) {
            if (!this.active) return;
            const pages = getCurrentPages(), current = pages[pages.length - 1];
            if (current && current.route === 'pages/notifications/index') return;
            if (notice && this.lastStamp === notice.stamp) return;
            this.lastStamp = notice && notice.stamp;
            clearTimeout(this.timer); this.setData({ notice });
            if (notice) this.timer = setTimeout(() => { this.setData({ notice: null }); notifications.dismiss(); }, 6000);
        },
        async open() {
            const target = this.data.notice && this.data.notice.targetUrl;
            if (target && /^\/pages\/personal\/couple\/question\/index\?id=\d+$/.test(target)) { const match=/^care-(\d+)$/.exec(this.data.notice.focus || ''); notifications.dismiss(); if(match) { try { await require('../../services/request').request('/personal/couple/reminders/'+match[1]+'/read',{method:'POST'}); } catch (_) {} } wx.navigateTo({url:target}); return; }
            const focus = this.data.notice && this.data.notice.focus || '';
            notifications.dismiss();
            wx.navigateTo({ url: '/pages/notifications/index?focus=' + encodeURIComponent(focus) });
        },
        close() { notifications.dismiss(); }
    }
});
