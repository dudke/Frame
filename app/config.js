// 接口地址需保留 /api 后缀
// 本地和云服务器地址只保留一行启用 另一行用 // 注释
const selectedApiBaseUrl = 'http://127.0.0.1:6661/api'
// const selectedApiBaseUrl = 'http://8.134.213.31/api'
// 真机连接本地时将 127.0.0.1 改为电脑局域网 IP

module.exports = {
  // 正式版 HTTPS 地址 开发版优先使用
  apiBaseUrl: '',
  // 开发版备用地址 真机本地联调使用电脑局域网 IP
  developmentApiBaseUrl: selectedApiBaseUrl,
  // 体验版地址 留空时使用正式版地址
  trialApiBaseUrl: selectedApiBaseUrl,
  // 体验版允许 HTTP 仍需手机调试模式 正式版无效
  allowTrialHttp: true,
  // 请求超时 毫秒
  requestTimeout: 30000,
}
