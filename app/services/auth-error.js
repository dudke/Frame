// 展示服务端业务错误、HTTP 状态或微信网络错误，不输出令牌和服务端堆栈。
const { t } = require('./i18n')
module.exports = function authError(error) {
  const message = t(error && (error.detail || error.message || error.errMsg) || '请求未成功，未返回错误原因')
  return error && error.status ? 'HTTP ' + error.status + '：' + message : message
}
