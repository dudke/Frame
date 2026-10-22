const http = require('../../services/request')
const session = require('../../services/session')
const ui = require('../../services/ui')
Page({
  data: { userName: '', password: '', organizations: [], organizationIndex: 0, busy: false, error: '', wechatEnabled: false, phoneEnabled: false, binding: false },
  onUnload(){this.disposed=true;this.bindingProof=''},
  async onLoad() {
    if (http.getTokens()) {
      this.setData({ busy: true })
      try { await session.loadProfile(); if(!this.disposed)session.enter(); return } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) }
    }
    if(!this.disposed)await this.initialize()
  },
  async initialize() {
    this.setData({ error: '' })
    try {
      const [organizations,settings]=await Promise.all([
        http.request('/auth/organizations',{public:true}),
        http.request('/auth/wechat/settings',{public:true}).catch(()=>null),
      ])
      const last=wx.getStorageSync('frame.login.organization')
      this.setData({organizations,organizationIndex:Math.max(0,organizations.findIndex(item=>item.id===last)),wechatEnabled:!!settings&&settings.enabled,phoneEnabled:!!settings&&settings.phoneEnabled})
      if(!settings)this.setData({error:'微信登录暂不可用，可先使用后台账号登录。'})
    } catch (failure) { ui.error(this, failure) }
  },
  input(event) { this.setData({ [event.currentTarget.dataset.field]: event.detail.value }) },
  organization(event) { this.bindingProof='';this.setData({ organizationIndex: Number(event.detail.value), binding:false }) },
  async login() {
    if (this.data.busy) return
    const org = this.data.organizations[this.data.organizationIndex]
    if (!org || !this.data.userName.trim() || !this.data.password) return this.setData({ error: '请选择组织并填写账号和密码' })
    this.setData({ busy: true, error: '' })
    try {
      const result = await http.request('/auth/login', { public: true, method: 'POST', data: { clientType: 'mini-program', organizationId: org.id, userName: this.data.userName.trim(), password: this.data.password } })
      if(this.disposed)return
      http.setTokens(result)
      this.setData({ password: '' })
      await session.loadProfile()
      if (this.data.binding) {
        try {
          if(this.bindingProof)await http.request('/auth/wechat/phone-binding',{method:'POST',data:{bindingProof:this.bindingProof}})
          else await http.request('/auth/wechat/binding', { method: 'POST', data: { code: await session.wxCode(), organizationId: org.id } })
        }
        catch (failure) { await ui.confirm('登录成功，微信绑定失败：' + failure.message + '。可在个人资料中重新授权手机号，或在设置中重新绑定微信。') }
      }
      wx.setStorage({key:'frame.login.organization',data:org.id});this.bindingProof='';session.enter()
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) }
  },
  // 用户主动授权后提交两个一次性凭据 不发送客户端填写的手机号
  async phone(event) {
    if(this.data.busy||!this.data.phoneEnabled)return
    const org=this.data.organizations[this.data.organizationIndex]
    if(!org)return this.setData({error:'请先选择所属组织'})
    if(!event.detail.code)return this.setData({error:'未取得手机号授权，你仍可使用账号密码登录。'})
    this.bindingProof='';this.setData({busy:true,error:'',binding:false})
    try{
      const result=await http.request('/auth/wechat/phone-login',{public:true,method:'POST',data:{code:await session.wxCode(),phoneCode:event.detail.code,organizationId:org.id}})
      if(this.disposed)return
      if(result.requiresBinding){this.bindingProof=result.bindingProof;this.setData({binding:true,error:'请使用已有账号密码确认首次绑定。确认后即可微信快捷登录，不会新建账号或增加权限。'})}
      else{http.setTokens(result);await session.loadProfile();wx.setStorage({key:'frame.login.organization',data:org.id});session.enter()}
    }catch(failure){ui.error(this,failure)}finally{this.setData({busy:false})}
  },
  async wechat() {
    if (this.data.busy) return
    const org = this.data.organizations[this.data.organizationIndex]
    if (!org) return this.setData({ error: '请先选择所属组织' })
    this.bindingProof='';this.setData({ busy: true, error: '', binding:false })
    try {
      const result = await http.request('/auth/wechat/login', { public: true, method: 'POST', data: { code: await session.wxCode(), organizationId: org.id } })
      if(this.disposed)return
      if (result.requiresBinding) this.setData({ binding: true, error: '首次使用请登录后台账号完成绑定，之后即可微信一键登录' })
      else { http.setTokens(result); await session.loadProfile(); session.enter() }
    } catch (failure) { ui.error(this, failure) } finally { this.setData({ busy: false }) }
  },
})
