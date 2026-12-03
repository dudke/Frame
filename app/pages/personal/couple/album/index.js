const http = require('../../../../services/request');
const session = require('../../../../services/session');
const dates = require('../../../../services/couple-dates');
const base = '/personal/couple';
Page({
    data: {month:dates.today().slice(0,7),selected:dates.today(),weekdays:['日','一','二','三','四','五','六'],cells:[],items:[],selectedItems:[],loading:false,error:'',detail:null},
    onLoad(options) {
        // 兼容旧入口的胶囊链接，回忆册本身始终为只读月历。
        if(options.tab==='capsule') { this.redirected=true; const query=['mode','id'].filter(k=>options[k]).map(k=>k+'='+encodeURIComponent(options[k])).join('&'); wx.redirectTo({url:'/pages/personal/couple/capsule/index'+(query?'?'+query:'')}); return; }
        this.render();
    },
    onShow() { if(!this.redirected && session.guard('couple:read'))this.load(); },
    onUnload() {this.disposed=true;},
    async load() {
        const revision=this.revision=(this.revision||0)+1, month=this.data.month;
        this.detailRevision=(this.detailRevision||0)+1;
        this.setData({loading:true,error:'',items:[],selectedItems:[],detail:null});this.render();
        const days=dates.month(month).filter(x=>x.date),from=days[0].date,until=days[days.length-1].date;
        try {
            let cursor='',items=[];
            do {
                const result=await http.request(base+'/memory-calendar?'+http.query({from,until,cursor:cursor||undefined}));
                if(this.disposed||revision!==this.revision)return;
                items=items.concat(result.items);cursor=result.nextCursor||'';
            } while(cursor);
            this.setData({items});this.render();
        }catch(e){if(!this.disposed&&revision===this.revision)this.setData({error:e.message||'读取失败'});}
        finally{if(!this.disposed&&revision===this.revision)this.setData({loading:false});}
    },
    render() {
        const {items,selected}=this.data;
        const matches=date=>items.filter(x=>date && x.date<=date && x.endDate>=date);
        const cells=dates.month(this.data.month).map(cell=>{const records=matches(cell.date);return {...cell,selected:cell.date===selected,today:cell.date===dates.today(),mine:records.some(x=>x.mine),partner:records.some(x=>!x.mine)};});
        this.setData({cells,selectedItems:matches(selected).map((x,i)=>({...x,key:x.id+'-'+x.occasion+'-'+i}))});
    },
    changeMonth(value) {if(value<'1901-01'||value>'2099-12')return;this.setData({month:value,selected:value===dates.today().slice(0,7)?dates.today():value+'-01',detail:null});this.load();},
    month(e) {this.changeMonth(dates.shiftMonth(this.data.month,Number(e.currentTarget.dataset.step)));},
    chooseMonth(e) {this.changeMonth(e.detail.value.slice(0,7));},
    day(e) {const selected=e.currentTarget.dataset.date;if(!selected)return;this.setData({selected,detail:null});this.detailRevision=(this.detailRevision||0)+1;this.render();},
    async view(e) {
        const id=e.currentTarget.dataset.id;
        const item=this.data.items.find(row=>row.id===id);
        const group={anniversary:"calendar",birthday:"calendar",event:"calendar",wish:"plans",gift:"plans",capsule:"capsule"}[item?.kind];
        if(group){wx.navigateTo({url:"/pages/personal/couple/"+group+"/index?mode=detail&tab="+item.kind+"&id="+encodeURIComponent(id)});return;}
        const revision=this.detailRevision=(this.detailRevision||0)+1;
        try{const detail=await http.request(base+'/records/'+encodeURIComponent(id));if(!this.disposed&&revision===this.detailRevision)this.setData({detail});}
        catch(e){if(!this.disposed&&revision===this.detailRevision)this.setData({error:e.message});}
    },
    closeDetail() {this.detailRevision=(this.detailRevision||0)+1;this.setData({detail:null});}
});
