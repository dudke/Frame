const i18n = require('../../services/i18n')
const { t } = i18n
const http = require('../../services/request')
const authError = require('../../services/auth-error')
Page({
  data: { signup:{userName:'',displayName:'',phone:'',password:'',confirm:'',code:''},fieldErrors:{},challengeId:'',remaining:0,sending:false,codeFocus:false,registration:null,registrationLoading:false,registrationError:'',busy:false,error:'',success:'' },
  onLoad(){this.loadRegistrationSettings()},
  onShow(){i18n.sync(this, '注册服务');this.updatePasswordHint()},
  updatePasswordHint(){const settings=this.data.registration;if(settings)this.setData({passwordHint:t('密码 {0}–{1} 位',[settings.passwordMinLength,settings.passwordMaxLength])})},
  onUnload(){clearInterval(this.codeTimer)},
  async loadRegistrationSettings(){
    if(this.data.registrationLoading)return
    this.setData({registrationLoading:true,registrationError:''})
    try{
      const registration=await http.request('/auth/registration-settings',{public:true})
      if(!registration||typeof registration.demoRegistrationEnabled!=='boolean')throw new Error(t('注册配置接口返回格式不正确'))
      this.setData({registration})
      this.updatePasswordHint()
    }catch(error){this.setData({registrationError:t('读取注册配置失败：')+authError(error)})}
    finally{this.setData({registrationLoading:false})}
  },
  back(){if(!this.data.busy&&!this.data.sending)wx.redirectTo({url:'/pages/login/index'})},
  signupInput(event){
    const field=event.currentTarget.dataset.field
    if(field==='phone'){clearInterval(this.codeTimer);this.setData({challengeId:'',remaining:0,'signup.code':'','fieldErrors.code':'',success:'',codeFocus:false})}
    if(field==='password')this.setData({'fieldErrors.confirm':''})
    this.setData({['signup.'+field]:event.detail.value,['fieldErrors.'+field]:'',error:''})
  },
  showFailure(error,fallback=''){
    const message=authError(error)
    const fields=[]
    if(/手机号|phone|số điện thoại/i.test(message))fields.push('phone')
    else if(/验证码|verification code|mã xác minh/i.test(message))fields.push('code')
    else if(/密码|password|mật khẩu/i.test(message))fields.push('password')
    else if(/账号或显示名称/.test(message))fields.push('userName','displayName')
    else if(/显示名称|display name|tên hiển thị/i.test(message))fields.push('displayName')
    else if(/登录账号|用户名|账号.*(?:已存在|格式)|username|login account|tên tài khoản/i.test(message))fields.push('userName')
    else if(fallback)fields.push(fallback)
    const update={error:fields.length?'':message}
    fields.forEach(field=>{update['fieldErrors.'+field]=message})
    if(fields.includes('code'))update.success=''
    this.setData(update)
  },
  codeBlur(){this.setData({codeFocus:false})},
  async sendCode(){
    if(this.data.sending||this.data.remaining||this.data.busy||!this.data.registration||!this.data.registration.demoRegistrationEnabled)return
    const phone=this.data.signup.phone.trim()
    if(!phone)return this.setData({'fieldErrors.phone':t('请输入手机号'),error:''})
    this.setData({sending:true,error:'','fieldErrors.phone':'','fieldErrors.code':'',success:'',codeFocus:false})
    try{
      const result=await http.request('/auth/phone-code',{public:true,method:'POST',data:{phone,purpose:'demo-register'}})
      if(this.data.signup.phone.trim()!==phone)return
      this.setData({challengeId:result.challengeId,remaining:result.retryAfterSeconds,success:t('验证码已受理'),codeFocus:true})
      clearInterval(this.codeTimer)
      this.codeTimer=setInterval(()=>{const remaining=Math.max(0,this.data.remaining-1);this.setData({remaining});if(!remaining)clearInterval(this.codeTimer)},1000)
    }catch(error){this.showFailure(error,'code')}finally{this.setData({sending:false})}
  },
  async register(){
    if(this.data.busy||this.data.sending||!this.data.registration||!this.data.registration.demoRegistrationEnabled)return
    const form=this.data.signup
    const fieldErrors={}
    if(!form.userName.trim())fieldErrors.userName=t('请输入登录账号')
    if(!form.displayName.trim())fieldErrors.displayName=t('请输入显示名称')
    if(!form.phone.trim())fieldErrors.phone=t('请输入手机号')
    if(!form.password)fieldErrors.password=t('请输入密码')
    else if(form.password.length<this.data.registration.passwordMinLength||form.password.length>this.data.registration.passwordMaxLength)fieldErrors.password=t('密码长度应为 {0}–{1} 位',[this.data.registration.passwordMinLength,this.data.registration.passwordMaxLength])
    if(!form.confirm)fieldErrors.confirm=t('请再次输入密码')
    else if(form.password!==form.confirm)fieldErrors.confirm=t('两次输入的密码不一致')
    if(!this.data.challengeId)fieldErrors.code=t('请先获取手机验证码')
    else if(!form.code.trim())fieldErrors.code=t('请输入手机验证码')
    this.setData({fieldErrors,error:''})
    if(Object.keys(fieldErrors).length)return
    this.setData({busy:true,success:''})
    try{
      await http.request('/auth/register',{public:true,method:'POST',data:{userName:form.userName.trim(),displayName:form.displayName.trim(),phone:form.phone.trim(),password:form.password,challengeId:this.data.challengeId,code:form.code.trim()}})
      clearInterval(this.codeTimer)
      wx.redirectTo({url:'/pages/login/index?registered=1&userName='+encodeURIComponent(form.userName.trim())})
    }catch(error){this.showFailure(error)}finally{this.setData({busy:false})}
  },
})
