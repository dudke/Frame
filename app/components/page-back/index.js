Component({
  properties: { home: { type: Boolean, value: false } },
  data: { label: '返回' },
  lifetimes: {
    attached() { this.setData({ label: getCurrentPages().length > 1 ? '返回' : '返回我的' }) }
  },
  methods: {
    refresh() {
      wx.showModal({title:'刷新页面',content:'刷新会重新加载页面，未保存的内容可能丢失。',success:result=>{
        if(!result.confirm)return
        const pages=getCurrentPages(), page=pages[pages.length-1]
        if(!page)return
        if(this.data.home && (page.route==='pages/dashboard/index'||page.route==='pages/mine/index')){
          if(typeof page.refresh==='function')page.refresh();else if(typeof page.onShow==='function')page.onShow()
          return
        }
        const query=Object.keys(page.options||{}).map(key=>encodeURIComponent(key)+'='+encodeURIComponent(page.options[key])).join('&')
        wx.redirectTo({url:'/'+page.route+(query?'?'+query:'')})
      }})
    },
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
