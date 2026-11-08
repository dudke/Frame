using API.Common.Entities;
using Quartz;
using SqlSugar;

namespace API.Infrastructure;

[SugarTable("sys_internal_job_state")]
[SugarIndex("ux_internal_job_state_name", nameof(Name), OrderByType.Asc, true)]
public sealed class InternalJobState : BaseEntity
{
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

[SugarTable("log_internal_job_run")]
[SugarIndex("ix_internal_job_run_name_time", nameof(Name), OrderByType.Asc, nameof(CreatedAt), OrderByType.Desc)]
public sealed class InternalJobRun : BaseEntity
{
    [SugarColumn(Length = 100)] public string Name { get; set; } = "";
    [SugarColumn(Length = 20)] public string Status { get; set; } = "";
}

/// <summary>内置任务按平台设置执行并记录运行结果。</summary>
[DisallowConcurrentExecution]
public sealed class InternalJobWrapper<T>(IServiceProvider services, DatabaseFactory factory) : IJob where T : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var name = context.JobDetail.Key.Name;
        using var db = factory.Create(factory.CatalogName);
        var state = await db.Queryable<InternalJobState>().Where(x => x.Name == name && !x.IsDeleted).FirstAsync();
        if (state is not null && !state.Enabled) return;
        var run = new InternalJobRun { Name = name, Status = "Success" };
        try { await ActivatorUtilities.CreateInstance<T>(services).Execute(context); }
        catch { run.Status = "Failed"; throw; }
        finally
        {
            await db.Insertable(run).ExecuteCommandAsync();
        }
    }
}
