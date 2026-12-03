using API.Authentication.Services;
using API.Domains.Games.Entities;
using API.Domains.Games.Repositories;
using API.Domains.Games.Dtos;
using API.Domains.Personal.Repositories;
using API.Tools.Common;
namespace API.Domains.Games.Services;
/// <summary>联机对局使用同一事务锁处理邀请、先手协商、限时落子和结果归档。</summary>
public sealed class GomokuOnlineService(GomokuOnlineRepository repository, CurrentUser current)
{
    private AccountFeatureRepository Store => repository.Store;
    private async Task Permission(bool write = false) { await current.RequireAsync("games-gomoku:read"); if (write) await current.RequireAsync("games-gomoku:play"); }
    public async Task<object> List(int page, int size) { await Permission(); return await repository.List(page, size); }
    public async Task<object> Invitations() { await Permission(); return await repository.Invitations(); }
    public async Task<object> Notifications() { await Permission(); return await repository.Notifications(); }
    public async Task<object> Get(long id)
    {
        await Permission();
        // 截止时间以服务端为准；刷新或重新进入同样结算，客户端关页不能绕过超时。
        var row = await Store.Transaction("chat-v1:write", async () => {
            var match = await repository.Get(id);
            var room = GomokuRoomState.Read(match.Cells);
            if (await Resolve(match, room)) { Pack(match, room); await Store.Save(match); }
            return match;
        });
        return await repository.View(row);
    }
    private static void Pack(GomokuMatch row, GomokuRoomState room) => row.Cells = room.Pack(GameRulesGomoku.Cells(row.Cells), GameRulesGomoku.Steps(row.Cells));
    private static void Begin(GomokuMatch row, GomokuRoomState room, int first)
    {
        room.OwnerColor = first == 1 ? 1 : 2;
        row.Status = "active"; row.StartedAt = DateTime.UtcNow;
        room.ChoiceDeadline = null; room.TurnDeadline = row.StartedAt.Value.AddSeconds(room.ThinkSeconds);
        room.Message = "先手已确定，黑棋先行";
    }
    private async Task<bool> Resolve(GomokuMatch row, GomokuRoomState room, DateTime? timestamp = null)
    {
        var now = timestamp ?? DateTime.UtcNow;
        if (row.Status == "choosing" && room.ChoiceDeadline <= now)
        {
            var first = room.OwnerFirst ?? room.OpponentFirst;
            if (first.HasValue && (!room.OwnerFirst.HasValue || !room.OpponentFirst.HasValue || room.OwnerFirst == room.OpponentFirst))
            {
                await repository.Eligible(row.OwnerUserId == Store.Actor ? row.OpponentId : row.OwnerUserId);
                Begin(row, room, first.Value);
            }
            else RetryChoice(row, room, first.HasValue ? "双方先手选择不一致，请双方确认后重新选择" : "双方均未选择先手，请双方确认后重新选择");
            return true;
        }
        if (row.Status == "active" && room.TurnDeadline <= now)
        {
            row.Winner = row.Moves % 2 == 0 ? 2 : 1; row.Status = "finished"; row.EndedAt = room.TurnDeadline;
            room.Message = "思考时间已到，超时方判负";
            Pack(row, room); await repository.Record(row); return true;
        }
        return false;
    }
    private static void RetryChoice(GomokuMatch row, GomokuRoomState room, string message)
    {
        row.Status = "confirming"; room.ChoiceDeadline = null; room.OwnerConfirmed = false; room.OpponentConfirmed = false; room.Message = message;
    }
    private async Task<object> Write(string request, string action, object input, Func<Task<long>> operation)
    {
        await Permission(true);
        var id = await Store.Transaction("chat-v1:write", () => Store.Command(request, "gomoku-online:" + action, input, operation));
        return await Get(id);
    }
    public Task<object> Invite(GomokuInviteInput input) => Write(input.ClientRequestId, "invite", input, async () => {
        await repository.Eligible(input.TargetUserId);
        if (await repository.Exists(input.TargetUserId)) throw new BusinessException("与该好友已有邀请或进行中的对局");
        var row = new GomokuMatch { OwnerUserId = Store.Actor, OpponentId = input.TargetUserId, Cells = new GomokuRoomState { Setup = input.Setup }.Pack(new int[225], []) };
        await Store.Insert(row); return row.Id;
    });
    public Task<object> Respond(long id, GomokuRespondInput input) => Write(input.ClientRequestId, "respond:" + id, input, async () => {
        var row = await repository.Get(id); AccountFeatureRepository.Check(row, input.Version);
        if (row.OpponentId != Store.Actor || row.Status != "pending" || row.ExpiresAt <= DateTime.UtcNow) throw new BusinessException("邀请已失效或无权处理");
        if (input.Accept) {
            await repository.Eligible(row.OwnerUserId);
            var room = GomokuRoomState.Read(row.Cells);
            // 已发布客户端创建的旧邀请维持原规则；新邀请进入共用的准备流程。
            row.Status = room.Setup ? "ready" : "active";
            if (!room.Setup) row.StartedAt = DateTime.UtcNow;
        } else row.Status = "declined";
        await Store.Save(row); return id;
    });
    public Task<object> Cancel(long id, GomokuActionInput input) => Write(input.ClientRequestId, "cancel:" + id, input, async () => {
        var row = await repository.Get(id); AccountFeatureRepository.Check(row, input.Version);
        if (row.Status == "pending" ? row.OwnerUserId != Store.Actor : row.Status is not ("ready" or "choosing" or "confirming")) throw new BusinessException("当前对局不能取消");
        row.Status = "cancelled"; await Store.Save(row); return id;
    });
    public Task<object> Setup(long id, string action, GomokuSetupInput input) => Write(input.ClientRequestId, action + ":" + id, input, async () => {
        var row = await repository.Get(id); var room = GomokuRoomState.Read(row.Cells);
        if (await Resolve(row, room)) { Pack(row, room); await Store.Save(row); return id; }
        // 双方对同轮次分别选择/确认可合并，轮次号拒绝迟到的上一轮命令。
        if (action is "choose" or "confirm") {
            if (input.Round != room.Round) throw new BusinessException("先手选择轮次已变化，请刷新后重试", HttpStatusCode.Conflict);
        } else AccountFeatureRepository.Check(row, input.Version);
        await repository.Eligible(row.OwnerUserId == Store.Actor ? row.OpponentId : row.OwnerUserId);
        var owner = row.OwnerUserId == Store.Actor;
        switch (action)
        {
            case "settings":
                if (row.Status != "ready" || input.ThinkSeconds is null or < 10 or > 600) throw new BusinessException("请在准备阶段设置 10 至 600 秒的思考时间");
                room.ThinkSeconds = input.ThinkSeconds.Value; room.Message = "思考时间已调整为 " + room.ThinkSeconds + " 秒";
                break;
            case "start":
                if (row.Status != "ready" || input.Mode is not ("random" or "specified")) throw new BusinessException("对局状态或先手方式无效，请刷新后重试");
                if (input.Mode == "random") Begin(row, room, System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, 3));
                else { row.Status = "choosing"; room.Round++; room.OwnerFirst = null; room.OpponentFirst = null; room.ChoiceDeadline = DateTime.UtcNow.AddSeconds(10); room.Message = "请在十秒内选择哪一位玩家先行"; }
                break;
            case "choose":
                if (row.Status != "choosing" || input.First is not (1 or 2)) throw new BusinessException("本轮选择已结束，请读取最新状态");
                if (owner) room.OwnerFirst = input.First; else room.OpponentFirst = input.First;
                if (room.OwnerFirst.HasValue && room.OpponentFirst.HasValue) {
                    if (room.OwnerFirst == room.OpponentFirst) Begin(row, room, room.OwnerFirst.Value);
                    else RetryChoice(row, room, "双方先手选择不一致，请双方确认后重新选择");
                }
                break;
            case "confirm":
                if (row.Status != "confirming") throw new BusinessException("当前无需重新确认");
                if (owner) room.OwnerConfirmed = true; else room.OpponentConfirmed = true;
                if (room.OwnerConfirmed && room.OpponentConfirmed) {
                    row.Status = "choosing"; room.Round++; room.OwnerFirst = null; room.OpponentFirst = null; room.ChoiceDeadline = DateTime.UtcNow.AddSeconds(10); room.Message = "双方已确认，请重新选择先手";
                }
                break;
            default: throw new BusinessException("操作无效");
        }
        Pack(row, room); await Store.Save(row); return id;
    });
    public Task<object> Move(long id, GomokuMoveInput input) => Write(input.ClientRequestId, "move:" + id, input, async () => {
        var row = await repository.Get(id); var room = GomokuRoomState.Read(row.Cells);
        if (await Resolve(row, room)) { Pack(row, room); await Store.Save(row); return id; }
        AccountFeatureRepository.Check(row, input.Version);
        if (row.Status != "active") throw new BusinessException("对局尚未开始或已结束");
        await repository.Eligible(row.OwnerUserId == Store.Actor ? row.OpponentId : row.OwnerUserId);
        var cells = GameRulesGomoku.Cells(row.Cells);
        row.Winner = GameRulesGomoku.Place(cells, input.Index, row.OwnerUserId == Store.Actor ? room.OwnerColor : 3 - room.OwnerColor);
        var steps = GameRulesGomoku.Steps(row.Cells) ?? (row.Moves == 0 ? new List<GomokuStep>() : null);
        steps?.Add(new GomokuStep(input.Index, (int)Math.Clamp(room.ElapsedSeconds(row.StartedAt!.Value, DateTime.UtcNow), 0, 31536000)));
        if (room.Setup) room.TurnDeadline = DateTime.UtcNow.AddSeconds(room.ThinkSeconds);
        row.LastIndex = input.Index; row.Moves++;
        var finished = row.Winner != 0 || row.Moves == 225;
        if (finished)
        {
            row.Status = "finished"; row.EndedAt = DateTime.UtcNow;
            room.Message = "";
        }
        row.Cells = room.Pack(cells, steps);
        if (finished) await repository.Record(row);
        await Store.Save(row); return id;
    });
    public Task<object> RequestPause(long id, GomokuActionInput input) => ChangePause(id, "pause", input.Version, input.ClientRequestId, input, (row, room, _) =>
    {
        if (row.Status != "active" || room.PauseRequestedBy.HasValue) throw new BusinessException("当前不能申请暂停");
        room.PauseRequestedBy = row.OwnerUserId == Store.Actor ? 1 : 2;
        room.Message = "已申请暂停，等待对手答复";
    });

    public Task<object> RespondPause(long id, GomokuRespondInput input) => ChangePause(id, "pause-response", input.Version, input.ClientRequestId, input, (row, room, now) =>
    {
        var participant = row.OwnerUserId == Store.Actor ? 1 : 2;
        if (row.Status != "active" || !room.PauseRequestedBy.HasValue || room.PauseRequestedBy == participant)
            throw new BusinessException("没有可处理的暂停申请");
        room.PauseRequestedBy = null;
        room.Message = input.Accept ? "双方已同意暂停" : "暂停申请已被拒绝";
        if (!input.Accept) return;
        row.Status = "paused";
        room.PausedAt = now;
    });

    public Task<object> Resume(long id, GomokuActionInput input) => ChangePause(id, "resume", input.Version, input.ClientRequestId, input, (row, room, now) =>
    {
        if (row.Status != "paused" || room.PausedAt is not DateTime pausedAt) throw new BusinessException("对局尚未暂停");
        var pausedFor = now - pausedAt;
        room.PausedSeconds += pausedFor.TotalSeconds;
        room.TurnDeadline = room.TurnDeadline?.Add(pausedFor);
        room.PausedAt = null;
        row.Status = "active";
        room.Message = "对局已继续";
    });

    private Task<object> ChangePause(long id, string action, int version, string request, object input, Action<GomokuMatch, GomokuRoomState, DateTime> change) =>
        Write(request, action + ":" + id, input, async () =>
        {
            var row = await repository.Get(id);
            var room = GomokuRoomState.Read(row.Cells);
            await repository.Eligible(row.OwnerUserId == Store.Actor ? row.OpponentId : row.OwnerUserId);
            var now = DateTime.UtcNow;
            if (!await Resolve(row, room, now))
            {
                AccountFeatureRepository.Check(row, version);
                change(row, room, now);
            }
            Pack(row, room);
            await Store.Save(row);
            return id;
        });

    public Task<object> Resign(long id, GomokuActionInput input) => Write(input.ClientRequestId, "resign:" + id, input, async () => {
        var row = await repository.Get(id); var room = GomokuRoomState.Read(row.Cells);
        if (await Resolve(row, room)) { Pack(row, room); await Store.Save(row); return id; }
        AccountFeatureRepository.Check(row, input.Version);
        if (row.Status is not ("active" or "paused")) throw new BusinessException("对局尚未开始或已结束");
        row.Winner = row.OwnerUserId == Store.Actor ? 3 - room.OwnerColor : room.OwnerColor;
        row.Status = "finished"; row.EndedAt = DateTime.UtcNow;
        room.Message = "一方认输，对局已结束";
        Pack(row, room); await repository.Record(row); await Store.Save(row); return id;
    });
}
