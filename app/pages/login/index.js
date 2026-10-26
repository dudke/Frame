const http = require('../../services/request')
const session = require('../../services/session')
const ui = require('../../services/ui')
Page({
  data: { userName:'',password:'',busy:false,error:'',wechatEnabled:false,phoneEnabled:false },
  async onLoad() {
    if(http.getTokens()){try{await session.loadProfile();session.enter();return}catch(error){this.setData({error:error.message})}}
    try{const settings=await http.request('/auth/wechat/settings',{public:true});this.setData({wechatEnabled:settings.enabled,phoneEnabled:settings.phoneEnabled})}
    catch(error){this.setData({error:'微信登录暂不可用，可使用账号密码登录。'})}
  },
  input(event){this.setData({[event.currentTarget.dataset.field]:event.detail.value})},
  async enter(result){http.setTokens(result);this.setData({password:''});await session.loadProfile();session.enter()},
  async login(){
    if(this.data.busy)return
    if(!this.data.userName.trim()||!this.data.password)return this.setData({error:'请填写账号和密码'})
    this.setData({busy:true,error:''})
    try{await this.enter(await http.request('/auth/login',{public:true,method:'POST',data:{clientType:'mini-program',userName:this.data.userName.trim(),password:this.data.password}}))}
    catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
  // 微信登录凭据和手机号授权凭据均交给服务端校验 未注册用户加入演示组织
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
      if(result.requiresBinding)this.setData({error:'首次注册请点击微信手机号一键注册登录；已有账号可登录后在设置中绑定微信。'})
      else await this.enter(result)
    }catch(error){ui.error(this,error)}finally{this.setData({busy:false})}
  },
})
