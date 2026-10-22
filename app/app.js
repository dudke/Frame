const session = require('./services/session')
App({
  globalData: { profile: null, activeModule: '' },
  onLaunch() { require('./services/files').clear(); session.restore() },
  onShow() { require('./services/presence').show() },
  onHide() { require('./services/presence').hide() },
})
