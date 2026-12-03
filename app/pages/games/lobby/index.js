const http = require("../../../services/request"), session = require("../../../services/session"), ui = require("../../../services/ui");
Page({
    data: { error: "", stats: null, loading: false },
    onShow() {
        if (!session.guard("games-lobby:read"))
            return;
        this.setData({ can2048:session.can('games-twenty-forty-eight:read'),canGomoku:session.can('games-gomoku:read') });
        this.load();
    },
    async load() {
        if(this.data.loading)return;
        this.setData({ error: "", loading: true });
        try {
            const stats = await http.request("/games/lobby?includeRecent=false");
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
        const game=e.currentTarget.dataset.path;
        if(!['twenty-forty-eight','gomoku'].includes(game))return;
        if(!session.can('games-'+game+':read'))return wx.showToast({title:'此功能尚未授权',icon:'none'});
        wx.navigateTo({ url: "/pages/games/" + game + "/index" });
    }
});
