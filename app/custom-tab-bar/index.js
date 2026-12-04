const notifications = require('../services/notifications')
const session = require('../services/session')
const { t } = require('../services/i18n')
const tabs = [
  { path: '/pages/dashboard/index', text: '空间', icon: '⌂' },
  { path: '/pages/personal/chat/messages/index', text: '聊天', bubble: true },
  { path: '/pages/mine/index', text: '我的', icon: '◉' },
]
Component({
  data: { tabs, selected: '', canChat: false, unread: 0 },
  lifetimes: { attached() { this.sync(); this.unsubscribe = notifications.subscribe(value => this.setData({ unread: value.chatUnread || 0 })) }, detached() { if (this.unsubscribe) this.unsubscribe() } },
  pageLifetimes: { show() { this.sync() } },
  methods: {
    sync(path) {
      const pages = getCurrentPages()
      const current = pages[pages.length - 1]
      const selected = path || (current && current.route ? '/' + current.route : this.data.selected)
      const app = getApp()
      const canChat = !!(app && app.globalData && app.globalData.profile)
        && (session.can('chat-messages:read') || session.can('chat-contacts:read'))
      this.setData({ selected, canChat, tabs: tabs.map(item => Object.assign({}, item, { text: t(item.text) })) })
    },
    select(event) {
      const selected = event.currentTarget.dataset.path
      if (selected !== this.data.selected) wx.switchTab({ url: selected })
    },
  },
})
