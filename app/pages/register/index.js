const http = require('../../services/request')
const authError = require('../../services/auth-error')
Page({
  data: { signup:{userName:'',displayName:'',phone:'',password:'',confirm:'',code:''},challengeId:'',remaining:0,sending:false,registration:null,registrationLoading:false,registrationError:'',busy:false,error:'',success:'' },
  onLoad(){this.loadRegistrationSettings()},
  onUnload(){clearInterval(this.codeTimer)},
  async loadRegistrationSettings(){
    if(this.data.registrationLoading)return
    this.setData({registrationLoading:true,registrationError:''})
    try{
      const registration=await http.request('/auth/registration-settings',{public:true})
      if(!registration||typeof registration.demoRegistrationEnabled!=='boolean')throw new Error('注册配置接口返回格式不正确')
      this.setData({registration})
    }catch(error){this.setData({registrationError:'读取注册配置失败：'+authError(error)})}
    finally{this.setData({registrationLoading:false})}
  },
  back(){if(!this.data.busy&&!this.data.sending)wx.redirectTo({url:'/pages/login/index'})},
  signupInput(event){
    const field=event.currentTarget.dataset.field
    if(field==='phone'){clearInterval(this.codeTimer);this.setData({challengeId:'',remaining:0,'signup.code':''})}
    this.setData({['signup.'+field]:event.detail.value,error:''})
  },
  async sendCode(){
    if(this.data.sending||this.data.remaining||this.data.busy||!this.data.registration||!this.data.registration.demoRegistrationEnabled)return
    const phone=this.data.signup.phone.trim()
    if(!phone)return this.setData({error:'请先填写手机号'})
    this.setData({sending:true,error:''})
    try{
      const result=await http.request('/auth/phone-code',{public:true,method:'POST',data:{phone,purpose:'demo-register'}})
      if(this.data.signup.phone.trim()!==phone)return
      this.setData({challengeId:result.challengeId,remaining:result.retryAfterSeconds,success:'验证码已受理'})
      clearInterval(this.codeTimer)
      this.codeTimer=setInterval(()=>{const remaining=Math.max(0,this.data.remaining-1);this.setData({remaining});if(!remaining)clearInterval(this.codeTimer)},1000)
    }catch(error){this.setData({error:authError(error)})}finally{this.setData({sending:false})}
  },
  async register(){
    if(this.data.busy||this.data.sending||!this.data.registration||!this.data.registration.demoRegistrationEnabled)return
    const form=this.data.signup
    if(!form.userName.trim()||!form.displayName.trim()||!form.phone.trim())return this.setData({error:'请完整填写账号、显示名称和手机号'})
    if(!form.password||form.password!==form.confirm)return this.setData({error:'请填写密码并确保两次密码一致'})
    if(!this.data.challengeId||!form.code.trim())return this.setData({error:'请获取并填写手机验证码'})
    this.setData({busy:true,error:'',success:''})
    try{
      await http.request('/auth/register',{public:true,method:'POST',data:{userName:form.userName.trim(),displayName:form.displayName.trim(),phone:form.phone.trim(),password:form.password,challengeId:this.data.challengeId,code:form.code.trim()}})
      clearInterval(this.codeTimer)
      wx.redirectTo({url:'/pages/login/index?registered=1&userName='+encodeURIComponent(form.userName.trim())})
    }catch(error){this.setData({error:authError(error)})}finally{this.setData({busy:false})}
  },
})
