using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace API.Domains.Personal.News;

/// <summary>原始采集结果。</summary>
public record NewsItem(string Title, string Url, string Description, DateTime? PublishedAt, string? ChineseTitle = null);
/// <summary>资讯列表及来源状态。</summary>
public record NewsPage(IReadOnlyList<NewsArticle> Items, int Total, DateTime? UpdatedAt, bool Failed);

/// <summary>后台定时采集公共资讯，结果保存在主库。</summary>
public sealed class NewsFeedService(DatabaseFactory factory, IConfiguration configuration, ILogger<NewsFeedService> logger)
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly TimeZoneInfo NewsTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
    static NewsFeedService() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("FrameNews/1.0");
    /// <summary>由 Quartz 触发并按持久化时间限制采集频率。</summary>
    public Task CollectGithub(CancellationToken token) => Collect("github", TimeSpan.FromDays(1), token);
    /// <summary>由 Quartz 每分钟触发官方资讯采集。</summary>
    public Task CollectChatGpt(CancellationToken token) => Collect("chatgpt", TimeSpan.FromMinutes(1), token);
    private async Task Collect(string source, TimeSpan interval, CancellationToken token)
    {
        using var db = factory.Create(factory.CatalogName);
        await db.Ado.BeginTranAsync();
        try
        {
            // 同一来源跨实例串行化，并在锁内检查调度时间。
            await DatabaseFactory.LockTransactionAsync(db, "news:" + source);
            var state = await db.Queryable<NewsSourceState>().FirstAsync(x => x.Source == source);
            var now = DateTime.UtcNow;
            // 临近一天结束采集日榜，次日作为昨日快照展示。
            if (source == "github" && TimeZoneInfo.ConvertTimeFromUtc(now, NewsTimeZone).TimeOfDay < TimeSpan.FromHours(23) + TimeSpan.FromMinutes(50)) { await db.Ado.CommitTranAsync(); return; }
            // GitHub 每个北京时间自然日采集一次；资讯源按分钟间隔采集。
            if (state?.LastSuccessAt is DateTime success && !state.Failed)
            {
                var alreadyCollected = source == "github"
                    ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(success, DateTimeKind.Utc), NewsTimeZone).Date == TimeZoneInfo.ConvertTimeFromUtc(now, NewsTimeZone).Date
                    : now - DateTime.SpecifyKind(success, DateTimeKind.Utc) < interval;
                if (alreadyCollected) { await db.Ado.CommitTranAsync(); return; }
            }
            if (state?.Failed == true && state.LastAttemptAt is DateTime attempt && now - attempt < (source == "github" ? TimeSpan.FromMinutes(5) : interval)) { await db.Ado.CommitTranAsync(); return; }
            state ??= new NewsSourceState { Source = source };
            state.LastAttemptAt = now;
            List<NewsItem>? items = null;
            try
            {
                items = source == "github" ? await FetchGithub(token) : await FetchOpenAi(token);
                if (items.Count == 0) throw new InvalidOperationException("资讯源未返回可识别内容");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) { state.Failed = true; logger.LogWarning(ex, "资讯采集失败: {Source}", source); }
            if (items is not null && items.Count > 0)
            {
                if (source == "github") items = items.Take(5).ToList();
                var collectedAt = DateTime.UtcNow;
                var urls = items.Select(x => Limit(x.Url, 2000)).Distinct().ToArray();
                var existing = source == "chatgpt" ? (await db.Queryable<NewsArticle>().Where(x => x.Source == source && !x.IsDeleted && urls.Contains(x.Url)).Select(x => x.Url).ToListAsync()).ToHashSet(StringComparer.Ordinal) : [];
                var rows = items.Select((item, index) => new NewsArticle { Source = source, Title = Limit(item.Title, 500), Url = Limit(item.Url, 2000), Description = item.Description, PublishedAt = item.PublishedAt, CollectedAt = collectedAt, Rank = index + 1 })
                    .Where(x => source == "github" || existing.Add(x.Url)).ToList();
                if (source == "chatgpt")
                {
                    var localDay = TimeZoneInfo.ConvertTimeFromUtc(collectedAt, NewsTimeZone).Date;
                    var dayStart = TimeZoneInfo.ConvertTimeToUtc(localDay, NewsTimeZone);
                    var dayEnd = TimeZoneInfo.ConvertTimeToUtc(localDay.AddDays(1), NewsTimeZone);
                    var countToday = await db.Queryable<NewsArticle>().Where(x => x.Source == source && !x.IsDeleted && x.CollectedAt >= dayStart && x.CollectedAt < dayEnd).CountAsync();
                    rows = rows.Take(Math.Max(0, 5 - countToday)).ToList();
                }
                if (rows.Count > 0) await db.Insertable(rows).ExecuteCommandAsync();
                state.LastSuccessAt = collectedAt; state.Failed = false;
            }
            if (await db.Queryable<NewsSourceState>().AnyAsync(x => x.Id == state.Id)) await db.Updateable(state).ExecuteCommandAsync();
            else await db.Insertable(state).ExecuteCommandAsync();
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
    /// <summary>按关键词、时间及榜单范围查询持久化资讯。</summary>
    public async Task<NewsPage> Query(string source, string? keyword, DateTime? from, DateTime? to, bool history, int page, int pageSize)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        using var db = factory.Create(factory.CatalogName);
        var state = await db.Queryable<NewsSourceState>().FirstAsync(x => x.Source == source);
        var query = db.Queryable<NewsArticle>().Where(x => x.Source == source && !x.IsDeleted);
        if (source == "github" && history) query = query.Where(x => x.Rank <= 5);
        if (source == "github" && !history)
        {
            var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, NewsTimeZone).Date;
            var start = TimeZoneInfo.ConvertTimeToUtc(today.AddDays(-1), NewsTimeZone);
            var end = TimeZoneInfo.ConvertTimeToUtc(today, NewsTimeZone);
            var last = await db.Queryable<NewsArticle>().Where(x => x.Source == source && !x.IsDeleted && x.CollectedAt >= start && x.CollectedAt < end).OrderBy(x => x.CollectedAt, OrderByType.Desc).FirstAsync();
            if (last is null) return new NewsPage([], 0, state?.LastSuccessAt, state?.Failed ?? false);
            var latest = last.CollectedAt;
            query = query.Where(x => x.CollectedAt == latest && x.Rank <= 5);
        }
        if (source == "chatgpt" && !from.HasValue && !to.HasValue)
        {
            var ids = await db.Queryable<NewsArticle>().Where(x => x.Source == source && !x.IsDeleted).OrderBy(x => x.PublishedAt, OrderByType.Desc).OrderBy(x => x.CollectedAt, OrderByType.Desc).Select(x => x.Id).Take(5).ToListAsync();
            query = query.Where(x => ids.Contains(x.Id));
        }
        if (!string.IsNullOrWhiteSpace(keyword)) { var term = keyword.Trim(); query = query.Where(x => x.Title.Contains(term) || (x.ChineseTitle != null && x.ChineseTitle.Contains(term)) || x.Description.Contains(term)); }
        if (from.HasValue) { var start = DateTime.SpecifyKind(from.Value.ToUniversalTime(), DateTimeKind.Utc); query = query.Where(x => x.CollectedAt >= start); }
        if (to.HasValue) { var end = DateTime.SpecifyKind(to.Value.ToUniversalTime(), DateTimeKind.Utc); query = query.Where(x => x.CollectedAt < end); }
        var total = await query.CountAsync();
        var items = source == "github" ? await query.OrderBy(x => x.CollectedAt, OrderByType.Desc).OrderBy(x => x.Rank).ToPageListAsync(page, pageSize)
            : await query.OrderBy(x => x.PublishedAt, OrderByType.Desc).OrderBy(x => x.CollectedAt, OrderByType.Desc).OrderBy(x => x.Id, OrderByType.Desc).ToPageListAsync(page, pageSize);
        return new NewsPage(items, total, state?.LastSuccessAt, state?.Failed ?? false);
    }
    /// <summary>实时读取 GitHub 当前日榜前五名，不修改历史快照。</summary>
    public async Task<IReadOnlyList<NewsItem>> Today(CancellationToken token)
    {
        var items = (await FetchGithub(token)).Take(5).ToList();
        var endpoint = configuration["News:Translation:Endpoint"] ?? "http://127.0.0.1:5000/translate";
        return await Task.WhenAll(items.Select(async item =>
        {
            try { var translated = await NewsSummaryService.Translate(new NewsArticle { Source = "github", Title = item.Title, Description = item.Description }, endpoint, token); return item with { ChineseTitle = translated }; }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch { return item; }
        }));
    }
    /// <summary>从 GitHub 官方 API 获取指定仓库的 README。</summary>
    public async Task<string> Readme(string repository, CancellationToken token)
    {
        if (!Regex.IsMatch(repository, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") || repository.Length > 200) throw new BusinessException("仓库名称无效");
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + repository + "/readme");
        request.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > 1024 * 1024) throw new InvalidOperationException("README 过大");
        using var stream = await response.Content.ReadAsStreamAsync(token);
        using var reader = new StreamReader(stream);
        var buffer = new char[524289];
        var count = await reader.ReadBlockAsync(buffer.AsMemory(), token);
        if (count > 524288) throw new InvalidOperationException("README 过大");
        return new string(buffer, 0, count);
    }
    private static async Task<List<NewsItem>> FetchGithub(CancellationToken token)
    {
        var html = await Client.GetStringAsync("https://github.com/trending?since=daily", token);
        var result = new List<NewsItem>();
        foreach (Match article in Regex.Matches(html, "<article\\b[^>]*class=\"[^\"]*Box-row[^\"]*\"[^>]*>(.*?)</article>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
        {
            var match = Regex.Match(article.Groups[1].Value, "<h2\\b[^>]*>\\s*<a\\b[^>]*href=\"(/[^\"]+)\"[^>]*>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (!match.Success) continue;
            var path = WebUtility.HtmlDecode(match.Groups[1].Value);
            if (!Regex.IsMatch(path, "^/[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) continue;
            var description = Regex.Match(article.Groups[1].Value, "<p\\b[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            result.Add(new NewsItem(path.TrimStart('/'), "https://github.com" + path, Clean(description.Groups[1].Value), null));
        }
        return result;
    }
    private static async Task<List<NewsItem>> FetchOpenAi(CancellationToken token)
    {
        var xml = await Client.GetStringAsync("https://openai.com/news/rss.xml", token);
        var doc = XDocument.Parse(xml);
        return doc.Descendants("item").Select(x => new NewsItem(Clean((string?)x.Element("title") ?? ""), (string?)x.Element("link") ?? "", Clean((string?)x.Element("description") ?? ""), ParseDate((string?)x.Element("pubDate"))))
            .Where(x => Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && (uri.Host == "openai.com" || uri.Host.EndsWith(".openai.com")) && (x.Title.Contains("ChatGPT", StringComparison.OrdinalIgnoreCase) || x.Description.Contains("ChatGPT", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.PublishedAt).Take(5).ToList();
    }
    private static DateTime? ParseDate(string? value) => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date) ? date.UtcDateTime : null;
    private static string Clean(string value) => WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(value, "<[^>]+>", " "), "\\s+", " ")).Trim();
    private static string Limit(string value, int max) => value.Length <= max ? value : value[..max];
}

/// <summary>GitHub 每日趋势。</summary>
[ApiController, Authorize, Route("api/personal/news/github"), ResourcePermission("news-github")]
public sealed class GithubNewsController(NewsFeedService service) : ControllerBase
{
    /// <summary>实时查询当前日榜。</summary>
    [HttpGet("today"), ResourceAction("read")] public async Task<ApiResponse<IReadOnlyList<NewsItem>>> Today(CancellationToken token) => ApiResponse<IReadOnlyList<NewsItem>>.Create(HttpContext, await service.Today(token));
    /// <summary>读取仓库 README。</summary>
    [HttpGet("readme"), ResourceAction("read")] public async Task<ApiResponse<string>> Readme(string repository, CancellationToken token) => ApiResponse<string>.Create(HttpContext, await service.Readme(repository, token));
    /// <summary>查询资讯。</summary>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<NewsPage>> Get(string? keyword, DateTime? from, DateTime? to, bool history = false, int page = 1, int pageSize = 10) => ApiResponse<NewsPage>.Create(HttpContext, await service.Query("github", keyword, from, to, history, page, pageSize));
}
/// <summary>OpenAI 官方 ChatGPT 资讯。</summary>
[ApiController, Authorize, Route("api/personal/news/chatgpt"), ResourcePermission("news-chatgpt")]
public sealed class ChatGptNewsController(NewsFeedService service) : ControllerBase
{
    /// <summary>查询资讯。</summary>
    [HttpGet, ResourceAction("read")] public async Task<ApiResponse<NewsPage>> Get(string? keyword, DateTime? from, DateTime? to, int page = 1, int pageSize = 10) => ApiResponse<NewsPage>.Create(HttpContext, await service.Query("chatgpt", keyword, from, to, true, page, pageSize));
}
