// 页面路由 /personal/couple/album
// 页面路由 /personal/couple/calendar
// 页面路由 /personal/couple/capsule
// 页面路由 /personal/couple/plans
// 页面路由 /personal/couple/home
// 页面路由 /personal/couple/profile
// 页面路由 /personal/couple/period
// 页面路由 /personal/couple/question
// 页面路由 /personal/couple/reminders
using System.Globalization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Cryptography;
using System.Text.Json;
using API.Authentication.Repositories;
using API.Authentication.Services;
using API.Domains.Personal.Couple.Dtos;
using API.Domains.Personal.Couple.Entities;
using API.Domains.Personal.Couple.Repositories;
using API.Domains.Configuration.Services;
using API.Infrastructure;
using API.Tools.Common;

namespace API.Domains.Personal.Couple.Services;

/// <summary>
/// 情侣空间业务 所有读写在关系锁内重新验证分享与归属
/// </summary>
/// <param name="repository">仓储</param>
/// <param name="current">身份</param>
/// <param name="identity">用户目录</param>
/// <param name="storage">私有文件</param>

/// <param name="configuration">调度配置</param>
/// <param name="hub">认证会话通知推送。</param>
/// <param name="logger">持久化通知推送失败日志。</param>
/// <param name="auth">敏感关系操作的账号密码验证。</param>
public sealed partial class CoupleService(CoupleRepository repository, CurrentUser current, IdentityRepository identity, API.Domains.Personal.Repositories.PersonalFileRepository storage,
    IConfiguration configuration, IHubContext<NotificationHub> hub, ILogger<CoupleService> logger, AuthService auth)
{
    private readonly Dictionary<long, string> creatorNames = [];
    private async Task<string> CreatorName(long? id)
    {
        if (id is not long userId) return "历史账号";
        if (!creatorNames.TryGetValue(userId, out var name)) creatorNames[userId] = name = (await identity.AccountAsync(userId))?.DisplayName ?? "历史账号";
        return name;
    }
    /// <summary>
    /// 读取业务内容
    /// </summary>
    /// <param name="row">记录</param>
    /// <returns>业务内容</returns>
    public static CoupleInput Content(CoupleRecord row) => JsonSerializer.Deserialize<CoupleInput>(row.Payload)!;
    /// <summary>
    /// 当前组织有效关系
    /// </summary>
    /// <returns>关系或空</returns>
    private Task<CoupleRelationship?> Active() => repository.Query<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" && (x.FirstUserId == current.Id || x.SecondUserId == current.Id)).FirstAsync()!;
    /// <summary>
    /// 验证账号及当前组织成员
    /// </summary>
    /// <param name="id">用户</param>
    /// <returns>是否有效</returns>
    private async Task<bool> Member(long id)
    {
        var account = await identity.AccountAsync(id);
        return account is { Enabled: true, IsDeleted: false };
    }
    /// <summary>
    /// 另一方账号
    /// </summary>
    /// <param name="pair">关系</param>
    /// <returns>标识</returns>
    private long Partner(CoupleRelationship pair) => pair.FirstUserId == current.Id ? pair.SecondUserId : pair.FirstUserId;
    /// <summary>
    /// 校验幂等来源
    /// </summary>
    /// <param name="key">请求键</param>
    /// <param name="source">来源</param>
    /// <returns>规范请求标识</returns>
    private static string RequestKey(string key, string source)
    {
        if (!Guid.TryParseExact(key, "D", out var request) || source is not ("web" or "app" or "api")) throw new BusinessException("请求标识或来源无效");
        return request.ToString("D");
    }
    /// <summary>
    /// 最小用户选项 不泄露档案字段
    /// </summary>
    /// <param name="keyword">搜索</param>
    /// <returns>选项</returns>
    public async Task<object> Users(string keyword) => await identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, keyword);
    /// <summary>通知轮询只读取待接受邀请摘要，不加载头像和共享空间内容。</summary>
    public Task<object> Invitations() => repository.Invitations(current.Id);
    /// <summary>
    /// 读取本人关系和定向邀请 不返回其他组织关系详情
    /// </summary>
    /// <param name="partnerDetails">是否读取当前伙伴主动共享的个人档案。</param>
    /// <returns>首页关系</returns>
    public Task<object> Home(bool partnerDetails = false) => repository.Locked<object>(async () =>
    {
        var pair = await repository.Db.Queryable<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" && (x.FirstUserId == current.Id || x.SecondUserId == current.Id)).FirstAsync();
        if (partnerDetails)
        {
            var profile = pair is null ? null : await SharedPartnerProfile(pair);
            return new { userId = current.Id.ToString(), pair = pair is null ? null : await PairView(pair), partnerProfile = profile };
        }
        var invites = await repository.Query<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "pending" && x.ExpiresAt > DateTime.UtcNow
            && (x.FirstUserId == current.Id || x.SecondUserId == current.Id)).ToListAsync();
        var invitations = new List<object>();
        foreach (var invite in invites) invitations.Add(await PairView(invite));
        var self = await identity.AccountAsync(current.Id);
        return new { userId = current.Id.ToString(), selfName = self?.DisplayName ?? "", selfAvatar = self?.AvatarData ?? "", pair = pair is null ? null : await PairView(pair), invites = invitations, schedulerEnabled = configuration.GetValue<bool>("Infrastructure:Scheduler:Enabled") };
    });
    private async Task<object?> SharedPartnerProfile(CoupleRelationship pair)
    {
        var partnerId = Partner(pair);
        if (!await Member(partnerId)) return null;
        var row = await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && x.Kind == "profile"
            && x.CoupleId == pair.Id && x.CreatedByUserId == partnerId).FirstAsync();
        if (row is null) return null;
        await repository.LoadContent(new[] { row });
        if (!CouplePolicy.Visible(row) || !CouplePolicy.Body(row)) return null;
        var profile = CouplePolicy.Project(row, false);
        return new { profile.Taste, profile.Avoid, profile.Allergies, profile.Clothing, profile.Shoe, profile.Preferences, profile.GiftClues, profile.Notes, profile.EyeRecords };
    }
    /// <summary>
    /// 有效当前组织关系读取账号显示名与头像 不返回其他私人资料
    /// </summary>
    /// <param name="pair">关系</param>
    /// <returns>关系投影</returns>
    private async Task<object> PairView(CoupleRelationship pair)
    {
        var first = await identity.AccountAsync(pair.FirstUserId);
        var second = await identity.AccountAsync(pair.SecondUserId);
        var participant = (pair.Status is "active" or "ended") && (pair.FirstUserId == current.Id || pair.SecondUserId == current.Id);
        var firstAvatar = (pair.FirstUserId == current.Id || participant && await Member(pair.FirstUserId)) ? first?.AvatarData ?? "" : "";
        var secondAvatar = (pair.SecondUserId == current.Id || participant && await Member(pair.SecondUserId)) ? second?.AvatarData ?? "" : "";
        return new { id = pair.Id.ToString(), firstUserId = pair.FirstUserId.ToString(), secondUserId = pair.SecondUserId.ToString(),
            firstName = first?.DisplayName ?? "", secondName = second?.DisplayName ?? "", firstAvatar, secondAvatar,
            partnerNickname = pair.FirstUserId == current.Id ? pair.FirstPartnerNickname : pair.SecondPartnerNickname, pair.Status, pair.TogetherDate, pair.ExpiresAt, pair.TimeZone, pair.AcceptedAt, organizationId = pair.OrganizationId?.ToString() };
    }
    /// <summary>
    /// 创建七天有效定向邀请 同向请求复用 反向邀请仍要求显式接受
    /// </summary>
    /// <param name="input">邀请</param>
    /// <returns>邀请</returns>
    public Task<object> Invite(CoupleInviteInput input) => repository.Locked<object>(async () =>
    {
        input.ClientRequestId = RequestKey(input.ClientRequestId, input.Source); var date = CoupleDates.Parse(input.TogetherDate);
        TimeZoneInfo zone; try { zone = JobTimeZone.Resolve(input.TimeZone); } catch { throw new BusinessException("时区无效"); }
        if (date > DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone))) throw new BusinessException("在一起日期不能晚于今天");
        var previous = await repository.Query<CoupleRelationship>().Where(x => x.FirstUserId == current.Id && x.ClientRequestId == input.ClientRequestId).FirstAsync();
        if (previous is not null)
        {
            if (previous.SecondUserId != input.UserId || previous.TogetherDate != input.TogetherDate || previous.Source != input.Source || previous.TimeZone != input.TimeZone) throw new BusinessException("请求标识已用于其他内容");
            return previous;
        }
        var target = await identity.AccountAsync(input.UserId);
        if (input.UserId == current.Id || target is not { Enabled: true, IsDeleted: false } || !(await identity.SearchSharedParticipantsAsync(current.Id, current.IsAdministrator, target.UserName, true)).Any(x => x.Id == input.UserId.ToString())) throw new BusinessException("请选择可邀请范围内的有效账号");
        if (await repository.Db.Queryable<CoupleRelationship>().Where(x => x.Status == "active" && !x.IsDeleted
            && (x.FirstUserId == current.Id || x.SecondUserId == current.Id || x.FirstUserId == input.UserId || x.SecondUserId == input.UserId)).AnyAsync()) throw new BusinessException("账号已有有效情侣关系");
        var pending = await repository.Db.Queryable<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "pending" && x.ExpiresAt > DateTime.UtcNow
            && (x.FirstUserId == current.Id || x.SecondUserId == current.Id || x.FirstUserId == input.UserId || x.SecondUserId == input.UserId)).ToListAsync();
        var same = pending.FirstOrDefault(x => x.FirstUserId == current.Id && x.SecondUserId == input.UserId);
        if (same is not null) return same;
        if (pending.Count > 0) throw new BusinessException("存在待处理邀请 请先接受或撤销");
        var row = new CoupleRelationship { FirstUserId = current.Id, SecondUserId = input.UserId, TogetherDate = input.TogetherDate,
            ClientRequestId = input.ClientRequestId, Source = input.Source, ExpiresAt = DateTime.UtcNow.AddDays(7), TimeZone = input.TimeZone };
        await repository.Save(row, true); return row;
    });
    /// <summary>
    /// 接受 撤销或解绑 状态机使重试不重复创建关系
    /// </summary>
    /// <param name="id">关系</param>
    /// <param name="input">当前账号密码</param>
    /// <returns>状态</returns>
    public async Task<object> Unbind(long id, CoupleUnbindInput input)
    {
        // 验证在关系事务外提交，避免错误密码的失败计数被回滚。
        await auth.ConfirmPasswordAsync(input.Password);
        return await ChangeRelationship(id, "unbind");
    }
    public Task<object> Relationship(long id, string action, CoupleActionInput? input = null)
    {
        if (action is not ("accept" or "revoke")) throw new BusinessException("无效关系动作");
        return ChangeRelationship(id, action, input);
    }
    private Task<object> ChangeRelationship(long id, string action, CoupleActionInput? input = null) => repository.Locked<object>(async () =>
    {
        var query = action == "unbind" ? repository.Db.Queryable<CoupleRelationship>() : repository.Query<CoupleRelationship>();
        var row = await query.Where(x => x.Id == id && !x.IsDeleted && (x.FirstUserId == current.Id || x.SecondUserId == current.Id)).FirstAsync()
            ?? throw new BusinessException("关系不存在");
        if (action == "accept")
        {
            if (input is null) throw new BusinessException("请求标识或来源无效");
            input.ClientRequestId = RequestKey(input.ClientRequestId, input.Source);
            if (row.SecondUserId != current.Id) throw new BusinessException("仅受邀人可以接受");
            if (await repository.Db.Queryable<CoupleRelationship>().Where(x => x.Id != id && x.SecondUserId == current.Id && x.AcceptedRequestId == input.ClientRequestId).AnyAsync()) throw new BusinessException("请求标识已用于其他内容");
            if (row.Status == "active") return row;
            if (row.Status != "pending" || row.ExpiresAt <= DateTime.UtcNow || !await Member(row.FirstUserId) || !await Member(row.SecondUserId)) throw new BusinessException("邀请已失效");
            if (await repository.Db.Queryable<CoupleRelationship>().Where(x => !x.IsDeleted && x.Status == "active" &&
                (x.FirstUserId == row.FirstUserId || x.SecondUserId == row.FirstUserId || x.FirstUserId == row.SecondUserId || x.SecondUserId == row.SecondUserId)).AnyAsync()) throw new BusinessException("账号已有有效情侣关系");
            row.Status = "active"; row.AcceptedRequestId = input.ClientRequestId; row.AcceptedSource = input.Source;
            row.AcceptedAt = DateTime.UtcNow;
        }
        else if (action == "revoke")
        {
            if (row.Status == "revoked") return row;
            if (row.Status != "pending") throw new BusinessException("只能撤销待处理邀请");
            row.Status = "revoked";
        }
        else if (action == "unbind")
        {
            if (row.Status == "ended") return row;
            if (row.Status != "active") throw new BusinessException("关系不是绑定状态");
            await repository.EndRelationship(id); row.Status = "ended"; return await PairView(row);
        }
        else throw new BusinessException("无效关系动作");
        await repository.Save(row, false); return row;
    });
    /// <summary>
    /// 双方均可更正在一起日期 重复设置相同日期无额外副作用
    /// </summary>
    /// <param name="id">关系</param>
    /// <param name="input">日期与来源</param>
    /// <returns>关系</returns>
    public Task<object> Together(long id, CoupleInviteInput input) => repository.Locked<object>(async () =>
    {
        input.ClientRequestId = RequestKey(input.ClientRequestId, input.Source);
        var pair = await Active(); if (pair is null || pair.Id != id) throw new BusinessException("关系不存在");
        if (CoupleDates.Parse(input.TogetherDate) > DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JobTimeZone.Resolve(input.TimeZone)))) throw new BusinessException("在一起日期不能晚于今天");
        pair.TimeZone = input.TimeZone;
        if (input.PartnerNickname is not null) { if (pair.FirstUserId == current.Id) pair.FirstPartnerNickname = input.PartnerNickname.Trim(); else pair.SecondPartnerNickname = input.PartnerNickname.Trim(); }
        pair.TogetherDate = input.TogetherDate; await repository.Save(pair, false); return pair;
    });
    /// <summary>
    /// 按记录原属空间核对参与关系 列表复用本次事务内批量读取的结果
    /// </summary>
    /// <param name="row">记录</param>
    /// <param name="relationships">可选的已核验关系集合</param>
    /// <returns>有效原空间关系</returns>
    private async Task<CoupleRelationship?> RecordRelationship(CoupleRecord row, IReadOnlyDictionary<long, CoupleRelationship>? relationships = null)
        => row.CoupleId == 0 ? null : relationships is not null ? relationships.GetValueOrDefault(row.CoupleId)
            : await repository.Query<CoupleRelationship>().Where(x => x.Id == row.CoupleId && !x.IsDeleted && (x.Status == "active" || x.Status == "ended")).FirstAsync();
    private async Task<bool> Readable(CoupleRecord row, IReadOnlyDictionary<long, CoupleRelationship>? relationships = null)
    {
        if (row.CreatedByUserId == current.Id && row.Visibility is "private" or "none") return true;
        var membership = await RecordRelationship(row, relationships);
        return membership != null && (row.CreatedByUserId == current.Id || row.Kind != "memo" && (row.Kind != "question" || row.Visibility == "shared") && CouplePolicy.Visible(row));
    }
    private async Task EnsureWritable(CoupleRecord row)
    {
        if(row.CreatedByUserId==current.Id && row.CoupleId == 0 && row.Visibility is "private" or "none")return;
        if (row.CoupleId != 0 && (await RecordRelationship(row))?.Status != "active")
            throw new BusinessException("没有该操作的权限", HttpStatusCode.Forbidden);
    }
    /// <summary>
    /// 读取受授权记录
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="write">是否写入</param>
    /// <returns>记录</returns>
    private async Task<CoupleRecord> Required(long id, bool write = false)
    {
        var row = await repository.Query<CoupleRecord>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (row is not null) await repository.LoadContent(new[] { row });
        if (row is null || !SupportedKind(row.Kind) || !await Readable(row) || write && row.CreatedByUserId != current.Id && !((row.Kind == "pregnancy" || row.Kind == "period") && row.CoupleId != 0)) throw new BusinessException("记录不存在或无权访问");
        if (write) await EnsureWritable(row);
        return row;
    }
    /// <summary>
    /// 返回最小分享投影 dates 不能返回标题 心情 备注或经量
    /// </summary>
    /// <param name="row">记录</param>
    /// <param name="memoryDate">回顾范围内的实际日期</param>
    /// <returns>安全内容</returns>
    /// <param name="loadedFiles">已加载的附件信息。</param>
    /// <param name="relationships">文件关联数据。</param>
    private async Task<object> View(CoupleRecord row, string? memoryDate = null, ILookup<long, CoupleFile>? loadedFiles = null,
        IReadOnlyDictionary<long, CoupleRelationship>? relationships = null)
    {
        var mine = row.CreatedByUserId == current.Id; var input = CouplePolicy.Project(row, mine);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JobTimeZone.Resolve(input.TimeZone)));
        var next = CoupleDates.Occurrences(row.Kind, input, today).FirstOrDefault(x => x >= today);
        IEnumerable<CoupleFile> files = row.Kind != "profile" && (mine || CouplePolicy.Body(row))
            ? loadedFiles?[row.Id] ?? await repository.Query<CoupleFile>().Where(x => !x.IsDeleted && x.RecordId == row.Id).ToListAsync() : [];
        if (!mine && row.Kind == "album") input.SelectedIds = [];
        return new { id = row.Id.ToString(), row.Kind, visibility = row.Kind == "question" ? row.Visibility : row.Kind == "period" ? "detail" : "shared", creatorId = row.CreatedByUserId.ToString(), creatorName = await CreatorName(row.CreatedByUserId), row.Revision, row.Lifecycle, mine, categoryName = await repository.CategoryName("couple_" + row.Kind + "_category", input.Category, row.CoupleId), readOnly = row.CoupleId != 0 && (await RecordRelationship(row, relationships))?.Status != "active", content = input, memoryDate, bodyAvailable = mine || CouplePolicy.Body(row), revealed = row.Kind == "gift" && CouplePolicy.Revealed(row),
            nextDate = next == default ? "" : next.ToString("yyyy-MM-dd"), remainingDays = next == default ? (int?)null : next.DayNumber - today.DayNumber,
            elapsedDays = input.Date.Length == 0 ? (int?)null : today.DayNumber - CoupleDates.Parse(input.Date).DayNumber + 1,
            files = files.Select(f => new { id = f.Id.ToString(), f.Name, f.Length }), createdAt = !mine && !CouplePolicy.Body(row) ? (DateTime?)null : row.CreatedAt,
            updatedAt = !mine && !CouplePolicy.Body(row) ? null : row.UpdatedAt };
    }
    /// <summary>
    /// 分页列表与首页复用权限过滤
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页条数</param>
    /// <param name="keyword">标题关键字</param>
    /// <param name="filters">公共标题条件</param>
    /// <returns>列表</returns>
    public Task<object> List(string kind, int page, int pageSize, string keyword, string? filters = null) => repository.Locked<object>(async () =>
    {
        var kinds = kind.Split(',').Distinct().ToArray();
        if (kinds.Length > 3 || kinds.Any(x => !SupportedKind(x))) throw new BusinessException("记录类型无效");
        if (page < 1 || pageSize < 1 || pageSize > Math.Min(100, current.Options.MaxPageSize) || page > int.MaxValue / pageSize || keyword.Length > 120) throw new BusinessException("分页或查询参数无效");
        FieldFilter[] conditions;
        try { conditions = string.IsNullOrEmpty(filters) ? [] : filters.Length > 8000 ? throw new JsonException() : JsonSerializer.Deserialize<FieldFilter[]>(filters, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
        catch (JsonException) { throw new BusinessException("查询条件无效"); }
        if (conditions.Length > Math.Min(20, current.Options.MaxFilterCount) || conditions.Any(x => x is null || x.Field is not ("title" or "date" or "visibility" or "category" or "status" or "creator") || x.Operator is not ("contains" or "eq" or "notContains" or "in" or "range" or "gte" or "lte") || x.Values is null
            || x.Values.Length == 0 || x.Values.Length > 20 || x.Values.Any(v => v is null || v.Length > 120))) throw new BusinessException("查询条件无效");
        var query = repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && kinds.Contains(x.Kind));
        // 创建人筛选转成账号白名单表达式，在数据库分页之前执行。
        foreach (var filter in conditions.Where(x => x.Field == "creator"))
        {
            if (filter.Operator != "eq" || filter.Values.Length != 1 || filter.Values[0] is not ("mine" or "partner")) throw new BusinessException("创建人筛选无效");
            var pair = filter.Values[0] == "partner" ? await Active() : null;
            var actorId = filter.Values[0] == "mine" ? current.Id : pair is null ? 0 : Partner(pair);
            var predicate = FieldCatalog.Predicate<CoupleRecord>(JsonSerializer.Serialize(new[] { new FieldFilter("createdByUserId", "eq", [actorId.ToString(CultureInfo.InvariantCulture)]) }),
                current.Options, definitions: [new FieldDefinition("createdByUserId", "创建人", "number", true, false)]);
            if (predicate is not null) query = query.Where(predicate);
        }
        conditions = conditions.Where(x => x.Field != "creator").ToArray();
        if (kind == "profile")
        {
            var pair = await Active(); var spaceId = pair?.Id ?? 0; var actorId = current.Id;
            query = query.Where(x => x.CreatedByUserId == actorId || spaceId != 0 && x.CoupleId == spaceId);
        }
        int? databaseTotal = null;
        var databasePaging = keyword.Length == 0 && conditions.Length == 0;
        if (databasePaging)
        {
            var actor = current.Id;
            var now = DateTime.UtcNow;
            // 无内容筛选时先按原空间及生命周期授权分页 避免装载全部历史正文
            query = query.Where(row => row.CreatedByUserId == actor && (row.Visibility == "private" || row.Visibility == "none")
                || SqlSugar.SqlFunc.Subqueryable<CoupleRelationship>().Where(pair => pair.Id == row.CoupleId && !pair.IsDeleted
                    && (pair.Status == "active" || pair.Status == "ended") && (pair.FirstUserId == actor || pair.SecondUserId == actor)).Any()
                && (row.CreatedByUserId == actor || (row.Kind != "question" || row.Visibility == "shared")
                    && (row.Kind != "capsule" || row.Lifecycle == "sealed")
                    && (row.Kind != "gift" || row.RevealedAt != null || SqlSugar.SqlFunc.Subqueryable<CoupleGiftContent>()
                        .Where(gift => gift.Id == row.Id && gift.RevealAtUtc != null && gift.RevealAtUtc <= now).Any())));
            databaseTotal = await query.CountAsync();
        }
        // 业务载荷不参与数据库模糊查询 防止 dates 投影通过关键字泄露私密内容
        var ordered = query.OrderBy(x => x.CreatedAt, SqlSugar.OrderByType.Desc).OrderBy(x => x.Id, SqlSugar.OrderByType.Desc);
        var rows = databasePaging ? await ordered.ToPageListAsync(page, pageSize) : await ordered.ToListAsync();
        await repository.LoadContent(rows);
        var relationshipIds = rows.Where(x => x.CoupleId != 0).Select(x => x.CoupleId).Distinct().ToArray();
        var relationships = relationshipIds.Length == 0 ? new Dictionary<long, CoupleRelationship>() : (await repository.Query<CoupleRelationship>()
            .Where(x => relationshipIds.Contains(x.Id) && !x.IsDeleted && (x.Status == "active" || x.Status == "ended")).ToListAsync()).ToDictionary(x => x.Id);
        var safeRows = new List<CoupleRecord>();
        foreach (var row in rows) if (await Readable(row, relationships)) safeRows.Add(row);
        rows = safeRows.Where(x => CouplePolicy.Project(x, x.CreatedByUserId == current.Id).Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var filter in conditions)
            rows = rows.Where(x =>
            {
                var content = CouplePolicy.Project(x, x.CreatedByUserId == current.Id);
                var value = filter.Field switch { "date" => content.Date.Length > 0 ? content.Date : DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(x.CreatedAt, JobTimeZone.Resolve(content.TimeZone))).ToString("yyyy-MM-dd"), "visibility" => x.Visibility, "category" => content.Category, "status" => content.Status, "creator" => x.CreatedByUserId == current.Id ? "mine" : "partner", _ => content.Title };
                if (filter.Operator == "range")
                {
                    if (filter.Field != "date" || filter.Values.Length != 2 || !DateTime.TryParse(filter.Values[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var from)
                        || !DateTime.TryParse(filter.Values[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var until) || until <= from)
                        throw new BusinessException("查询条件无效");
                    return DateOnly.TryParse(value, out var day) && day >= DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from.ToUniversalTime(), JobTimeZone.Resolve(content.TimeZone))) && day < DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(until.ToUniversalTime(), JobTimeZone.Resolve(content.TimeZone)));
                }
                if (filter.Operator is "gte" or "lte") { if (filter.Field != "date") throw new BusinessException("查询条件无效"); var boundary = CoupleDates.Parse(filter.Values[0]); return DateOnly.TryParse(value, out var date) && (filter.Operator == "gte" ? date >= boundary : date <= boundary); }
                return filter.Operator switch { "eq" or "in" => filter.Values.Contains(value, StringComparer.OrdinalIgnoreCase),
                    "notContains" => !value.Contains(filter.Values[0], StringComparison.OrdinalIgnoreCase), _ => value.Contains(filter.Values[0], StringComparison.OrdinalIgnoreCase) };
            }).ToList();
        var pageRows = databasePaging ? rows.ToArray() : rows.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        var fileIds = pageRows.Where(x => x.Kind != "profile" && (x.CreatedByUserId == current.Id || CouplePolicy.Body(x))).Select(x => x.Id).ToArray();
        // 保持原关系和正文可见性校验 只批量装载当前页可展示的附件
        var files = fileIds.Length == 0 ? new List<CoupleFile>() : await repository.Query<CoupleFile>().Where(x => !x.IsDeleted && fileIds.Contains(x.RecordId)).ToListAsync();
        var creatorIds = pageRows.Where(x => x.CreatedByUserId.HasValue).Select(x => x.CreatedByUserId!.Value).Distinct().ToArray();
        if (creatorIds.Length > 0) foreach (var creator in await repository.Db.Queryable<API.Domains.SystemManagement.Entities.User>()
            .Where(x => creatorIds.Contains(x.Id)).Select(x => new { x.Id, x.DisplayName }).ToListAsync()) creatorNames[creator.Id] = creator.DisplayName;
        var groupedFiles = files.ToLookup(x => x.RecordId);
        var items = new List<object>(); foreach (var row in pageRows) items.Add(await View(row, loadedFiles: groupedFiles, relationships: relationships));
        return new { items, total = databaseTotal ?? rows.Count, page, pageSize, hasOwnProfile = kind == "profile" && await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && x.Kind == "profile" && x.CreatedByUserId == current.Id).AnyAsync() };
    });
    /// <summary>
    /// 单条详情
    /// </summary>
    /// <param name="id">记录</param>
    /// <returns>安全内容</returns>
    public Task<object> Detail(long id) => repository.Locked(async () => await View(await Required(id)));
    /// <summary>
    /// 创建编辑记录 经期重叠校验在事务内执行
    /// </summary>
    /// <param name="kind">类型</param>
    /// <param name="id">已有标识</param>
    /// <param name="input">输入</param>
    /// <returns>内容</returns>
    public Task<object> Save(string kind, long? id, CoupleInput input) => repository.Locked<object>(async () =>
    {
        if (!SupportedKind(kind)) throw new BusinessException("记录类型无效");
        var existing = id is long existingId ? await Required(existingId, true) : null;
        if (existing is not null && (existing.Kind != kind || existing.Revision != input.Revision)) throw new BusinessException("记录已变更 请刷新后重试");
        if (kind == "profile")
        {
            input.Title = "";
            input.AvatarData ??= existing is null ? "" : Content(existing).AvatarData ?? "";
            AvatarImages.Validate(input.AvatarData);
        }
        else if (string.IsNullOrWhiteSpace(input.Title)) throw new BusinessException("请填写标题");
        input.ClientRequestId = RequestKey(input.ClientRequestId, input.Source);
        if (kind != "question") input.Visibility = kind == "period" ? "detail" : "shared";
        if (kind == "birthday") input.Annual = true;
        if (kind == "wish" && input.Status != "done") input.EndDate = "";
        if (kind is "profile" or "pregnancy") { input.Reminder = false; input.RemindBoth = false; }
        // 新增健康字段不改变其他类型以及默认周期旧请求的幂等指纹。
        var fingerprintContent = JsonSerializer.SerializeToNode(input)!.AsObject();
        if (kind != "profile") fingerprintContent.Remove(nameof(CoupleInput.AvatarData));
        if (kind != "profile" || input.EyeRecords.Length == 0) fingerprintContent.Remove(nameof(CoupleInput.EyeRecords));
        if (kind != "period" || input.CycleLength == 28) fingerprintContent.Remove(nameof(CoupleInput.CycleLength));
        if (kind != "pregnancy")
        {
            fingerprintContent.Remove(nameof(CoupleInput.PregnancyWeek));
            fingerprintContent.Remove(nameof(CoupleInput.PregnancyId));
        }
        var fingerprint = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fingerprintContent.ToJsonString())));
        if (id is null)
        {
            var retry = await repository.Query<CoupleRecord>().Where(x => x.CreatedByUserId == current.Id && x.ClientRequestId == input.ClientRequestId).FirstAsync();
            if (retry is not null)
            {
            await repository.LoadContent(new[] { retry });
                if (retry.IsDeleted || retry.Kind != kind || (retry.RequestFingerprint.Length > 0 ? retry.RequestFingerprint != fingerprint : JsonSerializer.Serialize(Content(retry)) != JsonSerializer.Serialize(input))) throw new BusinessException("请求标识已用于其他内容");
                return await View(retry);
            }
        }
        if (!SupportedKind(kind)) throw new BusinessException("记录类型无效");
        await ValidateCategory(kind, input, existing is null ? null : Content(existing).Category);
        if (kind == "period" && input.Mood.Length > 0 && input.Mood != (existing is null ? null : Content(existing).Mood)
            && !await repository.CategoryEnabled("couple_mood", input.Mood)) throw new BusinessException("请选择有效的心情");
        if (input.Visibility is not ("private" or "shared" or "none" or "dates" or "detail") || kind != "period" && input.Visibility is not ("private" or "shared")
            || kind == "period" && input.Visibility is not ("none" or "dates" or "detail")) throw new BusinessException("分享级别无效");
        if (input.Counter is not ("countup" or "countdown") || input.LeapPolicy is not ("normal" or "skip") || input.ShortPolicy is not ("last" or "skip")
            || input.Month < 1 || input.Month > 12 || input.Day < 1 || input.Day > 30 || input.Status is not ("todo" or "doing" or "done")
            || input.Flow is not ("light" or "medium" or "heavy")) throw new BusinessException("记录选项无效");
        try { JobTimeZone.Resolve(input.TimeZone); } catch { throw new BusinessException("时区无效"); }
        if (!TimeOnly.TryParseExact(input.ReminderTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) || input.AheadDays is null
            || input.AheadDays.Length > 10 || input.AheadDays.Any(x => x < 0 || x > 365)) throw new BusinessException("提醒时间或提前天数无效");
        if (input.Reminder && (input.AheadDays.Length == 0 || input.Date.Length == 0 && kind is not ("birthday" or "period" or "event" or "checklist"))) throw new BusinessException("启用提醒必须设置日期和提前天数");
        if (input.Link.Length > 0 && (!Uri.TryCreate(input.Link, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))) throw new BusinessException("链接必须使用 HTTP 或 HTTPS");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, JobTimeZone.Resolve(input.TimeZone)));
        if (input.Date.Length > 0) CoupleDates.Parse(input.Date);
        if (input.EndDate.Length > 0) CoupleDates.Parse(input.EndDate);
        if (kind is "anniversary" or "period" || kind == "birthday" && !input.Lunar) CoupleDates.Parse(input.Date);
        if (kind == "birthday") input.Annual = true;
        if (kind == "period")
        {
            var start = CoupleDates.Parse(input.Date); var end = input.EndDate.Length > 0 ? CoupleDates.Parse(input.EndDate) : today;
            if (start > today || end < start || end > today || end.DayNumber - start.DayNumber > 60) throw new BusinessException("经期日期范围无效");
            var periodPair = await Active();
            if (periodPair is null || !await Member(Partner(periodPair))) throw new BusinessException("请先建立有效共享关系");
            var periods = await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && x.Kind == "period" && x.CoupleId == periodPair.Id).ToListAsync();
            await repository.LoadContent(periods);
            foreach (var item in periods.Where(x => x.Id != id))
            {
                var p = Content(item); var until = p.EndDate.Length > 0 ? CoupleDates.Parse(p.EndDate) : today;
                if (start <= until && end >= CoupleDates.Parse(p.Date)) throw new BusinessException("经期记录日期重叠");
            }
        }
        if (kind == "wish" && input.Status == "done" && (input.EndDate.Length == 0 || CoupleDates.Parse(input.EndDate) > today)) throw new BusinessException("请填写有效完成日期");
        if (kind == "wish" && input.Status != "done") input.EndDate = "";
        if (kind == "profile") foreach (var eye in input.EyeRecords) { if (CoupleDates.Parse(eye.Date) > today) throw new BusinessException("检查日期不能晚于今天"); }
        if (kind == "pregnancy") await ValidatePregnancy(id, input, existing, today);
        if (V2Kinds.Contains(kind)) await ValidateV2(kind, id, input);
        var pair = await Active();
        if (input.Visibility is "shared" or "dates" or "detail" && (pair is null || !await Member(Partner(pair)))) throw new BusinessException("分享需要有效情侣关系");
        if (input.RemindBoth && input.Visibility is "private" or "none") throw new BusinessException("私人内容不能提醒双方");
        CoupleRecord row;
        if (id is null)
        {
            if (kind == "profile" && await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && x.Kind == kind && x.CreatedByUserId == current.Id).AnyAsync()) throw new BusinessException("请编辑已有本人档案");
            row = new CoupleRecord { Kind = kind, ClientRequestId = input.ClientRequestId, Source = input.Source, Lifecycle = kind == "capsule" ? "draft" : "" };
        }
        else
        {
            row = existing!;
            if (row.CoupleId != 0 && row.CoupleId != pair?.Id && input.Visibility is "shared" or "dates" or "detail") throw new BusinessException("历史关系内容不能分享给新伴侣 请另建记录");
            row.Revision++;
            if (kind == "event")
            {
                var confirmations = await repository.Query<CoupleInteraction>().Where(x => !x.IsDeleted && x.RecordId == row.Id && x.Kind == "rsvp").ToListAsync();
                await repository.LoadInteractions(confirmations);
                foreach (var confirmation in confirmations) { confirmation.IsDeleted = true; await repository.Save(confirmation, false); }
            }
        }
        if (row.CoupleId == 0 && (input.Visibility is "shared" or "dates" or "detail" || kind is "gift" or "capsule" && pair is not null)) row.CoupleId = pair!.Id;
        if (id is null) row.RequestFingerprint = fingerprint;
        row.Visibility = input.Visibility; row.Payload = JsonSerializer.Serialize(input);
        await repository.Save(row, id is null);
        if (id is null && kind == "question" && row.Visibility == "shared") await DeliverQuestion(row, "created:" + row.Id);
        return await View(row);
    });
    /// <summary>
    /// 仅本人软删除 使用修订号阻止覆盖
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="revision">修订</param>
    /// <returns>结果</returns>
    public Task<bool> Delete(long id, int revision) => repository.Locked(async () =>
    {
        var row = await Required(id, true); if (row.Revision != revision) throw new BusinessException("记录已变更 请刷新后重试");
        if (row.Kind == "profile" || row.Kind == "pregnancy" && Content(row).PregnancyWeek == 0) throw new BusinessException("档案建立后只能修改");
        row.IsDeleted = true; row.Revision++; await repository.Save(row, false); return true;
    });
    /// <summary>
    /// 空间共用经期统计，三个有效间隔后才给出估计
    /// </summary>
    /// <returns>统计</returns>
    public Task<object> Statistics() => repository.Locked<object>(async () =>
    {
        var pair = await Active();
        var spaceId = pair is not null && await Member(Partner(pair)) ? pair.Id : -1;
        var rows = await repository.Query<CoupleRecord>().Where(x => !x.IsDeleted && x.Kind == "period" && x.CoupleId == spaceId).ToListAsync();
        await repository.LoadContent(rows);
        var dates = rows.Select(x => CoupleDates.Parse(Content(x).Date)).Order().ToArray();
        var intervals = dates.Zip(dates.Skip(1), (a, b) => b.DayNumber - a.DayNumber).TakeLast(6).ToArray();
        var average = intervals.Length < 3 || intervals.Any(x => x < 15 || x > 60) ? (int?)null : (int)Math.Round(intervals.Average());
        return new { count = dates.Length, intervals, average, estimatedDate = average is null ? "" : dates[^1].AddDays(average.Value).ToString("yyyy-MM-dd") };
    });
    /// <summary>
    /// 私有图片上传 重试返回已有附件 只有创建者可修改
    /// </summary>
    /// <param name="id">记录</param>
    /// <param name="file">图片</param>
    /// <param name="requestId">幂等键</param>
    /// <param name="token">取消</param>
    /// <returns>附件标识</returns>
    public async Task<object> Upload(long id, IFormFile file, string requestId, CancellationToken token)
    {
        string? savedKey = null;
        try { return await repository.Locked<object>(async () =>
        {
        requestId = RequestKey(requestId, "web"); var row = await Required(id, true);
        if (row.Kind == "capsule" && row.Lifecycle != "draft") throw new BusinessException("封存或撤回的胶囊不能修改");
        if (row.Kind is not ("wish" or "capsule")) throw new BusinessException("只允许心愿和时间胶囊照片");
        if (file.Length < 1 || file.Length > current.Options.MaxUploadBytes) throw new BusinessException("图片大小无效");
        var name = Path.GetFileName(file.FileName.Replace('\\', '/')); if (name.Length > 260) throw new BusinessException("文件名无效");
        var ext = Path.GetExtension(name).ToLowerInvariant(); await using var stream = file.OpenReadStream();
        var header = new byte[12]; var length = await stream.ReadAsync(header, token);
        if (!(length >= 8 && ext == ".png" && header.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})
            || length >= 3 && ext is ".jpg" or ".jpeg" && header[0] == 255 && header[1] == 216 && header[2] == 255)) throw new BusinessException("只能上传 JPG 或 PNG 图片");
        stream.Position = 0; var fingerprint = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
        var previous = await repository.Query<CoupleFile>().Where(x => x.RecordId == id && x.ClientRequestId == requestId).FirstAsync();
        if (previous is not null)
        {
            if (previous.IsDeleted || previous.Name != name || previous.Fingerprint != fingerprint) throw new BusinessException("请求标识已用于其他内容");
            return new { id = previous.Id.ToString() };
        }
        if (await repository.Query<CoupleFile>().Where(x => !x.IsDeleted && x.RecordId == id).CountAsync() >= (row.Kind == "profile" ? 1 : 5)) throw new BusinessException("图片数量已达上限");
        stream.Position = 0; var stored = await storage.SaveAsync(stream, name, token); savedKey = stored.Key;
        if (stored.Length != file.Length || stored.Length > current.Options.MaxUploadBytes) throw new BusinessException("图片大小无效");
        var attachment = new CoupleFile { RecordId = id, Name = name, StorageKey = stored.Key, Length = stored.Length, ClientRequestId = requestId, Fingerprint = fingerprint };
        await repository.Save(attachment, true); return new { id = attachment.Id.ToString() };
        }); }
        catch { if (savedKey is not null) await storage.DeleteAsync(savedKey, CancellationToken.None); throw; }
    }
    /// <summary>
    /// 下载时再次检查当前关系 不能复用旧分享链接越权
    /// </summary>
    /// <param name="id">附件</param>
    /// <param name="token">取消</param>
    /// <returns>流与名称</returns>
    public Task<(Stream Stream, string Name)> File(long id, CancellationToken token) => repository.Locked(async () =>
    {
        var file = await repository.Query<CoupleFile>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("图片不存在");
        var parent = await Required(file.RecordId); if (parent.Kind == "profile") throw new BusinessException("个人档案使用账号头像"); if (parent.CreatedByUserId != current.Id && !CouplePolicy.Body(parent)) throw new BusinessException("胶囊尚未解锁"); return (await storage.OpenReadAsync(file.StorageKey, token), file.Name);
    });
    /// <summary>
    /// 软删除本人图片 审计与存储键保留
    /// </summary>
    /// <param name="id">图片</param>
    /// <returns>完成</returns>
    public Task<bool> DeleteFile(long id) => repository.Locked(async () =>
    {
        var file = await repository.Query<CoupleFile>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync() ?? throw new BusinessException("图片不存在");
        var parent = await Required(file.RecordId, true); if (parent.Kind == "capsule" && parent.Lifecycle != "draft") throw new BusinessException("封存或撤回的胶囊不能修改"); file.IsDeleted = true; await repository.Save(file, false); return true;
    });
    /// <summary>
    /// 提醒中心复用站内通知列表与已读状态 最近五十条
    /// </summary>
    /// <returns>本人情侣提醒</returns>
    public Task<object> Reminders() => repository.Locked<object>(async () =>
    {
        var ids = await repository.Query<CoupleDelivery>().Where(x => x.UserId == current.Id && !x.IsDeleted && x.Sent)
            .OrderBy(x => x.ReadAt == null ? 0 : 1).OrderBy(x => x.CreatedAt, SqlSugar.OrderByType.Desc).Take(50).Select(x => x.Id).ToListAsync();
        return ids.Count == 0 ? Array.Empty<API.Domains.Configuration.Entities.UserNotification>() : await repository.Messages(ids.ToArray());
    });
    /// <summary>
    /// 只允许标记本人情侣提醒
    /// </summary>
    /// <param name="id">消息</param>
    /// <returns>结果</returns>
    public Task<bool> ReadReminder(long id) => repository.Locked(async () =>
    {
        if (!await repository.Query<CoupleDelivery>().Where(x => x.Id == id && x.UserId == current.Id).AnyAsync()) throw new BusinessException("提醒不存在");
        await repository.ReadReminder(id); return true;
    });
}
