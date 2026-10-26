Component({
  data:{selected:0,tabs:[{path:'/pages/dashboard/index',text:'空间',icon:'⌂'},{path:'/pages/mine/index',text:'我的',icon:'◉'}]},
  pageLifetimes:{show(){const pages=getCurrentPages();const route=pages.length?'/'+pages[pages.length-1].route:'';this.setData({selected:route==='/pages/mine/index'?1:0})}},
  methods:{select(event){const index=Number(event.currentTarget.dataset.index);const tab=this.data.tabs[index];if(!tab)return;wx.switchTab({url:tab.path,success:()=>this.setData({selected:index})})}},
})
