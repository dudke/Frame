Component({
  properties: { home: { type: Boolean, value: false } },
  data: { label: '返回' },
  lifetimes: {
    attached() { this.setData({ label: getCurrentPages().length > 1 ? '返回' : '返回我的' }) }
  },
  methods: {
    back() {
      if(this.navigating)return
      this.navigating=true
      const fallback=()=>{
        const http=require('../../services/request')
        if(http.getTokens())wx.switchTab({url:'/pages/mine/index',complete:()=>{this.navigating=false}})
        else wx.reLaunch({url:'/pages/login/index',complete:()=>{this.navigating=false}})
      }
      // 扫码直达没有上一页时回到账号首页
      if(getCurrentPages().length>1)wx.navigateBack({delta:1,success:()=>{this.navigating=false},fail:fallback})
      else fallback()
    }
  }
})
