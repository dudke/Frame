using System.Net.Http.Json;
using System.Text.Json;
using API.Infrastructure;
using SqlSugar;

namespace API.Domains.Personal.News;

/// <summary>为已采集资讯生成并持久化中文标题。</summary>
public sealed class NewsSummaryService(DatabaseFactory factory, IConfiguration configuration, ILogger<NewsSummaryService> logger)
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };
    /// <summary>每轮处理少量待生成资讯，失败后由下一次任务重试。</summary>
    public async Task Process(CancellationToken token)
    {
        var endpoint = configuration["News:Translation:Endpoint"] ?? "http://127.0.0.1:5000/translate";
        for (var i = 0; i < 5 && !token.IsCancellationRequested; i++)
        {
            using var db = factory.Create(factory.CatalogName);
            await db.Ado.BeginTranAsync();
            try
            {
                await DatabaseFactory.LockTransactionAsync(db, "news:summary");
                var item = await db.Queryable<NewsArticle>().Where(x => !x.IsDeleted && (x.ChineseTitle == null || x.ChineseTitle == ""))
                    .OrderBy(x => x.Source, OrderByType.Asc).OrderBy(x => x.CollectedAt, OrderByType.Desc).FirstAsync();
                if (item is null) { await db.Ado.CommitTranAsync(); return; }
                var prior = await db.Queryable<NewsArticle>().Where(x => x.Source == item.Source && x.Url == item.Url && x.ChineseTitle != null && x.ChineseTitle != "")
                    .OrderBy(x => x.CollectedAt, OrderByType.Desc).FirstAsync();
                var title = prior?.ChineseTitle ?? await Translate(item, endpoint, token);
                await db.Updateable<NewsArticle>().SetColumns(x => new NewsArticle { ChineseTitle = title })
                    .Where(x => x.Id == item.Id).ExecuteCommandAsync();
                await db.Ado.CommitTranAsync();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { await db.Ado.RollbackTranAsync(); throw; }
            catch (Exception ex) { await db.Ado.RollbackTranAsync(); logger.LogWarning(ex, "资讯中文标题生成失败，将在下次任务重试"); return; }
        }
    }
    /// <summary>使用配置的免费翻译服务翻译标题或摘要。</summary>
    public static async Task<string> Translate(NewsArticle item, string endpoint, CancellationToken token)
    {
        var text = item.Source == "github" && !string.IsNullOrWhiteSpace(item.Description) ? item.Description : item.Title;
        if (text.Any(c => c >= '\u4e00' && c <= '\u9fff')) return text.Length <= 500 ? text : text[..500];
        using var response = await Client.PostAsJsonAsync(endpoint, new { q = text.Length > 1000 ? text[..1000] : text, source = "en", target = "zh", format = "text" }, token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(token));
        var result = json.RootElement.GetProperty("translatedText").GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(result)) throw new InvalidOperationException("翻译服务未返回结果");
        return result.Length <= 500 ? result : result[..500];
    }
}
