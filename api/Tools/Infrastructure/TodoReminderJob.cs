using API.Domains.Personal.Todos.Repositories;
using Quartz;
namespace API.Infrastructure;
/// <summary>
/// 调度待办提醒 同一任务的两次执行不并行处理
/// </summary>
/// <param name="repository">待办提醒派发仓储</param>
[DisallowConcurrentExecution]
public sealed class TodoReminderJob(TodoReminderRepository repository) : IJob
{
    /// <inheritdoc />
    public Task Execute(IJobExecutionContext context) => repository.Dispatch(context.CancellationToken);
}
