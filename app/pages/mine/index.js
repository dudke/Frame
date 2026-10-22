const session = require('../../services/session')
const http = require('../../services/request')
Page({
  data:{user:{},avatarData:'',error:''},
  async onShow(){
    if(!session.guard())return
    const local=getApp().globalData.personalProfile
    this.setData({user:getApp().globalData.profile.user,avatarData:local&&local.avatarData||'',error:''})
    if(local)return
    try{const profile=await http.request('/auth/profile');getApp().globalData.personalProfile=Object.assign({},profile);this.setData({avatarData:profile.avatarData||''})}
    catch(failure){this.setData({error:failure.message||'头像读取失败，可进入个人资料重试'})}
  },
  open(event){wx.navigateTo({url:'/pages/'+event.currentTarget.dataset.page+'/index'})},
})
