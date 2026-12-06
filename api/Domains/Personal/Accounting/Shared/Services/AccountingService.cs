// 页面路由 /personal/accounting/accounts
// 页面路由 /personal/accounting/categories
// 页面路由 /personal/accounting/currencies
// 页面路由 /personal/accounting/entries
// 页面路由 /personal/accounting/overview
// 页面路由 /personal/accounting/templates
using API.Authentication.Services;
using API.Common.Entities;
using API.Common.Repositories;
using API.Domains.Personal.Dtos;
using API.Domains.Personal.Entities;
using API.Domains.Personal.Repositories;
using API.Infrastructure;
using API.Tools.Common;
using MiniExcelLibs;
using MiniExcelLibs.Picture;
using System.IO.Compression;
using System.Xml.Linq;
using SqlSugar;
using System.Globalization;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace API.Domains.Personal.Services;

/// <summary>
/// 私人人民币记账业务 所有写入按组织与本人串行化
/// </summary>
/// <param name="repository">本人仓储</param>
/// <param name="unit">数据库事务</param>
/// <param name="current">当前身份</param>
/// <param name="limits">上传限制</param>
/// <param name="storage">组织私有存储</param>
/// <param name="logger">上传清理诊断</param>
/// <param name="defaults">本人常用分类初始化</param>
public sealed class AccountingService(AccountingRepository repository, DatabaseUnitOfWork unit, CurrentUser current, FrameworkOptions limits,
    AccountingFileRepository storage, ILogger<AccountingService> logger, AccountingDefaultsService defaults)
{
    /// <summary>
    /// 本人跨实例事务锁
    /// </summary>
    private string LockKey => "accounting:platform";
    /// <summary>
    /// 校验金额精度与业务范围
    /// </summary>
    /// <param name="value">金额</param>
    /// <returns>是否有效</returns>
    private static bool Money(decimal value) => value >= -999999999999.99m && value <= 999999999999.99m && decimal.Round(value, 2) == value;
    /// <summary>
    /// 赋予微秒级审计信息
    /// </summary>
    /// <param name="row">业务记录</param>
    /// <param name="creating">是否新增</param>
    private void Stamp(BaseEntity row, bool creating)
    {
        var now = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        if (row.UpdatedAt >= now) now = row.UpdatedAt.Value.AddTicks(10);
        if (creating) { row.OrganizationId = null; row.CreatedByUserId = current.Id; row.CreatedAt = now; }
        row.UpdatedAt = now; row.UpdateByUserId = current.Id;
    }
    /// <summary>
    /// 验证并发版本 防止覆盖其他设备编辑
    /// </summary>
    /// <param name="row">数据库记录</param>
    /// <param name="version">客户端版本</param>
    private static void Version(BaseEntity row, DateTime? version)
    {
        if (version is null || version.Value.Kind != DateTimeKind.Utc || row.UpdatedAt != version)
            throw new BusinessException("记账记录已变更 请刷新后重试", HttpStatusCode.Conflict);
    }
    /// <summary>
    /// 取得本人记录
    /// </summary>
    /// <typeparam name="T">记账实体</typeparam>
    /// <param name="id">主键</param>
    /// <returns>本人记录</returns>
    private async Task<T> Required<T>(long id) where T : BaseEntity, new() => await repository.FindAsync<T>(id)
        ?? throw new BusinessException("记账记录不存在", HttpStatusCode.NotFound);
    /// <summary>
    /// 统一日期及金额范围校验
    /// </summary>
    /// <param name="q">查询条件</param>
    private void ValidateQuery(AccountingQuery q)
    {
        new PageQuery { Page = q.Page, PageSize = q.PageSize }.EnsureValid();
        if (q.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, current.Options.MaxPageSize);
        if (q.From.HasValue && q.From.Value.Kind != DateTimeKind.Utc || q.Until.HasValue && q.Until.Value.Kind != DateTimeKind.Utc
            || q.From >= q.Until || q.Minimum > q.Maximum) throw new BusinessException("记账查询范围无效");
    }
    /// <summary>
    /// 分页读取流水及同筛选收支总额 转账分别计入流入和流出
    /// </summary>
    /// <param name="q">筛选及分页</param>
    /// <returns>分页及汇总</returns>
    public async Task<object> ListAsync(AccountingQuery q)
    {
        ValidateQuery(q);
        await defaults.EnsureAsync();
        var totals = await repository.Filtered(q).Select(x => new
        {
            income = SqlFunc.AggregateSum(x.Kind == "income" || x.Kind == "transfer" && x.ToAccountId != null && (q.AccountId == null || x.ToAccountId == q.AccountId) ? x.BaseAmount : 0),
            expense = SqlFunc.AggregateSum(x.Kind == "expense" || x.Kind == "transfer" && x.AccountId != 0 && (q.AccountId == null || x.AccountId == q.AccountId) ? x.BaseAmount : 0),
            count = SqlFunc.AggregateCount(x.Id)
        }).FirstAsync();
        var total = totals?.count ?? 0;
        var items = await repository.Filtered(q).OrderBy(x => x.OccurredAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc)
            .Select(x => new AccountingEntry { Id = x.Id, Kind = x.Kind, Amount = x.Amount, Currency = x.Currency, ExchangeRate = x.ExchangeRate, BaseAmount = x.BaseAmount, AccountId = x.AccountId, ToAccountId = x.ToAccountId,
                CategoryId = x.CategoryId, OccurredAt = x.OccurredAt, Remark = x.Remark, Merchant = x.Merchant, Tags = x.Tags,
                Source = x.Source, ClientRequestId = x.ClientRequestId, UpdatedAt = x.UpdatedAt, CreatedAt = x.CreatedAt, CreatedByUserId = x.CreatedByUserId, UpdateByUserId = x.UpdateByUserId, SharedSpaceId = x.SharedSpaceId }).ToPageListAsync(q.Page, q.PageSize);
        foreach (var row in items) BaseRepository<AccountingEntry>.NormalizeUtc(row);
        var ids = items.Select(x => x.Id).ToArray();
        var files = ids.Length == 0 ? [] : await repository.Owned<AccountingAttachment>().Where(x => ids.Contains(x.EntryId)).ToListAsync();
        var actors = (await repository.NamesAsync(items.Where(x => x.CreatedByUserId != null).Select(x => x.CreatedByUserId!.Value).Distinct().ToArray())).ToDictionary(x => x.Id, x => x.DisplayName);
        var originalTransfers = items.Where(x => x.Kind == "transfer" && x.SharedSpaceId == null && !IsTransferSummary(x)).ToArray();
        var transferAccounts = originalTransfers.Select(x => x.AccountId)
            .Concat(originalTransfers.Where(x => x.ToAccountId.HasValue).Select(x => x.ToAccountId!.Value)).Distinct().ToArray();
        var sharedAccountIds = (await repository.SharedAccountIdsAsync(transferAccounts)).ToHashSet();
        var readOnlyTransfers = originalTransfers.Where(x => sharedAccountIds.Contains(x.AccountId)
            || x.ToAccountId is long target && sharedAccountIds.Contains(target)).Select(x => x.Id).ToHashSet();
        var groupedFiles = files.ToLookup(x => x.EntryId);
        return new { items = items.Select(row => View(row, groupedFiles[row.Id], row.CreatedByUserId is long actor ? actors.GetValueOrDefault(actor) : null,
            readOnlyTransfers.Contains(row.Id), q.AccountId)), total,
            totals = new[] { new { kind = "income", amount = totals?.income ?? 0 }, new { kind = "expense", amount = totals?.expense ?? 0 } }, q.Page, q.PageSize };
    }
    /// <summary>
    /// 获取本人流水详情
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>完整流水及审计版本</returns>
    public async Task<object> DetailAsync(long id)
    {
        var row = BaseRepository<AccountingEntry>.NormalizeUtc(await repository.ReadableEntries().Where(x => x.Id == id).FirstAsync())
            ?? throw new BusinessException("记账记录不存在", HttpStatusCode.NotFound);
        if (IsTransferSummary(row)) return View(row, []);
        var readOnly = await repository.IsSharedHistoricalTransferAsync(row);
        return View(row, await repository.Owned<AccountingAttachment>().Where(x => x.EntryId == id).ToListAsync(), readOnly: readOnly);
    }

    private static bool IsTransferSummary(AccountingEntry row) => row.Kind == "transfer" && row.CreatedByUserId is null;
    /// <summary>
    /// 投影公开流水及附件 不公开私有存储键和请求指纹
    /// </summary>
    /// <param name="row">本人流水</param>
    /// <param name="files">本人附件</param>
    /// <returns>公开详情</returns>
    /// <param name="creatorName">创建者名称。</param>
    /// <param name="readOnly">是否只读。</param>
    /// <param name="accountId">当前筛选的账本。</param>
    private static object View(AccountingEntry row, IEnumerable<AccountingAttachment> files, string? creatorName = null, bool readOnly = false, long? accountId = null) => IsTransferSummary(row)
        ? new
        {
            row.Id, row.Kind, row.Amount, row.Currency, row.OccurredAt, readOnly = true,
            transferDirection = accountId is long selected ? (row.AccountId == selected ? "out" : "in")
                : row.AccountId == 0 ? "in" : row.ToAccountId == null ? "out" : "both",
            attachments = Array.Empty<object>()
        }
        : new
    {
        creatorName, readOnly, row.Id, row.Kind, row.Amount, row.Currency, row.ExchangeRate, row.BaseAmount, row.AccountId, row.ToAccountId, row.CategoryId, row.OccurredAt, row.Remark, row.Content,
        row.Merchant, row.Tags, row.Source, row.ClientRequestId, row.UpdatedAt, row.CreatedAt, row.CreatedByUserId, row.UpdateByUserId, row.SharedSpaceId,
        attachments = files.Select(f => new { f.Id, f.EntryId, f.FileName, f.Length }).ToArray()
    };
    /// <summary>
    /// 原子保存富文本与私有附件 对重试校验完整内容指纹
    /// </summary>
    /// <param name="id">编辑流水标识</param>
    /// <param name="capture">JSON 及文件</param>
    /// <param name="token">取消令牌</param>
    /// <returns>保存后的完整详情</returns>
    public async Task<object> CaptureAsync(long? id, AccountingCaptureInput capture, CancellationToken token)
    {
        AccountingInput input;
        try { input = JsonSerializer.Deserialize<AccountingInput>(capture.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)
            { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString }) ?? throw new JsonException(); }
        catch (JsonException) { throw new BusinessException("记账录入内容无效"); }
        if (capture.Files.Count > 5 || capture.RetainedAttachmentIds.Count > 20 || capture.Files.Sum(f => f.Length) > limits.MaxUploadBytes
            || capture.Files.Any(f => f.Length <= 0 || f.Length > limits.MaxUploadBytes))
            throw new BusinessException("记账附件为空或超过数量及大小限制");
        var fingerprints = new List<string>();
        foreach (var file in capture.Files)
        {
            await using var stream = file.OpenReadStream();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var header = new MemoryStream(32);
            var buffer = new byte[81920]; long length = 0; int read;
            while ((read = await stream.ReadAsync(buffer, token)) > 0)
            {
                length += read; if (length > limits.MaxUploadBytes) throw new BusinessException("记账附件为空或超过数量及大小限制");
                hash.AppendData(buffer, 0, read);
                if (header.Length < 32) header.Write(buffer, 0, Math.Min(read, 32 - (int)header.Length));
            }
            if (length == 0 || length != file.Length) throw new BusinessException("记账附件为空或超过数量及大小限制");
            if (!ValidImage(file.FileName, header.ToArray())) throw new BusinessException("只能上传 JPG PNG WebP GIF 或 BMP 图片");
            fingerprints.Add(file.FileName + ":" + Convert.ToHexString(hash.GetHashAndReset()));
        }
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { input,
            retained = capture.RetainedAttachmentIds.Order().ToArray(), files = fingerprints }))));
        var added = new List<AccountingAttachment>();
        long savedId;
        try
        {
            savedId = await unit.ExecuteAsync(async () =>
            {
                if (!id.HasValue && Guid.TryParseExact(input.ClientRequestId, "D", out var request))
                {
                    var key = request.ToString("D");
                    var previous = await repository.RequestAsync(key);
                    if (previous is not null)
                    {
                        if (previous.IsDeleted || previous.CaptureFingerprint != fingerprint) throw new BusinessException("记账请求标识已用于其他内容", HttpStatusCode.Conflict);
                        return previous.Id;
                    }
                }
                var existing = id.HasValue ? await repository.Owned<AccountingAttachment>().Where(x => x.EntryId == id.Value).ToListAsync() : [];
                foreach (var file in existing) BaseRepository<AccountingAttachment>.NormalizeUtc(file);
                var retained = capture.RetainedAttachmentIds.Distinct().ToArray();
                if (retained.Any(value => existing.All(f => f.Id != value)) || existing.Count(f => retained.Contains(f.Id) && new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" }.Contains(Path.GetExtension(f.FileName).ToLowerInvariant())) + capture.Files.Count > 5)
                    throw new BusinessException("记账附件不属于当前流水或超过数量限制");
                var row = await SaveAsync(id, input);
                var version = row.UpdatedAt;
                row.CaptureFingerprint = fingerprint;
                await repository.UpdateAsync(row, version);
                foreach (var upload in capture.Files)
                {
                    var name = Path.GetFileName(upload.FileName.Replace('\\', '/'));
                    if (string.IsNullOrWhiteSpace(name) || name.Length > 260) throw new BusinessException("文件名无效");
                    await using var stream = upload.OpenReadStream();
                    var stored = await storage.SaveAsync(stream, name, token);
                    var file = new AccountingAttachment { EntryId = row.Id, FileName = name, StorageKey = stored.Key, Length = stored.Length };
                    added.Add(file); Stamp(file, true);
                    if (stored.Length <= 0 || stored.Length > limits.MaxUploadBytes) throw new BusinessException("记账附件为空或超过数量及大小限制");
                    await repository.InsertAsync(file);
                }
                // 正文只保存当前流水的私有附件引用，不保存客户端临时地址。
                var content = row.Content ?? "";
                content = System.Text.RegularExpressions.Regex.Replace(content, @"!\[([^\]]*)\]\(attachment-upload://(\d+)\)", match =>
                {
                    if (!int.TryParse(match.Groups[2].Value, out var index) || index < 0 || index >= added.Count)
                        throw new BusinessException("正文图片引用无效");
                    return $"![{match.Groups[1].Value}](attachment://{added[index].Id})";
                });
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(content, @"!\[[^\]]*\]\(attachment://(\d+)\)"))
                    if (!long.TryParse(match.Groups[1].Value, out var attachmentId) || !retained.Contains(attachmentId) && added.All(file => file.Id != attachmentId))
                        throw new BusinessException("正文图片不属于当前流水");
                if (row.Content != content)
                {
                    row.Content = content;
                    await repository.UpdateAsync(row, row.UpdatedAt);
                }
                foreach (var file in existing.Where(f => !retained.Contains(f.Id)))
                {
                    var old = file.UpdatedAt; file.IsDeleted = true; Stamp(file, false); await repository.UpdateAsync(file, old);
                }
                return row.Id;
            }, LockKey, catalog: true);
        }
        catch
        {
            foreach (var file in added)
                try { await storage.DeleteAsync(file.StorageKey, CancellationToken.None); }
                catch (Exception error) { logger.LogError(error, "记账失败上传清理失败 {AttachmentId}", file.Id); }
            throw;
        }
        return await DetailAsync(savedId);
    }
    /// <summary>
    /// 同时校验图片扩展名与文件头 拒绝普通文件伪装图片
    /// </summary>
    /// <param name="name">原始文件名</param>
    /// <param name="header">文件头字节</param>
    /// <returns>是否为支持的图片</returns>
    internal static bool ValidImage(string name, byte[] header)
    {
        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255,
            ".png" => header.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => header.Length >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            ".gif" => header.Length >= 6 && Encoding.ASCII.GetString(header, 0, 6) is "GIF87a" or "GIF89a",
            ".bmp" => header.Length >= 2 && header[0] == 66 && header[1] == 77,
            _ => false
        };
    }
    /// <summary>
    /// 下载前核实附件与关联流水的本人归属
    /// </summary>
    /// <param name="id">附件标识</param>
    /// <param name="token">取消令牌</param>
    /// <returns>原始文件流和名称</returns>
    public async Task<(Stream Stream, string Name)> DownloadAsync(long id, CancellationToken token)
    {
        var file = await Required<AccountingAttachment>(id); await Required<AccountingEntry>(file.EntryId);
        return (await storage.OpenReadAsync(file.StorageKey, token), file.FileName);
    }
    /// <summary>
    /// 保存收支或转账 重复新增请求返回原记录且不复活已删除流水
    /// </summary>
    /// <param name="id">编辑主键</param>
    /// <param name="input">JSON 提交</param>
    /// <returns>保存后的流水</returns>
    public Task<AccountingEntry> SaveAsync(long? id, AccountingInput input) => unit.ExecuteAsync(async () =>
    {
        if (!Validator.TryValidateObject(input, new ValidationContext(input), [], true)) throw new BusinessException("记账工作簿字段无效");
        if (!Guid.TryParseExact(input.ClientRequestId, "D", out var requestId) || !Money(input.Amount) || input.Amount <= 0
            || input.OccurredAt.Kind != DateTimeKind.Utc || input.OccurredAt.Year < 1900)
            throw new BusinessException("记账金额时间或请求标识无效");
        input.ClientRequestId = requestId.ToString("D");
        input.OccurredAt = new DateTime(input.OccurredAt.Ticks / 10 * 10, DateTimeKind.Utc);
        input.Remark = input.Remark?.Trim(); input.Merchant = input.Merchant?.Trim(); input.Tags = input.Tags.Trim();
        var profile = await defaults.EnsureAsync();
        input.Currency ??= id.HasValue ? (await Required<AccountingEntry>(id.Value)).Currency : profile.DefaultCurrency;
        var currency = await CurrencyAsync(input.Currency);
        if (decimal.Round(input.Amount, currency.Decimals) != input.Amount) throw new BusinessException("币种金额精度无效");
        if (input.AccountId == 0)
        {
            var accounts = await repository.Owned<PersonalAccount>().OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).ToListAsync();
            input.AccountId = accounts.FirstOrDefault(x => x.Id == profile.DefaultAccountId)?.Id ?? accounts.FirstOrDefault()?.Id ?? 0;
            if (input.AccountId == 0) throw new BusinessException("请先新建账户");
        }
        var account = await Required<PersonalAccount>(input.AccountId);
        if (input.Kind == "transfer")
        {
            if (!input.ToAccountId.HasValue || input.ToAccountId == input.AccountId || input.CategoryId.HasValue) throw new BusinessException("转账需要不同账户且不能设置收支分类");
            var target = await Required<PersonalAccount>(input.ToAccountId.Value);
            if (account.SharedSpaceId != target.SharedSpaceId) throw new BusinessException("不同共享空间或个人与共享账本之间不能直接转账，请分别记录收支");
        }
        else
        {
            if (input.ToAccountId.HasValue || !input.CategoryId.HasValue) throw new BusinessException("请选择与收支类型一致的分类");
            var selectedCategory = await repository.VisibleCategories().Where(x => x.Id == input.CategoryId).FirstAsync();
            if (selectedCategory is null || selectedCategory.Kind != input.Kind || !await repository.CanUseCategoryAsync(selectedCategory, account.SharedSpaceId)) throw new BusinessException("请选择与收支类型一致的分类");
        }

        if (id is null)
        {
            var previous = await repository.RequestAsync(input.ClientRequestId);
            if (previous is not null)
            {
                if (previous.IsDeleted) throw new BusinessException("该记账请求已删除 请使用新的请求标识", HttpStatusCode.Conflict);
                if (previous.Kind != input.Kind || previous.Amount != input.Amount || previous.Currency != input.Currency || previous.AccountId != input.AccountId || previous.ToAccountId != input.ToAccountId
                    || previous.CategoryId != input.CategoryId || previous.OccurredAt.Ticks != input.OccurredAt.Ticks || input.Remark is not null && previous.Remark != input.Remark || previous.Source != input.Source
                    || input.Content is not null && previous.Content != input.Content || input.Merchant is not null && previous.Merchant != input.Merchant || previous.Tags != input.Tags)
                    throw new BusinessException("记账请求标识已用于其他内容", HttpStatusCode.Conflict);
                return BaseRepository<AccountingEntry>.NormalizeUtc(previous)!;
            }
        }
        var row = id.HasValue ? await Required<AccountingEntry>(id.Value) : new AccountingEntry { ClientRequestId = input.ClientRequestId };
        if (input.CategoryId is long chosenCategory && (!id.HasValue || row.CategoryId != chosenCategory || row.AccountId != input.AccountId)
            && await repository.CategoryHasChildrenAsync(chosenCategory))
            throw new BusinessException("请选择具体子分类");
        var old = row.UpdatedAt;
        if (id.HasValue)
        {
            Version(row, input.Version);
            await repository.EnsureHistoricalTransferWritableAsync(row);
            if (row.SharedSpaceId != account.SharedSpaceId) throw new BusinessException("不能将流水移出原共享空间");
        }
        row.SharedSpaceId = account.SharedSpaceId;
        var rate = input.ImportExchangeRate ?? (id.HasValue && row.Currency == input.Currency ? row.ExchangeRate : currency.ExchangeRate);
        if (rate <= 0 || rate > 1000000 || decimal.Round(rate, 12) != rate) throw new BusinessException("汇率无效");
        row.Currency = input.Currency; row.ExchangeRate = rate; row.BaseAmount = decimal.Round(input.Amount * rate, 8, MidpointRounding.AwayFromZero);
        row.Kind = input.Kind; row.Amount = input.Amount; row.AccountId = input.AccountId; row.ToAccountId = input.ToAccountId;
        row.CategoryId = input.CategoryId; row.OccurredAt = input.OccurredAt; row.Source = input.Source;
        if (input.Remark is not null) row.Remark = input.Remark;
        if (input.Content is not null) row.Content = input.Content;
        if (input.Merchant is not null) row.Merchant = input.Merchant;
        row.Tags = input.Tags;
        row.CaptureFingerprint = "";
        Stamp(row, !id.HasValue);
        if (id.HasValue) { if (await repository.UpdateAsync(row, old) != 1) throw new BusinessException("记账记录已变更 请刷新后重试", HttpStatusCode.Conflict); }
        else await repository.InsertAsync(row);
        var defaultAvailable = profile.DefaultAccountId != 0 && await repository.Owned<PersonalAccount>().Where(x => x.Id == profile.DefaultAccountId).AnyAsync();
        if (!defaultAvailable || !id.HasValue && profile.DefaultAccountId != input.AccountId || profile.DefaultCurrency != input.Currency)
        {
            var profileVersion = profile.UpdatedAt;
            if (!id.HasValue || !defaultAvailable) profile.DefaultAccountId = input.AccountId;
            profile.DefaultCurrency = input.Currency; Stamp(profile, false);
            await repository.UpdateAsync(profile, profileVersion);
        }
        return row;
    }, LockKey, catalog: true);
    /// <summary>
    /// 为流水展示提供本人名称上下文 不要求账户维护权限
    /// </summary>
    /// <param name="capture">是否为录入上下文</param>
    /// <param name="entryId">编辑入口关联的本人流水</param>
    /// <returns>必要名称与上传容量</returns>
    public async Task<object> ContextAsync(bool capture = false, long? entryId = null)
    {
        if (entryId.HasValue)
            await repository.EnsureHistoricalTransferWritableAsync(await Required<AccountingEntry>(entryId.Value));
        var profile = await defaults.EnsureAsync();
        var categories = await repository.VisibleCategories().Select(x => new { x.Id, x.Name, x.Kind, x.ParentId, isOwn = x.CreatedByUserId == current.Id, x.CreatedByUserId }).ToListAsync();
        var currencies = await CurrencyOptionsAsync();
        if (!capture)
        {
            var accountOptions = await repository.Owned<PersonalAccount>().OrderBy(x => x.CreatedAt).OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Name }).ToListAsync();
            var lastAccountId = accountOptions.FirstOrDefault(x => x.Id == profile.DefaultAccountId)?.Id ?? accountOptions.FirstOrDefault()?.Id;
            return new { categories, currencies, accounts = accountOptions, selectedAccountId = lastAccountId };
        }
        var accounts = await repository.Owned<PersonalAccount>().OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).Select(x => new { x.Id, x.Name, x.SharedSpaceId, x.CreatedByUserId }).ToListAsync();
        var recentTags = await repository.Owned<AccountingEntry>().Where(x => x.Tags != "")
            .OrderByDescending(x => x.OccurredAt).OrderByDescending(x => x.Id).Take(200).Select(x => x.Tags).ToListAsync();
        var historyTags = recentTags.SelectMany(value => (value ?? "").Split(new[] { ',', '，', ';', '；', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(30).ToArray();
        var selectedAccountId = accounts.FirstOrDefault(x => x.Id == profile.DefaultAccountId)?.Id ?? accounts.FirstOrDefault()?.Id;
        return new
        {
            categories, currencies, accounts,
            selectedAccountId, selectedCurrency = profile.DefaultCurrency, historyTags,
            templates = await TemplatesAsync("entry", true), maxUploadMB = limits.MaxUploadBytes / 1048576m
        };
    }
    /// <summary>
    /// 按独立页面构造工作区 避免跨页面请求其他能力接口
    /// </summary>
    /// <param name="month">本地业务月份</param>
    /// <param name="from">UTC 月份起点</param>
    /// <param name="until">UTC 月份终点</param>
    /// <returns>页面所需数据</returns>
    /// <param name="accountId">记账账户标识。</param>
    /// <param name="contributorId">记录创建者用户标识。</param>
    public async Task<object> WorkspaceAsync(DateTime from, DateTime until, string month, long? accountId = null, long? contributorId = null, bool recurring = false, bool useDefaultAccount = false, bool summary = false, bool includeBudget = true, bool includeRecent = true)
    {
        var profile = await defaults.EnsureAsync();
        BudgetMonth(month);
        if (from.Kind != DateTimeKind.Utc || until.Kind != DateTimeKind.Utc || until <= from || (until - from).TotalDays > 367) throw new BusinessException("记账统计日期范围无效");
        if (accountId.HasValue) await Required<PersonalAccount>(accountId.Value);
        ISugarQueryable<AccountingEntry> Entries() => repository.ReadableEntries().WhereIF(accountId.HasValue, x => x.AccountId == accountId || x.ToAccountId == accountId).WhereIF(contributorId.HasValue, x => x.CreatedByUserId == contributorId);
        var categories = await repository.VisibleCategories(true).Select(x => new { x.Id, x.Name, x.ParentId }).ToListAsync();
        var accounts = await repository.Owned<PersonalAccount>(true).Select(x => new { x.Id, x.Name, x.OpeningBalance, x.IsDeleted, x.SharedSpaceId }).ToListAsync();
        if (useDefaultAccount && !accountId.HasValue)
            accountId = accounts.FirstOrDefault(x => !x.IsDeleted && x.Id == profile.DefaultAccountId)?.Id
                ?? accounts.Where(x => !x.IsDeleted).OrderBy(x => x.Id).Select(x => (long?)x.Id).FirstOrDefault();
        var ids = accounts.Where(x => !x.IsDeleted && (!accountId.HasValue || x.Id == accountId)).Select(x => x.Id).ToArray();
        decimal assets = accounts.Where(x => !x.IsDeleted && (!accountId.HasValue || x.Id == accountId)).Sum(x => x.OpeningBalance);
        if (ids.Length > 0)
        {
            var balances = await repository.ReadableEntries().Select(x => new {
                income = SqlFunc.AggregateSum(ids.Contains(x.AccountId) && x.Kind == "income" ? x.BaseAmount : 0),
                expense = SqlFunc.AggregateSum(ids.Contains(x.AccountId) && x.Kind != "income" ? x.BaseAmount : 0),
                incoming = SqlFunc.AggregateSum(x.Kind == "transfer" && x.ToAccountId.HasValue && ids.Contains(x.ToAccountId.Value) ? x.BaseAmount : 0) }).FirstAsync();
            if (balances is not null) assets += balances.income - balances.expense + balances.incoming;
        }
        var totals = await Entries().Where(x => x.OccurredAt >= from && x.OccurredAt < until)
            .GroupBy(x => new { x.CategoryId, x.Kind }).Select(x => new
            {
                x.CategoryId, x.Kind,
                income = SqlFunc.AggregateSum(x.Kind == "income" || x.Kind == "transfer" && x.ToAccountId != null && (accountId == null || x.ToAccountId == accountId) ? x.BaseAmount : 0),
                amount = SqlFunc.AggregateSum(x.Kind == "expense" || x.Kind == "transfer" && x.AccountId != 0 && (accountId == null || x.AccountId == accountId) ? x.BaseAmount : 0)
            }).ToListAsync();
        var income = totals.Sum(x => x.income);
        var expense = totals.Sum(x => x.amount);
        var expenses = totals.Where(x => x.amount > 0).OrderByDescending(x => x.amount).ToArray();
        var spending = expenses.Take(10).Select(x => new { categoryId = x.CategoryId?.ToString() ?? "transfer",
            name = OverviewCategory(x.CategoryId, categories.Select(c => (c.Id, c.Name, c.ParentId))), x.amount }).ToList();
        if (expenses.Length > 10) spending.Add(new { categoryId = "other", name = "其他", amount = expenses.Skip(10).Sum(x => x.amount) });
        var budgetSnapshot = includeBudget ? await BudgetSnapshotAsync(month, recurring, until) : null;
        var budget = budgetSnapshot?.Payload;
        var configuredBudget = string.IsNullOrEmpty(budget) ? new List<AccountingBudgetItem>() : JsonSerializer.Deserialize<List<AccountingBudgetItem>>(budget)!;
        var budgetRows = configuredBudget
            .Where(x => x.CategoryId != 0 && x.Amount > 0).Select(item => new { id = item.CategoryId.ToString(), item.Name, amount = item.Amount,
                spent = totals.Where(x => x.Kind == "expense" && (x.CategoryId == item.CategoryId || categories.Any(c => c.Id == x.CategoryId && c.ParentId == item.CategoryId))).Sum(x => x.amount) }).ToArray();
        if (summary) return new { selectedAccountId = accountId?.ToString(), accounts = accounts.Where(x => !x.IsDeleted).Select(x => new { x.Id, x.Name }),
            income, expense, netAssets = assets, accountCount = ids.Length, spending,
            budget = new { total = configuredBudget.FirstOrDefault(x => x.CategoryId == 0)?.Amount ?? budgetRows.Sum(x => x.amount), spent = recurring ? totals.Where(x => x.Kind == "expense").Sum(x => x.amount) : budgetRows.Sum(x => x.spent), items = budgetRows.Take(3) } };
        var recent = includeRecent ? await Entries().Where(x => x.OccurredAt >= from && x.OccurredAt < until)
            .OrderBy(x => x.OccurredAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc)
            .Select(x => new { x.Id, x.Kind, x.Amount, x.Currency, x.OccurredAt, x.CategoryId, x.AccountId }).Take(5).ToListAsync() : [];
        var people = await Entries().Where(x => x.OccurredAt >= from && x.OccurredAt < until).GroupBy(x => new { x.CreatedByUserId, x.Kind })
            .Select(x => new { userId = x.CreatedByUserId, x.Kind, amount = SqlFunc.AggregateSum(x.BaseAmount), count = SqlFunc.AggregateCount(x.Id) }).ToListAsync();
        var spaces = accounts.Where(x => !x.IsDeleted && x.SharedSpaceId != null && (!accountId.HasValue || x.Id == accountId)).Select(x => x.SharedSpaceId!.Value).ToArray();
        var memberIds = spaces.Length == 0 ? [] : await repository.MemberIdsAsync(spaces);
        var availablePeople = await repository.Owned<AccountingEntry>().Where(x => x.OccurredAt >= from && x.OccurredAt < until).WhereIF(accountId.HasValue, x => x.AccountId == accountId || x.ToAccountId == accountId).Select(x => x.CreatedByUserId).Distinct().ToListAsync();
        var names = await repository.NamesAsync(availablePeople.Where(x => x != null).Select(x => x!.Value).Concat(memberIds).Distinct().ToArray());
        return new { selectedAccountId = accountId?.ToString(), defaultAccountId = profile.DefaultAccountId.ToString(), accounts = accounts.Where(x => !x.IsDeleted).Select(x => new { x.Id, x.Name, x.SharedSpaceId }),
            contributorOptions = names.Select(x => new { userId = x.Id.ToString(), name = x.DisplayName }),
            contributors = names.Where(x => !contributorId.HasValue || x.Id == contributorId).Select(user => new { userId = user.Id.ToString(), name = user.DisplayName,
                count = people.Where(x => x.userId == user.Id).Sum(x => x.count), income = people.Where(x => x.userId == user.Id && x.Kind == "income").Sum(x => x.amount), expense = people.Where(x => x.userId == user.Id && x.Kind == "expense").Sum(x => x.amount), transfer = people.Where(x => x.userId == user.Id && x.Kind == "transfer").Sum(x => x.amount) }), income, expense, netAssets = assets, accountCount = ids.Length, spending,
            budget = new { total = configuredBudget.FirstOrDefault(x => x.CategoryId == 0)?.Amount ?? budgetRows.Sum(x => x.amount), spent = recurring ? totals.Where(x => x.Kind == "expense").Sum(x => x.amount) : budgetRows.Sum(x => x.spent), items = budgetRows.Take(3) },
            recent = recent.Select(row => new { row.Id, row.Kind, row.Amount, row.Currency, occurredAt = DateTime.SpecifyKind(row.OccurredAt, DateTimeKind.Utc),
                categoryName = OverviewCategory(row.CategoryId, categories.Select(c => (c.Id, c.Name, c.ParentId))), accountName = accounts.FirstOrDefault(a => a.Id == row.AccountId)?.Name ?? "" }),
            currencies = await CurrencyOptionsAsync() };
    }
    /// <summary>
    /// 账户使用标准字段筛选及分页 并固定本人边界
    /// </summary>
    /// <param name="query">标准分页与查询</param>
    /// <returns>标准分页结果</returns>
    public async Task<object> AccountPageAsync(PageQuery query)
    {
        query.EnsureValid();
        if (query.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, current.Options.MaxPageSize);
        await defaults.EnsureAsync();
        var predicate = FieldCatalog.Predicate<PersonalAccount>(query.Filters, current.Options, definitions: AccountingFields.Accounts);
        var filtered = repository.Owned<PersonalAccount>().WhereIF(predicate is not null, predicate!);
        var count = await filtered.CountAsync();
        var rows = await filtered.OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).ToPageListAsync(query.Page, query.PageSize);
        foreach (var row in rows) BaseRepository<PersonalAccount>.NormalizeUtc(row);
        var ids = rows.Select(x => x.Id).ToArray();
        var flows = ids.Length == 0 ? [] : await repository.ReadableEntries().Where(x => ids.Contains(x.AccountId)).GroupBy(x => new { x.AccountId, x.Kind })
            .Select(x => new { x.AccountId, x.Kind, amount = SqlFunc.AggregateSum(x.BaseAmount) }).ToListAsync();
        var incoming = ids.Length == 0 ? [] : await repository.ReadableEntries().Where(x => x.ToAccountId.HasValue && ids.Contains(x.ToAccountId.Value) && x.Kind == "transfer")
            .GroupBy(x => x.ToAccountId).Select(x => new { accountId = x.ToAccountId, amount = SqlFunc.AggregateSum(x.BaseAmount) }).ToListAsync();
        var profile = await defaults.EnsureAsync();
        var defaultId = await repository.Owned<PersonalAccount>().Where(x => x.Id == profile.DefaultAccountId).AnyAsync()
            ? profile.DefaultAccountId : await repository.Owned<PersonalAccount>().OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
        return new { items = rows.Select(row => new { isDefault = row.Id == defaultId, row.Id, row.Name, row.OpeningBalance, row.CreatedAt, row.UpdatedAt, row.SharedSpaceId, readOnly = false,
            balance = row.OpeningBalance + flows.Where(f => f.AccountId == row.Id).Sum(f => f.Kind == "income" ? f.amount : -f.amount) + incoming.Where(f => f.accountId == row.Id).Sum(f => f.amount) }), total = count, query.Page, query.PageSize };
    }
    /// <summary>
    /// 读取本人账户维护详情
    /// </summary>
    /// <param name="id">本人主键</param>
    /// <returns>维护记录</returns>
    public async Task<object> AccountDetailAsync(long id) => await Required<PersonalAccount>(id);
    /// <summary>默认账本偏好归当前账号，跨端共用。</summary>
    public Task<object> SetDefaultAccountAsync(long id) => unit.ExecuteAsync<object>(async () =>
    {
        var account = await Required<PersonalAccount>(id);
        await repository.EnsureWritableAsync(account);
        var profile = await defaults.EnsureAsync();
        var version = profile.UpdatedAt;
        profile.DefaultAccountId = id; Stamp(profile, false);
        await repository.UpdateAsync(profile, version);
        return new { defaultAccountId = id.ToString() };
    }, LockKey, catalog: true);
    /// <summary>
    /// 作为已获权录入动作的内部步骤创建大类或子分类
    /// </summary>
    /// <param name="input">分类名称及上级</param>
    /// <param name="entryId">编辑时关联的本人流水</param>
    /// <returns>新分类</returns>
    public Task<object> CaptureCategoryAsync(AccountingSettingInput input, long? entryId = null) => unit.ExecuteAsync<object>(async () =>
    {
        if (entryId.HasValue) await Required<AccountingEntry>(entryId.Value);
        await defaults.EnsureAsync();
        input.MonthlyBudget = 0;
        if (!string.IsNullOrWhiteSpace(input.GroupName))
        {
            if (input.ParentId.HasValue) throw new BusinessException("请选择已有大类或新建大类");
            var groupName = input.GroupName.Trim();
            var parent = await repository.Owned<AccountingCategory>().Where(x => x.ParentId == null && x.Kind == input.Kind && x.Name == groupName).FirstAsync();
            if (parent is null) parent = (AccountingCategory)await SaveSettingAsync("categories", null, new AccountingSettingInput { Name = groupName, Kind = input.Kind });
            input.ParentId = parent.Id;
        }
        return await SaveSettingAsync("categories", null, input);
    }, LockKey, catalog: true);
    /// <summary>
    /// 维护账户或分类 已使用分类不能改变类型
    /// </summary>
    /// <param name="type">accounts 或 categories</param>
    /// <param name="id">编辑主键</param>
    /// <param name="input">维护数据</param>
    /// <returns>保存记录</returns>
    public Task<object> SaveSettingAsync(string type, long? id, AccountingSettingInput input) => unit.ExecuteAsync<object>(async () =>
    {
        var name = input.Name.Trim();
        if (name.Length is < 1 or > 80 || !Money(input.OpeningBalance) || !Money(input.MonthlyBudget) || input.MonthlyBudget < 0)
            throw new BusinessException("记账名称或金额无效");
        if (type == "accounts")
        {
            if (await repository.Owned<PersonalAccount>().Where(x => x.Name == name && x.Id != (id ?? 0)).AnyAsync()) throw new BusinessException("记账名称重复");
            var row = id.HasValue ? await Required<PersonalAccount>(id.Value) : new PersonalAccount();
            var old = row.UpdatedAt; if (id.HasValue) Version(row, input.Version);
            row.Name = name; row.OpeningBalance = input.OpeningBalance; Stamp(row, !id.HasValue);
            if (id.HasValue) await repository.UpdateAsync(row, old); else await repository.InsertAsync(row);
            return row;
        }
        if (type != "categories" || input.Kind is not ("expense" or "income") || input.Kind == "income" && input.MonthlyBudget != 0) throw new BusinessException("记账分类或预算无效");
        var category = id.HasValue ? await Required<AccountingCategory>(id.Value) : new AccountingCategory();
        if (id.HasValue) await EnsureCustomCategoryAsync(category);
        if (input.ParentId.HasValue)
        {
            var parent = await Required<AccountingCategory>(input.ParentId.Value);
            if (parent.ParentId.HasValue || parent.Id == id || parent.Kind != input.Kind) throw new BusinessException("请选择同收支类型的一级分类");
        }
        if (await repository.Owned<AccountingCategory>().Where(x => x.Name == name && x.Kind == input.Kind
            && x.ParentId == input.ParentId && x.Id != (id ?? 0)).AnyAsync()) throw new BusinessException("记账名称重复");
        var version = category.UpdatedAt; if (id.HasValue) Version(category, input.Version);
        if (id.HasValue && category.Kind != input.Kind && await repository.CategoryHasEntriesAsync(id.Value)) throw new BusinessException("已使用的记账分类不能改变类型");
        if (id.HasValue && (category.Kind != input.Kind || input.ParentId.HasValue) && await repository.Owned<AccountingCategory>().Where(x => x.ParentId == id).AnyAsync()) throw new BusinessException("请先处理该分类下的子分类");
        category.Name = name; category.Kind = input.Kind; category.ParentId = input.ParentId; category.MonthlyBudget = input.MonthlyBudget; Stamp(category, !id.HasValue);
        if (id.HasValue) await repository.UpdateAsync(category, version); else await repository.InsertAsync(category);
        return category;
    }, LockKey, catalog: true);
    /// <summary>
    /// 软删除本人记录 已被有效流水引用的账户和分类禁止删除
    /// </summary>
    /// <param name="type">entries accounts categories</param>
    /// <param name="id">记录主键</param>
    /// <param name="version">原版本</param>
    /// <returns>删除任务</returns>
    public Task DeleteAsync(string type, long id, DateTime version) => unit.ExecuteAsync(async () =>
    {
        if (type == "entries")
        {
            await repository.EnsureHistoricalTransferWritableAsync(await Required<AccountingEntry>(id));
            var files = await repository.Owned<AccountingAttachment>().Where(x => x.EntryId == id).ToListAsync();
            foreach (var file in files) { BaseRepository<AccountingAttachment>.NormalizeUtc(file); var old = file.UpdatedAt; file.IsDeleted = true; Stamp(file, false); await repository.UpdateAsync(file, old); }
            await Remove<AccountingEntry>(id, version);
        }
        else if (type == "accounts")
        {
            if ((await Required<PersonalAccount>(id)).SharedSpaceId != null) throw new BusinessException("共享账本须保留共同记录，请使用退出共享功能");
            if (await repository.AccountHasEntriesAsync(id))
                throw new BusinessException("账本已有流水，不能删除");
            await Remove<PersonalAccount>(id, version);
        }
        else if (type == "categories")
        {
            await EnsureCustomCategoryAsync(await Required<AccountingCategory>(id));
            if (await repository.Owned<AccountingCategory>().Where(x => x.ParentId == id).AnyAsync()) throw new BusinessException("请先处理该分类下的子分类");
            if (await repository.CategoryHasEntriesAsync(id)) throw new BusinessException("账户或分类仍被流水引用");
            await Remove<AccountingCategory>(id, version);
        }
        else throw new BusinessException("记账维护类型无效");
        return true;
    }, LockKey, catalog: true);

    private async Task EnsureCustomCategoryAsync(AccountingCategory category)
    {
        var parent = category.ParentId is long parentId
            ? await repository.Owned<AccountingCategory>(true).Where(x => x.Id == parentId).FirstAsync()
            : null;
        if (AccountingDefaultsService.IsDefaultCategory(category, parent))
            throw new BusinessException("默认记账分类不能修改或删除");
    }
    /// <summary>
    /// 按归属及版本执行软删除
    /// </summary>
    /// <typeparam name="T">实体</typeparam>
    /// <param name="id">主键</param>
    /// <param name="version">客户端版本</param>
    /// <returns>更新任务</returns>
    private async Task Remove<T>(long id, DateTime version) where T : BaseEntity, new()
    {
        var row = await Required<T>(id); Version(row, version); var old = row.UpdatedAt; row.IsDeleted = true; Stamp(row, false);
        if (await repository.UpdateAsync(row, old) != 1) throw new BusinessException("记账记录已变更 请刷新后重试", HttpStatusCode.Conflict);
    }
    /// <summary>
    /// 导出当前筛选或空白模板 使用中文且保留请求标识供重复导入识别
    /// </summary>
    /// <param name="q">筛选</param>
    /// <param name="template">是否模板</param>
    /// <returns>Excel 字节</returns>
    public async Task<byte[]> ExportAsync(AccountingQuery q, bool template = false)
    {
        ValidateQuery(q);
        var maximum = Math.Min(10000, limits.MaxExportRows);
        var rows = template ? new List<AccountingEntry>() : await repository.Filtered(q).OrderBy(x => x.OccurredAt, OrderByType.Desc).Take(maximum + 1).ToListAsync();
        if (rows.Count > maximum) throw new BusinessException("单次最多导出 {0} 行", HttpStatusCode.BadRequest, maximum);
        var accounts = await repository.Owned<PersonalAccount>(true).ToListAsync(); var categories = await repository.VisibleCategories(true).ToListAsync();
        using var table = WorkbookFiles.Table<AccountingWorkbookRow>(typeof(AccountingEntry), "ClientRequestId", "Kind", "Amount", "AccountName", "ToAccountName", "CategoryPath", "OccurredAt", "Remark", "Merchant", "Tags", "Image1", "Image2", "Image3", "Image4", "Image5", "Currency", "ExchangeRate", "BaseAmount");
        using var bodies = WorkbookFiles.Table<AccountingWorkbookRow>(typeof(AccountingEntry), "ClientRequestId", "Part", "Content");
        long expanded = 0;
        foreach (var row in rows)
        {
            table.Rows.Add(row.ClientRequestId, ApiMessages.Text(row.Kind == "expense" ? "支出" : row.Kind == "income" ? "收入" : "转账"), row.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            accounts.FirstOrDefault(a => a.Id == row.AccountId)?.Name, accounts.FirstOrDefault(a => a.Id == row.ToAccountId)?.Name,
            CategoryPath(categories.FirstOrDefault(c => c.Id == row.CategoryId), categories), DateTime.SpecifyKind(row.OccurredAt, DateTimeKind.Utc).ToString("O"), row.Remark, row.Merchant, row.Tags, null, null, null, null, null, row.Currency, row.ExchangeRate.ToString(CultureInfo.InvariantCulture), row.BaseAmount.ToString("0.00", CultureInfo.InvariantCulture));
            expanded += Encoding.UTF8.GetByteCount(row.Content);
            if (expanded > limits.MaxExpandedBytes) throw new BusinessException("工作簿内容过大");
            for (int offset = 0, part = 1; offset < row.Content.Length; part++)
            {
                var length = Math.Min(30000, row.Content.Length - offset);
                if (offset + length < row.Content.Length && char.IsHighSurrogate(row.Content[offset + length - 1])) length--;
                bodies.Rows.Add(row.ClientRequestId, part, row.Content.Substring(offset, length)); offset += length;
            }
        }
        using var stream = new MemoryStream();
        await MiniExcel.SaveAsAsync(stream, new Dictionary<string, object> { [ApiMessages.Text("流水")] = table, [ApiMessages.Text("详细说明")] = bodies });
        var ids = rows.Select(x => x.Id).ToArray();
        var files = ids.Length == 0 ? [] : await repository.Owned<AccountingAttachment>().Where(x => ids.Contains(x.EntryId)).OrderBy(x => x.Id).ToListAsync();
        var pictures = new List<MiniExcelPicture>(); long imageBytes = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            var images = files.Where(x => x.EntryId == rows[index].Id && new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" }.Contains(Path.GetExtension(x.FileName).ToLowerInvariant())).Take(5).ToArray();
            for (var photo = 0; photo < images.Length; photo++)
            {
                var image = images[photo]; imageBytes += image.Length;
                if (imageBytes > limits.MaxExpandedBytes) throw new BusinessException("工作簿内容过大");
                await using var original = await storage.OpenReadAsync(image.StorageKey);
                using var data = new MemoryStream(); var buffer = new byte[81920]; int read;
                while ((read = await original.ReadAsync(buffer)) > 0)
                {
                    if (data.Length + read > image.Length || data.Length + read > limits.MaxUploadBytes) throw new BusinessException("记账附件为空或超过数量及大小限制");
                    data.Write(buffer, 0, read);
                }
                var bytes = data.ToArray();
                if (bytes.LongLength != image.Length || !ValidImage(image.FileName, bytes.Take(32).ToArray())) throw new BusinessException("记账录入内容无效");
                pictures.Add(new MiniExcelPicture { ImageBytes = ImageFiles.WorkbookThumbnail(bytes), PictureType = "image/png",
                    SheetName = ApiMessages.Text("流水"), CellAddress = ((char)('K' + photo)).ToString() + (index + 2), WidthPx = 112, HeightPx = 88 });
            }
        }
        if (pictures.Count > 0) EmbedPictures(stream, pictures);
        return stream.ToArray();
    }
    /// <summary>
    /// 原子导入 xlsx 所有数据有效才提交 不自动创建账户或分类
    /// </summary>
    /// <param name="file">工作簿</param>
    /// <returns>新增及重复数量</returns>
    public async Task<object> ImportAsync(IFormFile file)
    {
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || file.Length <= 0 || file.Length > Math.Min(limits.MaxUploadBytes, 10 * 1024 * 1024)) throw new BusinessException("请上传大小有效的 xlsx 记账文件");
        List<IDictionary<string, object>> rows;
        var bodies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var stream = await WorkbookFiles.ReadAsync(file, limits);
            var first = WorkbookFiles.Validate(stream, limits); stream.Position = 0;
            var normalize = WorkbookFiles.Mapper<AccountingWorkbookRow>(typeof(AccountingEntry));
            WorkbookFiles.ValidateHeaders(stream, first, normalize);
            rows = MiniExcel.Query(stream, useHeaderRow: true, sheetName: first).Take(2001).Select(x => normalize((IDictionary<string, object>)x)).ToList();
            stream.Position = 0;
            if (WorkbookFiles.Sheet(MiniExcel.GetSheetNames(stream), "详细说明") is { } bodySheet)
            {
                stream.Position = 0; WorkbookFiles.Validate(stream, limits, bodySheet);
                WorkbookFiles.ValidateHeaders(stream, bodySheet, normalize);
                var chunks = MiniExcel.Query(stream, useHeaderRow: true, sheetName: bodySheet).Take(100001).Select(x => normalize((IDictionary<string, object>)x)).ToList();
                if (chunks.Count > 100000) throw new BusinessException("记账工作簿字段无效");
                foreach (var group in chunks.GroupBy(x => Convert.ToString(x["ClientRequestId"]) ?? ""))
                {
                    if (!Guid.TryParseExact(group.Key, "D", out var key)) throw new BusinessException("记账工作簿字段无效");
                    var ordered = group.OrderBy(x => Convert.ToInt32(x["Part"])).ToArray();
                    if (ordered.Where((x, index) => Convert.ToInt32(x["Part"]) != index + 1).Any()) throw new BusinessException("记账工作簿字段无效");
                    bodies.Add(key.ToString("D"), string.Concat(ordered.Select(x => Convert.ToString(x["Content"]))));
                }
            }
        }
        catch { throw new BusinessException("记账工作簿格式无效"); }
        if (rows.Count is < 1 or > 2000) throw new BusinessException("记账导入需包含一至两千条流水");
        return await unit.ExecuteAsync<object>(async () =>
        {
            var accounts = await repository.Owned<PersonalAccount>().ToListAsync(); var categories = await repository.VisibleCategories().ToListAsync();
            var inserted = 0; var skipped = 0;
            foreach (var row in rows)
            {
                string Cell(string key) => row.TryGetValue(key, out var value) ? Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? "" : "";
                var kind = Cell("Kind") switch { var value when value == "expense" || WorkbookFiles.Matches("支出", value) => "expense", var value when value == "income" || WorkbookFiles.Matches("收入", value) => "income", var value when value == "transfer" || WorkbookFiles.Matches("转账", value) => "transfer", _ => "" };
                if (!decimal.TryParse(Cell("Amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                    || !DateTimeOffset.TryParse(Cell("OccurredAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                    || !Guid.TryParseExact(Cell("ClientRequestId"), "D", out var request)) throw new BusinessException("记账工作簿字段无效");
                var key = request.ToString("D");
                var matchingAccounts = accounts.Where(a => a.Name == Cell("AccountName")).ToArray();
                if (matchingAccounts.Length != 1) throw new BusinessException("账本名称重复或不存在，请核对后导入");
                var selectedAccount = matchingAccounts[0];
                var previous = await repository.RequestAsync(key);
                var categoryPath = Cell("CategoryPath");
                var category = categories.Where(c => c.Kind == kind && CategoryPath(c, categories) == categoryPath
                        && (c.Id == previous?.CategoryId || c.CreatedByUserId == selectedAccount.CreatedByUserId || c.CreatedByUserId == current.Id))
                    .OrderByDescending(c => c.Id == previous?.CategoryId)
                    .ThenByDescending(c => c.CreatedByUserId == selectedAccount.CreatedByUserId).ThenBy(c => c.Id).FirstOrDefault();
                if (kind != "transfer" && category is null) throw new BusinessException("记账工作簿字段无效");
                var input = new AccountingInput { Kind = kind, Currency = string.IsNullOrEmpty(Cell("Currency")) ? "CNY" : Cell("Currency"),
                    ImportExchangeRate = string.IsNullOrEmpty(Cell("ExchangeRate")) ? null : decimal.Parse(Cell("ExchangeRate"), CultureInfo.InvariantCulture), Amount = amount, AccountId = selectedAccount.Id,
                    ToAccountId = accounts.FirstOrDefault(a => a.Name == Cell("ToAccountName"))?.Id, CategoryId = category?.Id,
                    OccurredAt = time.UtcDateTime, Remark = Cell("Remark"), ClientRequestId = key, Source = "import", Merchant = Cell("Merchant"), Tags = Cell("Tags"), Content = bodies.GetValueOrDefault(key, "") };
                if (input.AccountId == 0) throw new BusinessException("记账工作簿字段无效");
                if (kind == "transfer" && (Cell("CategoryPath").Length > 0 || input.ToAccountId is null)
                    || kind != "transfer" && Cell("ToAccountName").Length > 0) throw new BusinessException("记账工作簿字段无效");

                if (previous is not null)
                {
                    if (previous.Kind != input.Kind || previous.Amount != input.Amount || previous.Currency != input.Currency || previous.AccountId != input.AccountId || previous.ToAccountId != input.ToAccountId || previous.CategoryId != input.CategoryId
                        || previous.OccurredAt.Ticks != input.OccurredAt.Ticks || previous.Remark != input.Remark || previous.Content != input.Content || previous.Merchant != input.Merchant || previous.Tags != input.Tags) throw new BusinessException("记账请求标识已用于其他内容", HttpStatusCode.Conflict);
                    skipped++; continue;
                }
                await SaveAsync(null, input); inserted++;
            }
            return new { inserted, skipped };
        }, LockKey, catalog: true);
    }
    /// <summary>
    /// 工作簿以完整分类路径区分不同大类下的同名分类
    /// </summary>
    /// <param name="category">当前分类</param>
    /// <param name="all">本人分类集合</param>
    /// <returns>大类与子分类路径</returns>
    private static string CategoryPath(AccountingCategory? category, List<AccountingCategory> all)
    {
        if (category is null) return "";
        var parent = all.FirstOrDefault(x => x.Id == category.ParentId);
        return parent is null ? category.Name : parent.Name + " / " + category.Name;
    }
    /// <summary>
    /// 读取本人持久化模板 同时供录入内部调用
    /// </summary>
    /// <param name="type">模板类型</param>
    /// <param name="compact">录入仅返回快捷操作必要字段</param>
    /// <returns>模板内容与版本</returns>
    public async Task<object> TemplatesAsync(string type, bool compact = false)
    {
        if (type is not ("entry" or "budget")) throw new BusinessException("记账维护类型无效");
        var rows = await repository.Owned<AccountingTemplate>().Where(x => x.Type == type).OrderBy(x => x.CreatedAt).ToListAsync();
        if (compact) return rows.Select(row => { var content = JsonSerializer.Deserialize<AccountingTemplateInput>(row.Payload)!;
            return new { row.Id, row.Name, content = new { content.Kind, content.CategoryId, content.Amount, content.Currency, content.Tags } }; });
        return rows.Select(row => { BaseRepository<AccountingTemplate>.NormalizeUtc(row); return new { row.Id, row.Name, row.Type, row.UpdatedAt,
            content = JsonSerializer.Deserialize<AccountingTemplateInput>(row.Payload)! }; }).ToArray();
    }
    /// <summary>
    /// 校验一级支出分类并保存名称 防止跨本人模板引用
    /// </summary>
    /// <param name="items">完整预算项</param>
    /// <returns>标准化预算项</returns>
    private async Task<List<AccountingBudgetItem>> BudgetItems(List<AccountingBudgetItem>? items)
    {
        if (items is null || items.Count > 300 || items.Select(x => x.CategoryId).Distinct().Count() != items.Count || items.Any(x => !Money(x.Amount) || x.Amount < 0))
            throw new BusinessException("记账分类或预算无效");
        var roots = await repository.Owned<AccountingCategory>().Where(x => x.ParentId == null && x.Kind == "expense").ToListAsync();
        foreach (var item in items)
            item.Name = roots.FirstOrDefault(x => x.Id == item.CategoryId)?.Name ?? throw new BusinessException("请选择与收支类型一致的分类");
        return items;
    }
    /// <summary>
    /// 按版本保存快捷或预算模板 配置上限防止无限增长
    /// </summary>
    /// <param name="id">已有模板</param>
    /// <param name="input">模板内容</param>
    /// <returns>本人模板</returns>
    public Task<object> SaveTemplateAsync(long? id, AccountingTemplateInput input) => unit.ExecuteAsync<object>(async () =>
    {
        if (!Validator.TryValidateObject(input, new ValidationContext(input), [], true) || string.IsNullOrWhiteSpace(input.Name)) throw new BusinessException("记账工作簿字段无效");
        input.Tags ??= "";
        var templateCurrency = await CurrencyAsync(input.Currency);
        if (input.Type == "entry" && decimal.Round(input.Amount, templateCurrency.Decimals) != input.Amount) throw new BusinessException("币种金额精度无效");
        if (input.Type == "entry")
        {
            if (input.Kind is not ("expense" or "income") || !Money(input.Amount) || input.Amount <= 0 || (await Required<AccountingCategory>(input.CategoryId)).Kind != input.Kind)
                throw new BusinessException("请选择具体分类并填写金额");
            if (await repository.CategoryHasChildrenAsync(input.CategoryId))
                throw new BusinessException("请选择具体子分类");
            input.Items = [];
        }
        else if (input.Type == "budget") input.Items = await BudgetItems(input.Items);
        else throw new BusinessException("记账维护类型无效");
        var row = id.HasValue ? await Required<AccountingTemplate>(id.Value) : new AccountingTemplate();
        if (id.HasValue) { Version(row, input.Version); if (row.Type != input.Type) throw new BusinessException("记账维护类型无效"); }
        if (!id.HasValue && await repository.Owned<AccountingTemplate>().CountAsync() >= 300) throw new BusinessException("模板数量已达上限");
        if (await repository.Owned<AccountingTemplate>().Where(x => x.Id != row.Id && x.Type == input.Type && x.Name == input.Name.Trim()).AnyAsync()) throw new BusinessException("模板名称已存在");
        var version = row.UpdatedAt; row.Name = input.Name.Trim(); row.Type = input.Type; row.Payload = JsonSerializer.Serialize(input); Stamp(row, !id.HasValue);
        if (id.HasValue) { if (await repository.UpdateAsync(row, version) != 1) throw new BusinessException("记账记录已变更 请刷新后重试"); }
        else await repository.InsertAsync(row);
        return new { row.Id, row.Name, row.Type, row.UpdatedAt, content = input };
    }, LockKey, catalog: true);
    /// <summary>
    /// 软删除本人模板 不改动已生成流水与预算
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <param name="version">并发版本</param>
    /// <param name="type">由当前页面权限限定的模板类型</param>
    /// <returns>删除任务</returns>
    public Task DeleteTemplateAsync(long id, DateTime version, string type) => unit.ExecuteAsync(async () =>
    {
        if ((await Required<AccountingTemplate>(id)).Type != type) throw new BusinessException("记账维护类型无效");
        await Remove<AccountingTemplate>(id, version); return true;
    }, LockKey, catalog: true);
    /// <summary>
    /// 确认快捷记账后使用服务器时间写入 重试保持同一条流水
    /// </summary>
    /// <param name="id">快捷模板</param>
    /// <param name="input">账户及幂等标识</param>
    /// <returns>已保存流水</returns>
    public Task<AccountingEntry> QuickAsync(long id, AccountingQuickInput input) => unit.ExecuteAsync(async () =>
    {
        var template = await Required<AccountingTemplate>(id);
        if (template.Type != "entry" || !Guid.TryParseExact(input.ClientRequestId, "D", out var request)) throw new BusinessException("记账录入内容无效");
        var content = JsonSerializer.Deserialize<AccountingTemplateInput>(template.Payload)!;
        var key = request.ToString("D");
        var previous = await repository.RequestAsync(key);
        if (previous is not null)
        {
            if (previous.IsDeleted || previous.Kind != content.Kind || previous.Currency != content.Currency || previous.CategoryId != content.CategoryId || previous.Amount != content.Amount || previous.Tags != content.Tags
                  || previous.Source != input.Source || input.AccountId != 0 && previous.AccountId != input.AccountId) throw new BusinessException("记账请求标识已用于其他内容");
            return previous;
        }
        return await SaveAsync(null, new AccountingInput { Kind = content.Kind, Currency = content.Currency, Amount = content.Amount, CategoryId = content.CategoryId,
              AccountId = input.AccountId, Tags = content.Tags, OccurredAt = DateTime.UtcNow, ClientRequestId = key, Source = input.Source });
    }, LockKey, catalog: true);
    /// <summary>
    /// 创建录入必需账户 由已获权记账动作受控调用
    /// </summary>
    /// <param name="input">账户名称</param>
    /// <param name="entryId">编辑入口关联的本人流水</param>
    /// <returns>本人新账户</returns>
    public Task<object> CaptureAccountAsync(AccountingSettingInput input, long? entryId = null) => unit.ExecuteAsync<object>(async () =>
    {
        if (entryId.HasValue) await Required<AccountingEntry>(entryId.Value);
        return await SaveSettingAsync("accounts", null, new AccountingSettingInput { Name = input.Name });
    }, LockKey, catalog: true);
    /// <summary>
    /// 校验业务月份字符串 避免不受控历史分区
    /// </summary>
    /// <param name="month">业务月份</param>
    private static void BudgetMonth(string month)
    {
        if (!DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || date.Year < 1900)
            throw new BusinessException("记账统计月份无效");
    }
    /// <summary>固定预算复用已有快照存储，保留修改历史；不改变 Web 月度快照。</summary>
    private async Task<AccountingBudget?> BudgetSnapshotAsync(string month, bool recurring, DateTime? until = null)
    {
        if (recurring)
        {
            // 当月修改向后沿用，查看过去月份时不采用未来修改的额度。
            var saved = await repository.Owned<AccountingBudget>().Where(x => x.Month == "default")
                .WhereIF(until.HasValue, x => x.CreatedAt < until!.Value).OrderBy(x => x.Id, OrderByType.Desc).FirstAsync();
            if (saved is not null) return BaseRepository<AccountingBudget>.NormalizeUtc(saved);
        }
        return BaseRepository<AccountingBudget>.NormalizeUtc(await repository.Owned<AccountingBudget>().Where(x => x.Month == month).OrderBy(x => x.Id, OrderByType.Desc).FirstAsync());
    }
    /// <summary>读取预算及一级分类的当月实际支出。</summary>
    public async Task<object> BudgetAsync(string month, DateTime from, DateTime until, bool recurring = false)
    {
        BudgetMonth(month);
        if (from.Kind != DateTimeKind.Utc || until.Kind != DateTimeKind.Utc || until <= from || (until - from).TotalDays > 32) throw new BusinessException("记账统计月份无效");
        await defaults.EnsureAsync();
        var allCategories = await repository.Owned<AccountingCategory>()
            .OrderBy(x => x.CreatedAt).OrderBy(x => x.Id).ToListAsync();
        // 相同路径的旧副本沿用原分类编号汇总，区分同名大类和子分类。
        var categoriesById = allCategories.ToDictionary(x => x.Id);
        var categoryGroups = allCategories.GroupBy(x => (x.Kind, x.Name.Trim(),
            Parent: x.ParentId is long parentId ? categoriesById.GetValueOrDefault(parentId)?.Name.Trim() : null)).ToArray();
        var canonicalIds = categoryGroups.SelectMany(group => group.Select(x => (x.Id, KeepId: group.First().Id)))
            .ToDictionary(x => x.Id, x => x.KeepId);
        var categories = categoryGroups.Select(group =>
        {
            var category = BaseRepository<AccountingCategory>.NormalizeUtc(group.First())!;
            category.IsDefault = AccountingDefaultsService.IsDefaultCategory(category,
                category.ParentId is long parentId ? categoriesById.GetValueOrDefault(parentId) : null);
            category.ParentId = group.Any(x => !x.ParentId.HasValue) ? null
                : canonicalIds.GetValueOrDefault(category.ParentId!.Value, category.ParentId.Value);
            return category;
        }).ToArray();
        var byId = categories.ToDictionary(x => x.Id);
        var saved = await BudgetSnapshotAsync(month, recurring, until);
        var items = saved is null ? new List<AccountingBudgetItem>() : JsonSerializer.Deserialize<List<AccountingBudgetItem>>(saved.Payload)!;
        var budgetItems = items.Where(x => x.CategoryId != 0).GroupBy(x => canonicalIds.GetValueOrDefault(x.CategoryId, x.CategoryId))
            .Select(group => new { categoryId = group.Key, name = byId.GetValueOrDefault(group.Key)?.Name ?? group.First().Name, amount = group.Sum(x => x.Amount) });
        var totals = await repository.Owned<AccountingEntry>().Where(x => x.Kind == "expense" && x.OccurredAt >= from && x.OccurredAt < until)
            .GroupBy(x => x.CategoryId).Select(x => new { x.CategoryId, amount = SqlFunc.AggregateSum(x.BaseAmount) }).ToListAsync();
        var spentByRoot = totals.Where(x => x.CategoryId.HasValue && canonicalIds.ContainsKey(x.CategoryId.Value))
            .GroupBy(x =>
            {
                var category = byId[canonicalIds[x.CategoryId!.Value]];
                return category.ParentId ?? category.Id;
            }).ToDictionary(group => group.Key, group => group.Sum(x => x.amount));
        return new { categories, items = budgetItems, total = items.FirstOrDefault(x => x.CategoryId == 0)?.Amount ?? items.Sum(x => x.Amount),
            version = saved?.UpdatedAt, spent = categories.Where(c => c.ParentId == null && c.Kind == "expense")
                .Select(c => new { categoryId = c.Id, amount = spentByRoot.GetValueOrDefault(c.Id) }) };
    }
    /// <summary>
    /// 新增不可变月度快照 并发编辑时检查上一版本
    /// </summary>
    /// <param name="input">月份额度及上一版本</param>
    /// <returns>新版本</returns>
    public Task<object> SaveBudgetAsync(AccountingBudgetInput input) => unit.ExecuteAsync<object>(async () =>
    {
        BudgetMonth(input.Month);
        var latest = await BudgetSnapshotAsync(input.Month, input.Recurring);
        if (latest is not null) Version(latest, input.Version);
        else if (input.Version.HasValue) throw new BusinessException("记账记录已变更 请刷新后重试");
        var items = await BudgetItems(input.Items);
        if (input.Recurring)
        {
            var total = input.Total ?? items.Sum(x => x.Amount);
            if (!Money(total) || total < items.Sum(x => x.Amount)) throw new BusinessException("总预算不能小于分类预算之和");
            items.Insert(0, new AccountingBudgetItem { CategoryId = 0, Name = "月度总预算", Amount = total });
        }
        var row = new AccountingBudget { Month = input.Recurring ? "default" : input.Month, Payload = JsonSerializer.Serialize(items) }; Stamp(row, true);
        await repository.InsertAsync(row); return new { version = row.UpdatedAt };
    }, LockKey, catalog: true);
    /// <summary>
    /// 分页读取本人预算历史快照 不覆盖任何历史配置
    /// </summary>
    /// <param name="query">标准分页</param>
    /// <returns>历史记录</returns>
    public async Task<object> BudgetHistoryAsync(PageQuery query)
    {
        query.EnsureValid(); if (query.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, current.Options.MaxPageSize);
        var filter = FieldCatalog.Predicate<AccountingBudget>(query.Filters, current.Options, definitions: AccountingFields.BudgetHistory);
        var records = repository.Owned<AccountingBudget>().Where(x => x.Month != "default").WhereIF(filter is not null, filter!); var total = await records.CountAsync();
        var rows = await records.OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(query.Page, query.PageSize);
        return new { items = rows.Select(row => { BaseRepository<AccountingBudget>.NormalizeUtc(row); return new { row.Id, row.Month, row.CreatedAt,
            items = JsonSerializer.Deserialize<List<AccountingBudgetItem>>(row.Payload)! }; }), total, query.Page, query.PageSize };
    }

    /// <summary>
    /// 快捷模板使用标准字段查询与分页
    /// </summary>
    /// <param name="query">标准查询</param>
    /// <returns>配置列表</returns>
    public async Task<object> TemplatePageAsync(PageQuery query)
    {
        query.EnsureValid(); if (query.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, current.Options.MaxPageSize);
        var filter = FieldCatalog.Predicate<AccountingTemplate>(query.Filters, current.Options, definitions: AccountingFields.Templates);
        var source = repository.Owned<AccountingTemplate>().Where(x => x.Type == "entry").WhereIF(filter is not null, filter!);
        var total = await source.CountAsync(); var rows = await source.OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(query.Page, query.PageSize);
        return new { items = rows.Select(TemplateView), total, query.Page, query.PageSize };
    }
    /// <summary>
    /// 模板配置公开投影
    /// </summary>
    /// <param name="row">本人模板</param>
    /// <returns>配置字段</returns>
    private static object TemplateView(AccountingTemplate row)
    {
        BaseRepository<AccountingTemplate>.NormalizeUtc(row); var content = JsonSerializer.Deserialize<AccountingTemplateInput>(row.Payload)!;
        return new { row.Id, row.Name, row.CreatedAt, row.UpdatedAt, content.Kind, content.CategoryId, content.Amount, content.Currency, content.Tags };
    }
    /// <summary>
    /// 读取本人快捷模板详情
    /// </summary>
    /// <param name="id">模板标识</param>
    /// <returns>配置详情</returns>
    public async Task<object> TemplateDetailAsync(long id)
    {
        var row = await Required<AccountingTemplate>(id); if (row.Type != "entry") throw new BusinessException("记账维护类型无效");
        return TemplateView(row);
    }

    /// <summary>
    /// 将缩略图嵌入原生 Excel 绘图关系 保持行列尺寸与五个图片列一致
    /// </summary>
    /// <param name="stream">已生成的工作簿</param>
    /// <param name="pictures">标准 PNG 缩略图</param>
    private static void EmbedPictures(Stream stream, List<MiniExcelPicture> pictures)
    {
        stream.Position = 0; using var archive = new ZipArchive(stream, ZipArchiveMode.Update, true);
        XNamespace sheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
        XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace content = "http://schemas.openxmlformats.org/package/2006/content-types";
        var drawing = new XElement(xdr + "wsDr", new XAttribute(XNamespace.Xmlns + "a", a), new XAttribute(XNamespace.Xmlns + "r", r));
        var relationships = new XElement(rel + "Relationships");
        for (var index = 0; index < pictures.Count; index++)
        {
            var picture = pictures[index]; var name = "accounting-" + index + ".png"; var id = "image" + index;
            using (var image = archive.CreateEntry("xl/media/" + name).Open()) image.Write(picture.ImageBytes);
            relationships.Add(new XElement(rel + "Relationship", new XAttribute("Id", id), new XAttribute("Type", r.NamespaceName + "/image"), new XAttribute("Target", "../media" + name)));
            var col = picture.CellAddress[0] - 'A'; var row = int.Parse(picture.CellAddress[1..], CultureInfo.InvariantCulture) - 1;
            var width = picture.WidthPx * 9525L; var height = picture.HeightPx * 9525L;
            drawing.Add(new XElement(xdr + "oneCellAnchor",
                new XElement(xdr + "from", new XElement(xdr + "col", col), new XElement(xdr + "colOff", 0), new XElement(xdr + "row", row), new XElement(xdr + "rowOff", 0)),
                new XElement(xdr + "ext", new XAttribute("cx", width), new XAttribute("cy", height)),
                new XElement(xdr + "pic",
                    new XElement(xdr + "nvPicPr", new XElement(xdr + "cNvPr", new XAttribute("id", index + 1), new XAttribute("name", name)),
                        new XElement(xdr + "cNvPicPr", new XElement(a + "picLocks", new XAttribute("noChangeAspect", 1)))),
                    new XElement(xdr + "blipFill", new XElement(a + "blip", new XAttribute(r + "embed", id)), new XElement(a + "stretch", new XElement(a + "fillRect"))),
                    new XElement(xdr + "spPr", new XElement(a + "xfrm", new XElement(a + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                        new XElement(a + "ext", new XAttribute("cx", width), new XAttribute("cy", height))), new XElement(a + "prstGeom", new XAttribute("prst", "rect"), new XElement(a + "avLst")))),
                new XElement(xdr + "clientData")));
        }
        WriteXml(archive, "xl/drawings/accounting.xml", new XDocument(drawing));
        WriteXml(archive, "xl/drawings/_rels/accounting.xml.rels", new XDocument(relationships));
        XDocument sheet; using (var input = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open()) sheet = XDocument.Load(input);
        foreach (var row in sheet.Descendants(sheetNs + "row").Where(x => (int?)x.Attribute("r") > 1)) { row.SetAttributeValue("ht", 72); row.SetAttributeValue("customHeight", 1); }
        var columns = sheet.Root!.Element(sheetNs + "cols");
        if (columns is null) { columns = new XElement(sheetNs + "cols"); sheet.Root.Element(sheetNs + "sheetData")!.AddBeforeSelf(columns); }
        foreach (var column in columns.Elements().Where(x => (int?)x.Attribute("max") >= 11).ToArray())
            if ((int?)column.Attribute("min") < 11) column.SetAttributeValue("max", 10); else column.Remove();
        columns.Add(new XElement(sheetNs + "col", new XAttribute("min", 11), new XAttribute("max", 15), new XAttribute("width", 18), new XAttribute("customWidth", 1)));
        var drawingNode = new XElement(sheetNs + "drawing", new XAttribute(r + "id", "accountingPictures"));
        var trailing = sheet.Root.Elements().FirstOrDefault(x => x.Name.LocalName is "tableParts" or "extLst");
        if (trailing is null) sheet.Root.Add(drawingNode); else trailing.AddBeforeSelf(drawingNode);
        WriteXml(archive, "xl/worksheets/sheet1.xml", sheet);
        var sheetRels = new XDocument(new XElement(rel + "Relationships"));
        if (archive.GetEntry("xl/worksheets/_rels/sheet1.xml.rels") is {} existing) { using var input = existing.Open(); sheetRels = XDocument.Load(input); }
        sheetRels.Root!.Add(new XElement(rel + "Relationship", new XAttribute("Id", "accountingPictures"), new XAttribute("Type", r.NamespaceName + "/drawing"), new XAttribute("Target", "../drawings/accounting.xml")));
        WriteXml(archive, "xl/worksheets/_rels/sheet1.xml.rels", sheetRels);
        XDocument types; using (var input = archive.GetEntry("[Content_Types].xml")!.Open()) types = XDocument.Load(input);
        if (!types.Root!.Elements().Any(x => (string?)x.Attribute("Extension") == "png")) types.Root.Add(new XElement(content + "Default", new XAttribute("Extension", "png"), new XAttribute("ContentType", "image/png")));
        types.Root.Add(new XElement(content + "Override", new XAttribute("PartName", "/xl/drawings/accounting.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.drawing+xml")));
        WriteXml(archive, "[Content_Types].xml", types);
    }
    /// <summary>
    /// 覆盖工作簿内部 XML 不写入磁盘或外部路径
    /// </summary>
    /// <param name="archive">工作簿容器</param>
    /// <param name="path">受控内部名称</param>
    /// <param name="document">新内容</param>
    private static void WriteXml(ZipArchive archive, string path, XDocument document)
    {
        archive.GetEntry(path)?.Delete(); using var output = archive.CreateEntry(path).Open(); document.Save(output);
    }

    /// <summary>
    /// 请求内复用数据库汇率 不缓存跨请求编辑结果
    /// </summary>
    private List<AccountingCurrency>? currencyCache;
    /// <summary>
    /// 获取当前本人汇率表
    /// </summary>
    /// <returns>币种配置</returns>
    private async Task<List<AccountingCurrency>> CurrenciesAsync()
    {
        await defaults.EnsureAsync();
        return currencyCache ??= await repository.Owned<AccountingCurrency>().OrderBy(x => x.Code).ToListAsync();
    }
    /// <summary>
    /// 读取当前币种并保持流水历史汇率独立
    /// </summary>
    /// <param name="code">币种编码</param>
    /// <returns>持久化币种</returns>
    private async Task<AccountingCurrency> CurrencyAsync(string code) => (await CurrenciesAsync()).FirstOrDefault(x => x.Code == code) ?? throw new BusinessException("币种无效");
    /// <summary>
    /// 返回录入与汇总必要的汇率字段
    /// </summary>
    /// <returns>公开报价</returns>
    private async Task<object> CurrencyOptionsAsync() => (await CurrenciesAsync()).Select(x => new { x.Code, x.Name, x.Decimals, x.ExchangeRate });
    /// <summary>
    /// 构造概况需要的分类路径 不返回完整分类实体
    /// </summary>
    /// <param name="id">分类标识</param>
    /// <param name="categories">必要分类字段</param>
    /// <returns>分类路径</returns>
    private static string OverviewCategory(long? id, IEnumerable<(long Id, string Name, long? ParentId)> categories)
    {
        var child = categories.FirstOrDefault(x => x.Id == id);
        var parent = categories.FirstOrDefault(x => x.Id == child.ParentId);
        return child.Name is null ? "转账" : parent.Name is null ? child.Name : parent.Name + " / " + child.Name;
    }
    /// <summary>
    /// 汇率配置使用标准查询和分页
    /// </summary>
    /// <param name="query">标准查询</param>
    /// <returns>汇率列表</returns>
    public async Task<object> CurrencyPageAsync(PageQuery query)
    {
        query.EnsureValid(); if (query.PageSize > current.Options.MaxPageSize) throw new BusinessException("每页不能超过 {0} 条", HttpStatusCode.BadRequest, current.Options.MaxPageSize);
        await defaults.EnsureAsync(); var filter = FieldCatalog.Predicate<AccountingCurrency>(query.Filters, current.Options, definitions: AccountingFields.Currencies);
        var source = repository.Owned<AccountingCurrency>().WhereIF(filter is not null, filter!); var total = await source.CountAsync();
        var items = await source.OrderBy(x => x.Code).ToPageListAsync(query.Page, query.PageSize); foreach (var item in items) BaseRepository<AccountingCurrency>.NormalizeUtc(item);
        return new { items = items.Select(CurrencyView), total, query.Page, query.PageSize };
    }
    /// <summary>
    /// 新增本人币种并防止编码重复
    /// </summary>
    /// <param name="input">币种与报价</param>
    /// <returns>新增币种</returns>
    public async Task<object> CreateCurrencyAsync(AccountingCurrencyCreateInput input)
    {
        await defaults.EnsureAsync();
        return await unit.ExecuteAsync<object>(async () =>
        {
            var code = (input.Code ?? "").Trim().ToUpperInvariant();
            if (code.Length != 3 || code.Any(c => c < 'A' || c > 'Z')) throw new BusinessException("币种编码无效");
            if (input.Decimals < 0 || input.Decimals > 2) throw new BusinessException("币种金额精度无效");
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 80 || input.QuotedRate <= 0 || input.QuotedRate > 1000000
                || decimal.Round(input.QuotedRate, 4) != input.QuotedRate || code == "CNY" && input.QuotedRate != 1) throw new BusinessException("汇率无效");
            if (await repository.Owned<AccountingCurrency>(true).Where(x => x.Code == code).AnyAsync()) throw new BusinessException("币种编码已存在");
            var direction = CurrencyQuoteDirection(code, input.QuoteDirection);
            var row = new AccountingCurrency { Code = code, Name = input.Name.Trim(), Decimals = input.Decimals, QuoteDirection = direction,
                ExchangeRate = direction == "cny-to-foreign" ? decimal.Round(1m / input.QuotedRate, 12, MidpointRounding.AwayFromZero) : input.QuotedRate };
            Stamp(row, true); await repository.InsertAsync(row); currencyCache = null;
            return CurrencyView(row);
        }, LockKey, catalog: true);
    }
    /// <summary>
    /// 按版本修改汇率 人民币作为基准固定为一
    /// </summary>
    /// <param name="id">本人汇率</param>
    /// <param name="input">名称与汇率</param>
    /// <returns>更新后的币种</returns>
    public Task<object> SaveCurrencyAsync(long id, AccountingCurrencyInput input) => unit.ExecuteAsync<object>(async () =>
    {
        var row = await Required<AccountingCurrency>(id); Version(row, input.Version);
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 80 || input.QuotedRate <= 0 || input.QuotedRate > 1000000
            || decimal.Round(input.QuotedRate, 4) != input.QuotedRate || row.Code == "CNY" && input.QuotedRate != 1) throw new BusinessException("汇率无效");
        var direction = CurrencyQuoteDirection(row.Code, input.QuoteDirection ?? row.QuoteDirection);
        var version = row.UpdatedAt; row.Name = input.Name.Trim(); row.QuoteDirection = direction; row.ExchangeRate = direction == "cny-to-foreign" ? decimal.Round(1m / input.QuotedRate, 12, MidpointRounding.AwayFromZero) : input.QuotedRate; Stamp(row, false);
        if (await repository.UpdateAsync(row, version) != 1) throw new BusinessException("记账记录已变更 请刷新后重试");
        currencyCache = null; return CurrencyView(row);
    }, LockKey, catalog: true);
    /// <summary>
    /// 读取本人汇率详情
    /// </summary>
    /// <param name="id">本人汇率标识</param>
    /// <returns>币种配置</returns>
    public async Task<object> CurrencyDetailAsync(long id) => CurrencyView(await Required<AccountingCurrency>(id));

    /// <summary>
    /// 校验报价方向并兼容历史配置 人民币维持基准方向
    /// </summary>
    /// <param name="code">币种编码</param>
    /// <param name="direction">维护方向</param>
    /// <returns>有效报价方向</returns>
    private static string CurrencyQuoteDirection(string code, string? direction)
    {
        direction ??= code == "VND" ? "cny-to-foreign" : "foreign-to-cny";
        if (direction is not ("cny-to-foreign" or "foreign-to-cny")) throw new BusinessException("汇率报价方向无效");
        return code == "CNY" ? "foreign-to-cny" : direction;
    }
    /// <summary>
    /// 按维护方向展示报价并保持统一人民币折算
    /// </summary>
    /// <param name="row">人民币折算汇率</param>
    /// <returns>报价与明确的两端币种</returns>
    private static object CurrencyView(AccountingCurrency row)
    {
        BaseRepository<AccountingCurrency>.NormalizeUtc(row);
        var direction = CurrencyQuoteDirection(row.Code, row.QuoteDirection);
        return new { row.Id, row.Code, row.Name, row.Decimals, row.CreatedAt, row.UpdatedAt, quoteDirection = direction,
            quotedRate = decimal.Round(direction == "cny-to-foreign" ? 1m / row.ExchangeRate : row.ExchangeRate, 4, MidpointRounding.AwayFromZero),
            baseCurrency = direction == "cny-to-foreign" ? "CNY" : row.Code, quoteCurrency = direction == "cny-to-foreign" ? row.Code : "CNY" };
    }

}
