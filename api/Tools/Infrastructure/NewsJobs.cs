using API.Domains.Personal.News;
using Quartz;
namespace API.Infrastructure;

/// <summary>资讯采集任务。</summary>
[DisallowConcurrentExecution]
public sealed class NewsCollectionJob(NewsFeedService service) : IJob
{
    /// <summary>按任务键选择采集来源。</summary>
    public Task Execute(IJobExecutionContext context) => context.JobDetail.Key.Name == "news-github" ? service.CollectGithub(context.CancellationToken) : service.CollectChatGpt(context.CancellationToken);
}
/// <summary>中文标题生成任务。</summary>
[DisallowConcurrentExecution]
public sealed class NewsSummaryJob(NewsSummaryService service) : IJob
{
    /// <summary>处理尚未生成标题的资讯。</summary>
    public Task Execute(IJobExecutionContext context) => service.Process(context.CancellationToken);
}
