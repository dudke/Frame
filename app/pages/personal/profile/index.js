const http = require('../../../services/request')
const session = require('../../../services/session')
const ui = require('../../../services/ui')
Page({
  data: { profile: {}, saving: false, authorizing: false, phoneEnabled:false, avatarBusy:false, loading:true, error: '' },
  async onLoad() { if (!session.guard()) return; try { const [profile,settings]=await Promise.all([http.request('/auth/profile'),http.request('/auth/wechat/settings',{public:true}).catch(()=>null)]);getApp().globalData.personalProfile=Object.assign({},profile);this.setData({profile,phoneEnabled:!!settings&&settings.phoneEnabled}) } catch (failure) { ui.error(this, failure) } finally {this.setData({loading:false})} },
  input(event) { this.setData({ ['profile.' + event.currentTarget.dataset.field]: event.detail.value }) },
  async avatar(event) {
    if(this.data.loading||this.data.saving||this.data.authorizing||this.data.avatarBusy||!event.detail.avatarUrl)return
    this.setData({avatarBusy:true,error:''})
    try {
      const compressed = await new Promise((resolve, reject) => wx.compressImage({ src: event.detail.avatarUrl, quality: 70, compressedWidth: 160, compressedHeight: 160, success: resolve, fail: () => reject(new Error('头像压缩失败 请重试')) }))
      const filePath = compressed.tempFilePath
      const result = await new Promise((resolve, reject) => wx.getFileSystemManager().readFile({ filePath, encoding: 'base64', success: resolve, fail: reject }))
      if (result.data.length > 87384) throw new Error('头像不能超过 64 KB 请重新选择')
      const mime = result.data.startsWith('/9j/') ? 'image/jpeg' : 'image/png'
      this.setData({ 'profile.avatarData': 'data:' + mime + ';base64,' + result.data })
    } catch (failure) { ui.error(this, new Error(failure.message || '头像读取失败')) } finally {this.setData({avatarBusy:false})}
  },
  async phone(event) {
    if(this.data.loading||this.data.saving||this.data.authorizing||this.data.avatarBusy||!event.detail.code)return
    this.setData({authorizing:true,error:''})
    try{const result=await http.request('/auth/wechat/phone-binding',{method:'POST',data:{code:await session.wxCode(),phoneCode:event.detail.code}});this.setData({'profile.phone':result.phone});if(getApp().globalData.personalProfile)getApp().globalData.personalProfile.phone=result.phone;wx.showToast({title:'微信手机号已绑定'})}
    catch(failure){ui.error(this,failure)}finally{this.setData({authorizing:false})}
  },
  gender(event) { this.setData({ 'profile.gender': ['male', 'female'][Number(event.detail.value)] }) },
  async save() {
    if (this.data.loading || this.data.saving || this.data.authorizing || this.data.avatarBusy) return
    if (!['male', 'female'].includes(this.data.profile.gender)) return this.setData({ error: '请选择性别' })
    this.setData({ saving: true, error: '' })
    try { await http.request('/auth/profile', { method: 'PUT', data: this.data.profile }); getApp().globalData.personalProfile=Object.assign({},this.data.profile);await session.loadProfile(); wx.showToast({ title: '资料已保存' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
})
