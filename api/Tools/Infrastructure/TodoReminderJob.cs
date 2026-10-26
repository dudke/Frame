using API.Domains.Personal.Todos.Repositories;
using Quartz;
namespace API.Infrastructure;
[DisallowConcurrentExecution]
public sealed class TodoReminderJob(TodoReminderRepository repository) : IJob
{
    public Task Execute(IJobExecutionContext context) => repository.Dispatch(context.CancellationToken);
}
