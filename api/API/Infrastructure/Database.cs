using API.Entities;
using SqlSugar;
using System.Reflection;
using System.Text.Json;

namespace API.Infrastructure;

#region 数据库服务注册
/// <summary>
/// PostgreSQL 与 SqlSugar 服务注册
/// </summary>
public static class DatabaseExtensions
{
    #region 服务注册
    /// <summary>
    /// 注册按请求隔离的数据库客户端与表结构同步服务
    /// </summary>
    /// <param name="services">依赖注入容器</param>
    /// <param name="configuration">应用配置</param>
    /// <returns>服务容器</returns>
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ISqlSugarClient>(provider =>
        {
            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("缺少 ConnectionStrings:Default 配置。");
            return new SqlSugarClient(new ConnectionConfig
            {
                ConnectionString = connectionString,
                DbType = DbType.PostgreSQL,
                IsAutoCloseConnection = true,
                InitKeyType = InitKeyType.Attribute,
                ConfigureExternalServices = new ConfigureExternalServices
                {
                    // 自动同步不删除数据库列 删除操作必须明确确认后单独执行
                    EntityNameService = (_, entity) => entity.IsDisabledDelete = true,
                    // 普通属性自动转为小写下划线 特殊映射仍尊重显式列名
                    EntityService = (property, column) =>
                    {
                        if (string.IsNullOrWhiteSpace(property.GetCustomAttribute<SugarColumn>()?.ColumnName))
                            column.DbColumnName = JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name);
                    }
                }
            });
        });
        services.AddScoped<DatabaseSchemaSynchronizer>();
        return services;
    }
    #endregion
}
#endregion

#region 数据库结构同步
/// <summary>
/// 根据业务实体自动同步数据库表结构
/// </summary>
/// <param name="db">用于同步的数据库客户端</param>
/// <param name="logger">同步过程日志</param>
public sealed class DatabaseSchemaSynchronizer(ISqlSugarClient db,
    ILogger<DatabaseSchemaSynchronizer> logger)
{
    #region 自动同步
    /// <summary>
    /// 扫描业务实体 自动创建或更新表 字段 注释和实体声明的索引
    /// </summary>
    /// <returns>同步完成任务</returns>
    public async Task SynchronizeAsync()
    {
        // 只扫描业务实体命名空间且声明了表映射的具体类 避免将请求对象创建为表
        var entityNamespace = typeof(BaseEntity).Namespace!;
        var entities = typeof(BaseEntity).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                && (type.Namespace == entityNamespace
                    || type.Namespace?.StartsWith(entityNamespace + ".", StringComparison.Ordinal) == true)
                && type.GetCustomAttribute<SugarTable>() is not null)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();
        if (entities.Length == 0)
            return;

        await db.Ado.BeginTranAsync();
        try
        {
            // 事务锁保证多个实例不会同时改表 同步失败则回滚本次结构变更
            await db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(724091832)");
            await RenameLegacyTablesAsync();
            db.CodeFirst.InitTables(entities);
            await db.Ado.CommitTranAsync();
            logger.LogInformation("数据库结构同步完成 实体数量 {EntityCount}", entities.Length);
        }
        catch
        {
            await db.Ado.RollbackTranAsync();
            throw;
        }
    }

    /// <summary>
    /// 为已有项目表补齐模块前缀 使用改名操作保留原数据
    /// </summary>
    /// <returns>表名称兼容处理任务</returns>
    private async Task RenameLegacyTablesAsync()
    {
        // 只处理本项目之前创建的表 新实体直接声明带模块前缀的表名
        var names = new[]
        {
            (Old: "operation_logs", New: "log_operation_log"),
            (Old: "notes", New: "sys_notes"),
            (Old: "schema_migrations", New: "sys_schema_migrations")
        };
        foreach (var name in names)
        {
            if (!db.DbMaintenance.IsAnyTable(name.Old, false))
                continue;
            if (db.DbMaintenance.IsAnyTable(name.New, false))
                throw new InvalidOperationException($"新旧表同时存在 请先确认数据来源 {name.Old} {name.New}");
            db.DbMaintenance.RenameTable(name.Old, name.New);
            logger.LogInformation("表名称规范更新 {OldTable} {NewTable}", name.Old, name.New);
        }
        await db.Ado.ExecuteCommandAsync("""
            ALTER INDEX IF EXISTS public.ix_operation_logs_created_at
            RENAME TO ix_log_operation_log_created_at
            """);
    }
    #endregion
}
#endregion
