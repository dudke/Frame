const i18n = require('../../services/i18n')
const { t } = i18n
const http = require('../../services/request')
const session = require('../../services/session')
const authError = require('../../services/auth-error')
Page({
  data: {userName:'',password:'',showPassword:false,busy:false,error:'',success:'',wechatLoading:false},
  onShow(){i18n.sync(this, '登录')},
  changeLanguage(event){i18n.select(this, event, '登录')},
  async onLoad(options = {}){
    if(options.registered)this.setData({userName:options.userName||'',success:t('注册成功，请登录')})
    if(http.getTokens()){try{await session.loadProfile();session.enter()}catch(error){this.setData({error:authError(error)})}}
  },
  register(){if(!this.data.busy&&!this.data.wechatLoading)wx.navigateTo({url:'/pages/register/index'})},
  async prepareWechat(){
    if(this.data.busy||this.data.wechatLoading)return
    this.setData({wechatLoading:true,error:''})
    try{
      const settings=await http.request('/auth/wechat/settings',{public:true})
      if(!settings||typeof settings.enabled!=='boolean')throw new Error(t('微信登录配置接口返回格式不正确'))
      if(!settings.enabled)throw new Error(t('服务器尚未启用微信登录，请管理员检查微信 AppId 和 AppSecret 配置'))
      await this.wechat()
    }catch(error){this.setData({error:t('微信登录失败：')+authError(error)})}
    finally{this.setData({wechatLoading:false})}
  },
  input(event){this.setData({[event.currentTarget.dataset.field]:event.detail.value})},
  togglePassword(){this.setData({showPassword:!this.data.showPassword})},
  async enter(result){http.setTokens(result);this.setData({password:''});await session.loadProfile();session.enter()},
  async login(){
    if(this.data.busy||this.data.wechatLoading)return
    if(!this.data.userName.trim()||!this.data.password)return this.setData({error:t('请填写账号和密码')})
    this.setData({busy:true,error:''})
    try{await this.enter(await http.request('/auth/login',{public:true,method:'POST',data:{clientType:'mini-program',userName:this.data.userName.trim(),password:this.data.password}}))}
    catch(error){this.setData({error:authError(error)})}finally{this.setData({busy:false})}
  },
  async wechat(){
    if(this.data.busy)return
    this.setData({busy:true,error:''})
    try{
      const result=await http.request('/auth/wechat/login',{public:true,method:'POST',data:{code:await session.wxCode()}})
      if(result.requiresBinding)this.setData({error:t('微信尚未绑定，请先用账号密码登录，再到设置中绑定当前微信。')})
      else await this.enter(result)
    }catch(error){this.setData({error:authError(error)})}finally{this.setData({busy:false})}
  },
})
