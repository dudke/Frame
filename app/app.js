const session = require('./services/session')
App({
  globalData: { profile: null, activeModule: '' },
  onLaunch() { require('./services/files').clear(); session.restore() },
  onShow() { require('./services/presence').show(); require('./services/notifications').show() },
  onHide() { require('./services/presence').hide(); require('./services/notifications').hide() },
})
