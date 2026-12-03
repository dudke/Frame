const http = require('../../../services/request')
const session = require('../../../services/session')
const ui = require('../../../services/ui')
Page({
  data: { originalEmail:"", emailCode:"", emailChallengeId:"", emailSending:false, emailRemaining:0, profile: {}, saving: false, authorizing: false, phoneEnabled:false, genders:[], genderIndex:0, avatarBusy:false, loading:true, error: '' },
  async onLoad() { if (!session.guard()) return; try { const [profile,settings,genders]=await Promise.all([http.request('/auth/profile'),http.request('/auth/wechat/settings',{public:true}).catch(()=>null),http.request('/dorp/dictionary:sys_gender?pageSize=20')]);getApp().globalData.personalProfile=Object.assign({},profile);this.setData({profile,originalEmail:profile.email||"",genders,genderIndex:Math.max(0,genders.findIndex(row=>row.code===profile.gender)),phoneEnabled:!!settings&&settings.phoneEnabled}) } catch (failure) { ui.error(this, failure) } finally {this.setData({loading:false})} },
  input(event) { const field=event.currentTarget.dataset.field;this.setData({ ['profile.' + field]: event.detail.value });if(field==='email'){this.setData({emailChallengeId:'',emailCode:''})} },
  emailCodeInput(event){this.setData({emailCode:event.detail.value})},
  async sendEmailCode(){
    if(this.data.emailSending||this.data.emailRemaining||this.data.saving)return
    const email=this.data.profile.email;this.setData({emailSending:true,error:''})
    try{const result=await http.request('/auth/email-code',{method:'POST',data:{email}});if(this.data.profile.email!==email)return;this.setData({emailChallengeId:result.challengeId,emailRemaining:result.retryAfterSeconds});clearInterval(this.emailTimer);this.emailTimer=setInterval(()=>{const next=Math.max(0,this.data.emailRemaining-1);this.setData({emailRemaining:next});if(!next)clearInterval(this.emailTimer)},1000);wx.showToast({title:'验证码已发送'})}catch(failure){ui.error(this,failure)}finally{this.setData({emailSending:false})}
  },
  onUnload(){clearInterval(this.emailTimer)},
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
  gender(event) { const index=Number(event.detail.value);this.setData({ genderIndex:index,'profile.gender': this.data.genders[index].code }) },
  async save(event) {
    if (this.data.loading || this.data.saving || this.data.authorizing || this.data.avatarBusy) return
    const submittedName = event && event.detail && event.detail.value && event.detail.value.displayName
    const displayName = (typeof submittedName === 'string' ? submittedName : this.data.profile.displayName || '').trim()
    if (!displayName) return this.setData({ error: '请填写昵称' })
    if (displayName.length > 100) return this.setData({ error: '昵称最多 100 个字符' })
    this.setData({ 'profile.displayName': displayName })
    if (!['male', 'female'].includes(this.data.profile.gender)) return this.setData({ error: '请选择性别' })
    this.setData({ saving: true, error: '' })
    try { await http.request('/auth/profile', { method: 'PUT', data: Object.assign({},this.data.profile,{emailChallengeId:this.data.emailChallengeId,emailCode:this.data.emailCode}) }); getApp().globalData.personalProfile=Object.assign({},this.data.profile);await session.loadProfile(); wx.showToast({ title: '资料已保存' }); wx.navigateBack() } catch (failure) { ui.error(this, failure) } finally { this.setData({ saving: false }) }
  },
})
