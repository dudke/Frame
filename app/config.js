// 接口地址需保留 /api 后缀
// 默认连接本机开发服务；发布时填写自己的 HTTPS 域名
// const selectedApiBaseUrl = 'http://127.0.0.1:6661/api'
const selectedApiBaseUrl = 'http://8.134.213.31/api'
// 真机连接本地时将 127.0.0.1 改为电脑局域网 IP

module.exports = {
  // 正式版 HTTPS 地址 开发版优先使用
  apiBaseUrl: '',
  // 开发版备用地址 真机本地联调使用电脑局域网 IP
  developmentApiBaseUrl: selectedApiBaseUrl,
  // 体验版地址 留空时使用正式版地址
  trialApiBaseUrl: '',
  // 图片站点与接口分开部署时填写站点地址，留空则使用接口的同源站点
  assetBaseUrl: '',
  // 体验版允许 HTTP 仍需手机调试模式 正式版无效
  allowTrialHttp: false,
  // 请求超时 毫秒
  requestTimeout: 30000,
}
