const i18n = require('../../services/i18n')
const { t } = i18n
const session = require('../../services/session')
const http = require('../../services/request')
const ui = require('../../services/ui')
Page({
  data: { busy: false, error: '', bound: false, wechatEnabled: false, passwordDialog:false, currentPassword: '', password: '', confirmPassword:'' },
  async onShow() {
    i18n.sync(this, '设置')
    if (!session.guard()) return
    try {
      const settings = await http.request('/auth/wechat/settings', { public: true })
      this.setData({ wechatEnabled: settings.enabled, bound: false })
      if (settings.enabled) { const binding = await http.request('/auth/wechat/binding'); this.setData({ bound: binding.bound }) }
    } catch (failure) { ui.error(this, failure) }
  },
  modules() { wx.navigateTo({ url: '/pages/settings/modules/index' }) },
  changeLanguage(event){i18n.select(this, event, '设置')},
  input(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  openPassword(){this.setData({passwordDialog:true,currentPassword:'',password:'',confirmPassword:'',error:''})},
  closePassword(){if(!this.data.busy)this.setData({passwordDialog:false,error:''})},
  preventClose(){},
  async bind() { if (this.data.busy) return; this.setData({ busy: true, error: '' }); try { await http.request('/auth/wechat/binding', { method: 'POST', data: { code: await session.wxCode(), organizationId: getApp().globalData.profile.organizationId } }); await this.onShow() } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) } },
  async unbind() { if (this.data.busy || !await ui.confirm(t('解除当前微信绑定并退出账号的全部会话？'))) return; this.setData({ busy: true }); try { await http.request('/auth/wechat/unbind', { method: 'POST', data: { code: await session.wxCode(), organizationId: getApp().globalData.profile.organizationId } }); session.clear() } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) } },
  async password() { if (this.data.busy) return; if(!this.data.currentPassword || !this.data.password || !this.data.confirmPassword)return this.setData({error:t('请完整填写密码')}); if(this.data.password!==this.data.confirmPassword)return this.setData({error:t('两次输入的新密码不一致')}); this.setData({ busy: true, error: '' }); try { await http.request('/auth/password', { method: 'PUT', data: { currentPassword: this.data.currentPassword, password: this.data.password } }); wx.showModal({title:t('密码修改成功'),content:t('请使用新密码重新登录。'),showCancel:false,confirmText:t('确定'),complete:()=>session.clear()}) } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) } },
  async logout() { if (this.data.busy || !await ui.confirm(t('退出当前账号？'))) return; this.setData({ busy: true }); try { await session.logout() } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) } },
})
