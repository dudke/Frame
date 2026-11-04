const http = require("../../../services/request"), session = require("../../../services/session"), ui = require("../../../services/ui");
Page({
    data: { error: "", stats: null, links: [] },
    onShow() {
        if (!session.guard("games-lobby:read"))
            return;
        this.setData({ can2048:session.can('games-twenty-forty-eight:read'),canGomoku:session.can('games-gomoku:read'),canRecords:session.can('games-records:read') });
        this.load();
    },
    async load() {
        if(this.data.loading)return;
        this.setData({ error: "", loading: true });
        try {
            const stats = await http.request("/games/lobby");
            stats.recent = stats.recent.map(require("../../../services/games").record);
            this.setData({ stats });
        }
        catch (e) {
            ui.error(this, e);
        }
        finally {
            this.setData({ loading: false });
        }
    },
    open(e) {
        const path=e.currentTarget.dataset.path,game=path.split('?')[0];
        if(!session.can('games-'+game+':read'))return wx.showToast({title:'此功能尚未授权',icon:'none'});
        wx.navigateTo({ url: "/pages/games/" + game + "/index"+(path.indexOf('?')>=0?'?'+path.split('?')[1]:'') });
    }
});
