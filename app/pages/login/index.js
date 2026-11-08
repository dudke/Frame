const http = require('../../services/request')
const session = require('../../services/session')
const ui = require('../../services/ui')
Page({
  data: { mode:'login',signup:{userName:'',displayName:'',phone:'',password:'',confirm:'',code:''},challengeId:'',remaining:0,sending:false,registration:null,registrationError:'',success:'',userName:'',password:'',showPassword:false,busy:false,error:'',wechatEnabled:false,phoneEnabled:false,wechatLoading:false,wechatError:'',wechatReady:false },
  async onLoad() {
    if(http.getTokens()){try{await session.loadProfile();session.enter();return}catch(error){this.setData({error:error.message})}}
    await Promise.all([this.loadWechatSettings(),this.loadRegistrationSettings()])
  },
  onUnload(){clearInterval(this.codeTimer)},
  async loadRegistrationSettings(){
    this.setData({registrationError:''})
    try{this.setData({registration:await http.request('/auth/registration-settings',{public:true})})}
    catch(error){this.setData({registrationError:'无法读取注册设置：'+error.message})}
  },
  changeMode(){if(this.data.busy||this.data.sending)return;this.setData({mode:this.data.mode==='login'?'register':'login',error:'',success:''})},
  signupInput(event){
    const field=event.currentTarget.dataset.field
    if(field==='phone'){clearInterval(this.codeTimer);this.setData({challengeId:'',remaining:0,'signup.code':''})}
    this.setData({['signup.'+field]:event.detail.value,error:''})
  },
  async sendCode(){
    if(this.data.sending||this.data.remaining||this.data.busy)return
    const phone=this.data.signup.phone.trim()
    if(!phone)return this.setData({error:'请先填写手机号'})
    this.setData({sending:true,error:''})
    try{
      const result=await http.request('/auth/phone-code',{public:true,method:'POST',data:{phone,purpose:'demo-register'}})
      if(this.data.signup.phone.trim()!==phone)return
      this.setData({challengeId:result.challengeId,remaining:result.retryAfterSeconds,success:'验证码已受理'})
      clearInterval(this.codeTimer)
      this.codeTimer=setInterval(()=>{const remaining=Math.max(0,this.data.remaining-1);this.setData({remaining});if(!remaining)clearInterval(this.codeTimer)},1000)
    }catch(error){ui.error(this,error)}finally{this.setData({sending:false})}
  },
  async register(){
    if(this.data.busy||this.data.sending)return
    const form=this.data.signup
    if(!form.userName.trim()||!form.displayName.trim()||!form.phone.trim())return this.setData({error:'请完整填写账号、显示名称和手机号'})
    if(!form.password||form.password!==form.confirm)return this.setData({error:'请填写密码并确保两次密码一致'})
    if(!this.data.challengeId||!form.code.trim())return this.setData({error:'请获取并填写手机验证码'})
    this.setData({busy:true,error:'',success:''})
    try{
      await http.request('/auth/register',{public:true,method:'POST',data:{userName:form.userName.trim(),displayName:form.displayName.trim(),phone:form.phone.trim(),password:form.password,challengeId:this.data.challengeId,code:form.code.trim()}})
      clearInterval(this.codeTimer)
      this.setData({mode:'login',userName:form.userName.trim(),password:'',signup:{userName:'',displayName:'',phone:'',password:'',confirm:'',code:''},challengeId:'',remaining:0,success:'注册成功，请登录'})
    }catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
  wechatHelp(){wx.showModal({title:'微信登录暂不可用',content:this.data.wechatError?'请稍后重试，或使用账号登录。':'请先使用账号注册或登录。',showCancel:false})},
  async loadWechatSettings() {
    if(this.data.wechatLoading||this.data.busy)return
    this.setData({wechatLoading:true,wechatError:'',wechatReady:false,wechatEnabled:false,phoneEnabled:false})
    try{
      const settings=await http.request('/auth/wechat/settings',{public:true})
      if(!settings||typeof settings.enabled!=='boolean')throw new Error('接口未返回微信登录配置，请检查服务器地址和代理配置')
      this.setData({wechatReady:true,wechatEnabled:settings.enabled,phoneEnabled:!!settings.phoneEnabled})
    }catch(error){
      const reason=error.status?'HTTP '+error.status+'：'+error.message:(error.detail||error.message)
      this.setData({wechatError:'无法读取微信登录配置：'+reason})
    }finally{this.setData({wechatLoading:false})}
  },
  input(event){this.setData({[event.currentTarget.dataset.field]:event.detail.value})},
  togglePassword(){this.setData({showPassword:!this.data.showPassword})},
  async enter(result){http.setTokens(result);this.setData({password:''});await session.loadProfile();session.enter()},
  async login(){
    if(this.data.busy)return
    if(!this.data.userName.trim()||!this.data.password)return this.setData({error:'请填写账号和密码'})
    this.setData({busy:true,error:''})
    try{await this.enter(await http.request('/auth/login',{public:true,method:'POST',data:{clientType:'mini-program',userName:this.data.userName.trim(),password:this.data.password}}))}
    catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
  // 微信凭据由服务端校验 新用户加入演示组织
  async phone(event){
    if(this.data.busy)return
    if(!event.detail.code)return this.setData({error:'请主动授权微信手机号，也可使用账号密码登录。'})
    this.setData({busy:true,error:''})
    try{await this.enter(await http.request('/auth/wechat/phone-login',{public:true,method:'POST',data:{code:await session.wxCode(),phoneCode:event.detail.code}}))}
    catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
  async wechat(){
    if(this.data.busy)return
    this.setData({busy:true,error:''})
    try{
      const result=await http.request('/auth/wechat/login',{public:true,method:'POST',data:{code:await session.wxCode()}})
      if(result.requiresBinding)this.setData({error:'微信尚未绑定，请先注册或用账号登录。'})
      else await this.enter(result)
    }catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
})
