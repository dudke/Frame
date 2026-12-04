const lists = require("../../../../services/todos")("lists");
const sharing = require("./sharing");
const listPreference = require("../../../../services/todo-list-preference");

Page({
    ...lists,
    ...sharing,
    inviteSharing() { wx.navigateTo({ url: "/pages/personal/todos/lists/index?mode=sharing" }); },
    data: { ...lists.data, ...sharing.data, sharingMode: false },
    onLoad(options) {
        if (options.mode === "sharing") {
            this.setData({ sharingMode: true });
            wx.setNavigationBarTitle({ title: "共同待办" });
            this.showSharing();
        } else lists.onLoad.call(this, options);
    },
    onShow() {
        this.setData({ canShare: require("../../../../services/session").can("todos-lists:share") });
        if (!this.data.sharingMode) lists.onShow.call(this);
    },
    onReachBottom() {
        if (!this.data.sharingMode) lists.onReachBottom.call(this);
    },
    async onPullDownRefresh() {
        if (!this.data.sharingMode) return lists.onPullDownRefresh.call(this);
        try {
            if (this.data.sharing) await this.loadShareLists();
            else await this.loadInvitations();
        } finally { wx.stopPullDownRefresh(); }
    },
    setDefaultList(event) {
        if (this.data.saving) return;
        const id = event.currentTarget.dataset.id;
        if (id === this.data.defaultListId || !this.data.rows.some(row => row.id === id)) return;
        listPreference.setDefault(id);
        this.setData({ defaultListId: id });
        wx.showToast({ title: "已设为默认清单" });
    },
});
