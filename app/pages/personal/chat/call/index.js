Page({
    data: { url: "", error: "" },
    onLoad() {
        this.getOpenerEventChannel().on("call", url => this.setData({ url }));
    },
    unavailable() {
        this.setData({ url: "", error: "无法打开通话页，请检查 HTTPS 通话地址和小程序业务域名配置。" });
    },
});
