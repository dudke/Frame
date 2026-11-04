const local = require("../../../services/games").page("gomoku"), online = require("../../../services/gomoku-online");
Page(Object.assign({}, local, {
    data: Object.assign({}, local.data, online.data, { onlineMode: false }),
    onLoad(options) {
        this.mode = options.mode === "online" ? "online" : "local";
        this.setData({ onlineMode: this.mode === "online" });
        (this.mode === "online" ? online : local).onLoad.call(this, options);
    },
    onShow() {
        (this.mode === "online" ? online : local).onShow.call(this);
    },
    onHide() {
        (this.mode === "online" ? online : local).onHide.call(this);
    },
    onUnload() {
        (this.mode === "online" ? online : local).onUnload.call(this);
    },
    load() {
        return (this.mode === "online" ? online : local).load.call(this);
    },
    poll: online.poll,
    matchFinished: online.matchFinished,
    contacts: online.contacts,
    selectFriend: online.selectFriend,
    moreFriends: online.moreFriends,
    firstFriends: online.firstFriends,
    select: online.select,
    act: online.act,
    prev: online.prev,
    next: online.next
}));
