using API.Authentication.Services;
using API.Domains.Games.Entities;
using API.Domains.Games.Repositories;
using API.Domains.Games.Dtos;
using API.Domains.Personal.Repositories;
using API.Tools.Common;
namespace API.Domains.Games.Services;
/// <summary>在线五子棋业务服务</summary>
/// <param name="repository">数据仓储。</param>
/// <param name="current">当前用户。</param>
public sealed class GomokuOnlineService(GomokuOnlineRepository repository,CurrentUser current)
{
    private AccountFeatureRepository Store=>repository.Store;
    private async Task Permission(bool write=false){await current.RequireAsync("games-gomoku:read");if(write)await current.RequireAsync("games-gomoku:play");}
    /// <summary>在线五子棋：读取列表。</summary>
    /// <param name="page">页码。</param>
    /// <param name="size">每页条数。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> List(int page,int size){await Permission();return await repository.List(page,size);}
    public async Task<object> Invitations(){await Permission();return await repository.Invitations();}
    /// <summary>在线五子棋：读取详情。</summary>
    /// <param name="id">标识。</param>
    /// <returns>操作结果。</returns>
    public async Task<object> Get(long id){await Permission();return await repository.View(await repository.Get(id));}
    private async Task<object> Write(string request,string action,object input,Func<Task<long>> operation)
    {
        await Permission(true);
        // 与联系人写操作共用锁 避免移除/屏蔽联系人与落子交叉执行
        var id=await Store.Transaction("chat-v1:write",()=>Store.Command(request,"gomoku-online:"+action,input,operation));
        return await Get(id);
    }
    /// <summary>在线五子棋：发出邀请。</summary>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Invite(GomokuInviteInput input)=>Write(input.ClientRequestId,"invite",input,async()=>{
        await repository.Eligible(input.TargetUserId);
        if(await repository.Exists(input.TargetUserId))throw new BusinessException("与该好友已有邀请或进行中的对局");
        var row=new GomokuMatch{OwnerUserId=Store.Actor,OpponentId=input.TargetUserId};await Store.Insert(row);return row.Id;
    });
    /// <summary>在线五子棋：接受或拒绝对局邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Respond(long id,GomokuRespondInput input)=>Write(input.ClientRequestId,"respond:"+id,input,async()=>{
        var row=await repository.Get(id);AccountFeatureRepository.Check(row,input.Version);
        if(row.OpponentId!=Store.Actor||row.Status!="pending"||row.ExpiresAt<=DateTime.UtcNow)throw new BusinessException("邀请已失效或无权处理");
        if(input.Accept){await repository.Eligible(row.OwnerUserId);row.Status="active";row.StartedAt=DateTime.UtcNow;}else row.Status="declined";
        await Store.Save(row);return id;
    });
    /// <summary>在线五子棋：取消未开始的对局邀请。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Cancel(long id,GomokuActionInput input)=>Write(input.ClientRequestId,"cancel:"+id,input,async()=>{
        var row=await repository.Get(id);AccountFeatureRepository.Check(row,input.Version);
        if(row.OwnerUserId!=Store.Actor||row.Status!="pending")throw new BusinessException("邀请已失效或无权取消");
        row.Status="cancelled";await Store.Save(row);return id;
    });
    /// <summary>在线五子棋：校验回合并提交落子。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Move(long id,GomokuMoveInput input)=>Write(input.ClientRequestId,"move:"+id,input,async()=>{
        var row=await repository.Get(id);AccountFeatureRepository.Check(row,input.Version);
        if(row.Status!="active")throw new BusinessException("对局尚未开始或已结束");
        await repository.Eligible(row.OwnerUserId==Store.Actor?row.OpponentId:row.OwnerUserId);
        var cells=GameRulesGomoku.Cells(row.Cells);
        row.Winner=GameRulesGomoku.Place(cells,input.Index,row.OwnerUserId==Store.Actor?1:2);
        var steps=GameRulesGomoku.Steps(row.Cells) ?? (row.Moves==0?new List<GomokuStep>():null);
        steps?.Add(new GomokuStep(input.Index,(int)Math.Clamp((DateTime.UtcNow-row.StartedAt!.Value).TotalSeconds,0,31536000)));
        row.Cells=System.Text.Json.JsonSerializer.Serialize(new{cells,steps});row.LastIndex=input.Index;row.Moves++;
        if(row.Winner!=0||row.Moves==225){row.Status="finished";row.EndedAt=DateTime.UtcNow;await repository.Record(row);}
        await Store.Save(row);return id;
    });
    /// <summary>在线五子棋：认输并结束对局。</summary>
    /// <param name="id">标识。</param>
    /// <param name="input">请求数据。</param>
    /// <returns>操作结果。</returns>
    public Task<object> Resign(long id,GomokuActionInput input)=>Write(input.ClientRequestId,"resign:"+id,input,async()=>{
        var row=await repository.Get(id);AccountFeatureRepository.Check(row,input.Version);
        if(row.Status!="active")throw new BusinessException("对局尚未开始或已结束");
        row.Winner=row.OwnerUserId==Store.Actor?2:1;row.Status="finished";row.EndedAt=DateTime.UtcNow;await repository.Record(row);await Store.Save(row);return id;
    });
}
