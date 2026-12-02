const http = require("./request");
const base = "/personal/chat/calls";

function open(result) {
    if (!/^https:\/\/[^/]+\/[^?#]*#[a-f0-9]{64}$/i.test(result?.url || ""))
        throw new Error("通话链接配置无效");
    wx.navigateTo({
        url: "/pages/personal/chat/call/index",
        success: response => response.eventChannel.emit("call", result.url),
        fail: () => wx.showToast({ title: "无法打开通话页", icon: "none" }),
    });
}

module.exports = {
    incoming: () => http.request(base + "/incoming", { timeout: 5000 }),
    async start(conversation, kind) {
        open(await http.request(base + "/conversations/" + conversation, { method: "POST", data: { kind } }));
    },
    async join(id) {
        open(await http.request(base + "/" + id + "/join", { method: "POST" }));
    },
};
