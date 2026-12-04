const i18n = require('../../services/i18n')
const { t } = i18n
const session = require('../../services/session')
const http = require('../../services/request')
Page({
  data:{user:{},avatarData:'',error:'',allowOrganizationSelection:false,organizations:[],organizationName:'',switching:false,requiresCredentials:false,credentialName:'',credentialPassword:''},
  refresh(){getApp().globalData.personalProfile=null;return this.onShow()},
  async onShow(){
    i18n.sync(this, '我的')
    if(!session.guard())return
    if(this.unsubscribeNotices)this.unsubscribeNotices()
    this.unsubscribeNotices=require('../../services/notifications').subscribe(value=>this.setData({unread:value.unread}))
    void require('../../services/notifications').refresh()
    const tabBar=this.getTabBar&&this.getTabBar()
    if(tabBar)tabBar.sync('/pages/mine/index')
    let identity;try{identity=await session.loadProfile()}catch(error){this.setData({error:error.message});return}this.setData({allowOrganizationSelection:identity.allowAppOrganizationSelection,organizations:identity.organizations,organizationName:(identity.organizations.find(item=>item.id===identity.organizationId)||{}).name||'',requiresCredentials:identity.requiresCredentials})
    if(tabBar)tabBar.sync('/pages/mine/index')
    const local=getApp().globalData.personalProfile
    this.setData({user:getApp().globalData.profile.user,avatarData:local&&local.avatarData||'',error:''})
    if(local)return
    try{const profile=await http.request('/auth/profile');getApp().globalData.personalProfile=Object.assign({},profile);this.setData({avatarData:profile.avatarData||''})}
    catch(failure){this.setData({error:failure.message||t('头像读取失败，可进入个人资料重试')})}
  },
  async organization(event){
    if(this.data.switching)return
    const target=this.data.organizations[Number(event.detail.value)]
    if(!target||target.id===getApp().globalData.profile.organizationId)return
    const confirmation=await new Promise(resolve=>wx.showModal({title:t('切换组织'),content:t('确认进入“{0}”？页面将重新加载。',[target.name]),confirmText:t('确定'),cancelText:t('取消'),success:resolve,fail:()=>resolve({confirm:false})}))
    if(!confirmation.confirm)return
    this.setData({switching:true,error:''})
    try{const result=await http.request('/auth/switch-organization',{method:'POST',data:{organizationId:target.id}});require('../../services/files').clear();http.setTokens(result);getApp().globalData.activeModule='';await session.loadProfile();this.onShow()}
    catch(failure){this.setData({error:failure.message})}finally{this.setData({switching:false})}
  },
  credentialsInput(event){this.setData({[event.currentTarget.dataset.field]:event.detail.value})},
  async saveCredentials(){
    if(this.data.switching)return
    this.setData({switching:true,error:''})
    try{await http.request('/auth/credentials',{method:'PUT',data:{userName:this.data.credentialName,password:this.data.credentialPassword}});http.setTokens(null);wx.showModal({title:t('设置成功'),content:t('请使用新账号密码重新登录。'),showCancel:false,confirmText:t('确定'),success:()=>wx.reLaunch({url:'/pages/login/index'})})}
    catch(failure){this.setData({error:failure.message})}finally{this.setData({switching:false})}
  },
  open(event){wx.navigateTo({url:'/pages/'+event.currentTarget.dataset.page+'/index'})},
  onHide(){if(this.unsubscribeNotices)this.unsubscribeNotices();this.unsubscribeNotices=null},
  onUnload(){if(this.unsubscribeNotices)this.unsubscribeNotices()},
})
