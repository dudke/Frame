using API.Domains.Personal.Couple.Repositories;
using API.Domains.Personal.Couple.Entities;
using API.Authentication.Entities;
using API.Domains.Personal.Entities;
using API.Common.Entities;
using API.Common.Services;
using API.Domains.Logs.Entities;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 基础设施 服务注册 数据库连接与请求管道
using API.Tools.Common;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using SqlSugar;
using System.Reflection;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
namespace API.Infrastructure;
/// <summary>
/// 主库和组织库的统一连接工厂 业务层不接受客户端传入连接字符串
/// </summary>
/// <param name="configuration">数据库配置</param>
/// <param name="http">请求级诊断上下文</param>
/// <param name="logger">结构同步锁冲突日志</param>
public sealed class DatabaseFactory(IConfiguration configuration, IHttpContextAccessor http, ILogger<DatabaseFactory>? logger = null)
{
    // 这些类型在平台和组织库分别保存各自范围的数据 通用组织仓储仍保持组织连接
    /// <summary>业务主库补充实体类型。</summary>
    public static readonly Type[] CatalogSupplementalTypes = [typeof(API.Domains.Configuration.Entities.DictionaryType), typeof(API.Domains.Configuration.Entities.DictionaryItem),
        typeof(OperationLog), typeof(BusinessAuditLog), typeof(API.Domains.Dashboard.Entities.RequestDaily)];
    /// <summary>
    /// 主库名称
    /// </summary>
    public string CatalogName => new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Default")).Database
        ?? throw new InvalidOperationException("主库连接缺少数据库名称");
    /// <summary>
    /// 只在主库保存的实体 其他业务实体默认进入独立组织库
    /// </summary>
    /// <param name="type">实体类型</param>
    /// <returns>是否属于主库</returns>
    public static bool IsAccounting(Type type) => type == typeof(PersonalAccount) || type == typeof(AccountingEntry) || type == typeof(AccountingAttachment)
        || type == typeof(AccountingCategory) || type == typeof(AccountingBudget) || type == typeof(AccountingCurrency) || type == typeof(AccountingTemplate) || type == typeof(AccountingProfile)
        || type == typeof(AccountingLedgerSpace) || type == typeof(AccountingLedgerMember) || type == typeof(AccountingMigration);
    /// <summary>数据库实体目录：判断实体是否属于业务主库。</summary>
    /// <param name="type">类型。</param>
    /// <returns>操作结果。</returns>
    public static bool IsCatalog(Type type) => typeof(AccountFeatureEntity).IsAssignableFrom(type) || type == typeof(PersonalDictionaryItem) || type == typeof(PersonalNote) || type == typeof(PersonalNotebook) || type == typeof(NoteBookMember) || type == typeof(PersonalNoteHistory) || type == typeof(NoteAttachment) || IsAccounting(type) || typeof(CoupleContent).IsAssignableFrom(type) || typeof(CoupleInteractionContent).IsAssignableFrom(type) || type == typeof(API.Domains.Personal.Couple.Entities.CoupleInteraction) || type == typeof(CoupleRelationship) || type == typeof(API.Domains.Personal.Couple.Entities.CoupleRecord) || type == typeof(API.Domains.Personal.Couple.Entities.CoupleFile) || type == typeof(API.Domains.Personal.Couple.Entities.CoupleDelivery) || IsShared(type) || type == typeof(RequestSubmission) || type == typeof(User) || type == typeof(Organization)
        || type == typeof(OrganizationMember) || type == typeof(AuthSession) || type == typeof(RefreshToken) || type == typeof(LoginLog)
        || type == typeof(InternalJobState) || type == typeof(InternalJobRun) || type == typeof(API.Domains.Platform.Entities.OrganizationApplication) || type == typeof(API.Domains.Configuration.Entities.RegistrationPolicy) || type == typeof(API.Authentication.Entities.EmailChallenge) || type == typeof(API.Authentication.Entities.PhoneChallenge) || type == typeof(API.Authentication.Entities.SmsDispatch) || type == typeof(ExceptionLog) || type == typeof(PresenceConnection) || type == typeof(WechatBinding);
    /// <summary>
    /// 是否跨组织共享的账号或配置实体
    /// </summary>
    /// <param name="type">实体类型</param>
    /// <returns>是否共享</returns>
    public static bool IsShared(Type type) => type == typeof(User) || Attribute.IsDefined(type, typeof(SharedConfigurationAttribute));
    /// <summary>
    /// 生成指定数据库连接 仅改变数据库名
    /// </summary>
    /// <param name="database">经过组织目录校验的数据库名</param>
    /// <param name="pooling">是否使用连接池</param>
    /// <param name="timeoutSeconds">探针独立连接及命令超时</param>
    /// <returns>连接字符串</returns>
    public string ConnectionString(string database, bool pooling = true, int? timeoutSeconds = null)
    {
        var builder = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Default"))
            { Database = database, Timezone = "UTC", Pooling = pooling, MaxPoolSize = configuration.GetValue<int>("Database:MaxPoolSize") };
        if (timeoutSeconds is int timeout) { builder.Timeout = timeout; builder.CommandTimeout = timeout; }
        return builder.ConnectionString;
    }
    /// <summary>
    /// 创建带统一蛇形字段映射的 SqlSugar 客户端
    /// </summary>
    /// <param name="database">数据库名</param>
    /// <param name="pooling">是否使用连接池</param>
    /// <param name="timeoutSeconds">探针独立连接及命令超时</param>
    /// <returns>需由调用者释放的客户端</returns>
    public SqlSugarClient Create(string database, bool pooling = true, int? timeoutSeconds = null)
    {
        var client = new SqlSugarClient(new ConnectionConfig
        {
        ConnectionString = ConnectionString(database, pooling, timeoutSeconds), DbType = DbType.PostgreSQL, IsAutoCloseConnection = true,
        InitKeyType = InitKeyType.Attribute,
        ConfigureExternalServices = new ConfigureExternalServices
        {
            EntityNameService = (_, entity) => entity.IsDisabledDelete = false,
            EntityService = (property, column) =>
            {
                if (string.IsNullOrWhiteSpace(property.GetCustomAttribute<SugarColumn>()?.ColumnName))
                    column.DbColumnName = JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name);
            }
        }
        });
        client.Aop.OnLogExecuting = (_, _) =>
        {
            if (http.HttpContext?.Items[RequestMetrics.ItemKey] is RequestMetrics metrics) metrics.RecordQuery();
        };
        return client;
    }
    /// <summary>
    /// 获取 PostgreSQL 事务咨询锁 ORM 无同等的跨实例业务键锁接口
    /// </summary>
    /// <param name="db">调用方已开启事务的连接</param>
    /// <param name="key">服务端业务键</param>
    /// <returns>锁获取任务</returns>
    public static Task LockTransactionAsync(SqlSugarClient db, string key)
    {
        if (db.Ado.Transaction is null) throw new InvalidOperationException("业务键锁必须位于事务内");
        return db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(hashtext(@key))", new { key });
    }
    /// <summary>
    /// 结构与种子初始化共用固定事务锁 防止多实例同时修改结构和菜单
    /// </summary>
    /// <param name="db">调用方已开启事务的连接</param>
    /// <returns>锁获取任务</returns>
    public static Task LockSchemaAsync(SqlSugarClient db) => db.Ado.GetScalarAsync("SELECT pg_advisory_xact_lock(724091832)");
    /// <summary>
    /// 打开非池化维护连接 用于创建数据库和会话级排他锁
    /// </summary>
    /// <returns>维护连接</returns>
    public async Task<NpgsqlConnection> OpenMaintenanceAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString(configuration["Database:MaintenanceDatabase"] ?? "postgres", false));
        try { await connection.OpenAsync(); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }
    /// <summary>
    /// 生成数据库名并检查 PostgreSQL 标识符字节限制
    /// </summary>
    /// <param name="code">规范组织编码</param>
    /// <returns>主库名减号组织编码</returns>
    public string TenantName(string code)
    {
        var name = CatalogName + "-" + code;
        if (Encoding.UTF8.GetByteCount(name) > 63) throw new BusinessException("主库名称加组织编码超过 PostgreSQL 六十三字节限制");
        return name;
    }
    /// <summary>
    /// 自动同步指定类别的表 同库并发同步使用事务锁
    /// </summary>
    /// <param name="database">数据库名</param>
    /// <param name="catalog">是否主库</param>
    /// <returns>同步任务</returns>
    public async Task SynchronizeAsync(string database, bool catalog)
    {
        var entities = typeof(BaseEntity).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract
            && type.IsSubclassOf(typeof(BaseEntity)) && type.GetCustomAttribute<SugarTable>() is not null && IsCatalog(type) == catalog).ToArray();
        var synchronized = catalog ? entities.Concat(CatalogSupplementalTypes).Distinct().ToArray() : entities;
        const int maxAttempts = 5;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            // 每次重试使用新连接和完整事务 不复用 PostgreSQL 已中止的事务
            using var db = Create(database, false);
            await db.Ado.BeginTranAsync();
            try
            {
                await LockSchemaAsync(db);
                if (catalog) await LockTransactionAsync(db, "personal-couple-v1");
                await LockExistingSchemaTablesAsync(db, synchronized);
                var schemaWatch = Stopwatch.StartNew();
                db.CodeFirst.InitTables(synchronized);
                logger?.LogInformation("{DatabaseKind} 实体结构检查耗时 {ElapsedMs} 毫秒 表数量 {TableCount}", catalog ? "主库" : "组织库", schemaWatch.ElapsedMilliseconds, synchronized.Length);
                if (catalog)
                {
                    schemaWatch.Restart();
                    await AccountFeatureSchema.SynchronizeIndexes(db);
                    await SystemDictionaryDefaults.SeedAsync(db, 0);
                    await CoupleDictionaryDefaults.SeedAsync(db, 0);
                    // 移除已取消的组织管理员列 不删除业务记录
                    var table = typeof(OrganizationMember).GetCustomAttribute<SugarTable>()!.TableName;
                    var column = db.DbMaintenance.GetColumnInfosByTableName(table, false)
                        .FirstOrDefault(x => x.DbColumnName.Equals("is_organization_administrator", StringComparison.OrdinalIgnoreCase));
                    if (column is not null) db.DbMaintenance.DropColumn(table, column.DbColumnName);
                    logger?.LogInformation("主库索引和默认字典同步耗时 {ElapsedMs} 毫秒", schemaWatch.ElapsedMilliseconds);
                }
                await db.Ado.CommitTranAsync();
                return;
            }
            catch (Exception error)
            {
                await db.Ado.RollbackTranAsync();
                if (!IsSchemaLockConflict(error)) throw;
                if (attempt == maxAttempts)
                    throw new InvalidOperationException($"数据库 {database} 的结构同步持续遇到锁冲突，请停止仍在访问该库的旧应用实例后重试；本次同步事务已回滚。", error);
                logger?.LogWarning("数据库 {Database} 结构同步遇到锁冲突，事务已回滚，准备第 {Attempt}/{MaxAttempts} 次尝试", database, attempt + 1, maxAttempts);
                await Task.Delay(200 * (1 << (attempt - 1)) + Random.Shared.Next(100));
            }
        }
    }

    /// <summary>先用 NOWAIT 取得本轮全部既有表的结构锁 避免持有部分 DDL 锁后与业务联查形成死锁</summary>
    private static async Task LockExistingSchemaTablesAsync(SqlSugarClient db, Type[] entities)
    {
        var existing = db.DbMaintenance.GetTableInfoList(false).Select(table => table.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tables = entities.Select(type => db.EntityMaintenance.GetEntityInfo(type).DbTableName)
            .Where(existing.Contains).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.Ordinal)
            .Select(name => "\"" + name.Replace("\"", "\"\"") + "\"").ToArray();
        if (tables.Length > 0)
            await db.Ado.ExecuteCommandAsync("LOCK TABLE " + string.Join(", ", tables) + " IN ACCESS EXCLUSIVE MODE NOWAIT");
    }

    /// <summary>CodeFirst 会丢失内部异常 兼容其保留在消息中的 PostgreSQL SQLSTATE 其他建表错误不重试</summary>
    private static bool IsSchemaLockConflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres && postgres.SqlState is "40P01" or "55P03") return true;
            if (current.Message.Contains("40P01:", StringComparison.Ordinal) || current.Message.Contains("55P03:", StringComparison.Ordinal)) return true;
        }
        return false;
    }

}
/// <summary>
/// 请求内复用连接 主库与登录组织库明确分离 禁止缺失组织时回退主库
/// </summary>
/// <param name="factory">连接工厂</param>
/// <param name="organization">已验证组织</param>
public sealed class DatabaseConnections(DatabaseFactory factory, OrganizationContext organization) : IDisposable
{
    /// <summary>
    /// 当前请求延迟创建的主库连接
    /// </summary>
    private SqlSugarClient? catalog;
    /// <summary>
    /// 当前请求使用的组织数据库连接
    /// </summary>
    private SqlSugarClient? tenant;
    /// <summary>
    /// 身份目录主库
    /// </summary>
    public SqlSugarClient Catalog => catalog ??= factory.Create(factory.CatalogName);
    /// <summary>
    /// 本次请求经过验证的目标组织库
    /// </summary>
    public SqlSugarClient Tenant => tenant ??= factory.Create(organization.DatabaseName ?? throw new BusinessException("请先选择组织并登录", HttpStatusCode.Unauthorized));
    /// <summary>
    /// 按实体归属选定连接
    /// </summary>
    /// <param name="type">实体类型</param>
    /// <returns>请求连接</returns>
    public SqlSugarClient For(Type type) => DatabaseFactory.IsCatalog(type) ? Catalog : Tenant;
    /// <summary>
    /// 请求结束释放连接
    /// </summary>
    public void Dispose() { tenant?.Dispose(); catalog?.Dispose(); }
}
/// <summary>
/// 数据库服务注册
/// </summary>
public static class DatabaseExtensions
{
    /// <summary>
    /// 注册主库与组织库连接 表同步及健康检查
    /// </summary>
    /// <param name="services">容器</param>
    /// <param name="configuration">配置</param>
    /// <returns>容器</returns>
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var workId = configuration.GetValue<int>("Snowflake:WorkId");
        if (workId is < 0 or > 31) throw new InvalidOperationException("Snowflake WorkId 必须在零至三十一之间");
        if (configuration.GetValue<int>("Database:MaxPoolSize") < 1) throw new InvalidOperationException("Database MaxPoolSize 必须大于零");
        if (configuration.GetValue<int>("Database:ProvisionTimeoutSeconds") < 1) throw new InvalidOperationException("Database ProvisionTimeoutSeconds 必须大于零");
        if (configuration.GetValue<int>("Database:ManagementLockTimeoutSeconds") < 1) throw new InvalidOperationException("组织管理锁超时必须大于零");
        SnowFlakeSingle.WorkId = workId;
        services.AddSingleton<DatabaseFactory>();
        services.AddScoped<DatabaseConnections>();
        services.AddScoped<DatabaseSchemaSynchronizer>();
        var healthTimeout = configuration.GetValue<int>("Database:HealthTimeoutSeconds");
        if (healthTimeout < 1) throw new InvalidOperationException("数据库健康检查超时必须大于零");
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(healthTimeout));
        return services;
    }
}
/// <summary>
/// 同步主库及已完成初始化的所有组织库 新注册组织立即同步不依赖重启
/// </summary>
/// <param name="factory">连接工厂</param>
/// <param name="logger">启动日志</param>
public sealed class DatabaseSchemaSynchronizer(DatabaseFactory factory, ILogger<DatabaseSchemaSynchronizer> logger)
{
    /// <summary>
    /// 创建缺失主库并同步目录和所有组织表结构
    /// </summary>
    /// <returns>同步任务</returns>
    public async Task SynchronizeAsync()
    {
        await EnsureDatabaseAsync(factory.CatalogName);
        await factory.SynchronizeAsync(factory.CatalogName, true);
        using var catalog = factory.Create(factory.CatalogName);
        if (await catalog.Queryable<Organization>().Where(x => x.DatabaseName == "").AnyAsync())
            throw new InvalidOperationException("检测到旧版单库组织数据 本次不提供旧数据兼容 请备份或删除旧开发主库后重新启动");
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.IsReady).ToListAsync();
        foreach (var org in organizations)
        {
            var tenantWatch = Stopwatch.StartNew();
            var created = await EnsureDatabaseAsync(org.DatabaseName);
            await factory.SynchronizeAsync(org.DatabaseName, false);
            using var tenant = factory.Create(org.DatabaseName);
            if (created) await tenant.Insertable(DatabaseSeeder.CreateMenus(org.Id)).ExecuteCommandAsync();
            tenantWatch.Restart();
            await DatabaseSeeder.SynchronizeMenuGroupsAsync(tenant, org.Id);
            logger.LogInformation("组织菜单同步耗时 {ElapsedMs} 毫秒", tenantWatch.ElapsedMilliseconds);
        }
        logger.LogInformation("数据库结构同步完成 主库一个 组织库 {Count}", organizations.Count);
    }
    /// <summary>
    /// 只读核对实体列与现存列 不输出业务内容或连接信息
    /// </summary>
    /// <returns>结构差异</returns>
    public async Task InspectAsync()
    {
        using var catalog = factory.Create(factory.CatalogName);
        var organizations = await catalog.Queryable<Organization>().Where(x => !x.IsDeleted && x.IsReady).ToListAsync();
        foreach (var database in new[] { factory.CatalogName }.Concat(organizations.Select(x => x.DatabaseName)).Distinct())
        {
            using var db = factory.Create(database); var isCatalog = database == factory.CatalogName;
            var entities = typeof(BaseEntity).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && type.IsSubclassOf(typeof(BaseEntity))
                && type.GetCustomAttribute<SugarTable>() is not null && DatabaseFactory.IsCatalog(type) == isCatalog);
            if(isCatalog)entities=entities.Concat(DatabaseFactory.CatalogSupplementalTypes).Distinct();
            var tables = db.DbMaintenance.GetTableInfoList(false).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var type in entities)
            {
                var entity = db.EntityMaintenance.GetEntityInfo(type);
                if (!tables.Contains(entity.DbTableName)) { Console.WriteLine($"新增表 {database}/{entity.DbTableName}"); continue; }
                var expected = entity.Columns.Where(x => !x.IsIgnore).Select(x => x.DbColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var existing = db.DbMaintenance.GetColumnInfosByTableName(entity.DbTableName, false);
                foreach (var column in existing.Where(x => !expected.Contains(x.DbColumnName))) Console.WriteLine($"删除废弃列 {database}/{entity.DbTableName}/{column.DbColumnName}");
                foreach (var column in expected.Where(x => existing.All(c => !c.DbColumnName.Equals(x, StringComparison.OrdinalIgnoreCase)))) Console.WriteLine($"新增列 {database}/{entity.DbTableName}/{column}");
            }
        }
        Console.WriteLine("结构差异核对完成");
    }
    /// <summary>
    /// 在维护连接持有排他锁时创建缺失数据库
    /// </summary>
    /// <param name="database">主库或可信组织目录中的数据库名</param>
    /// <returns>是否本次创建数据库</returns>
    private async Task<bool> EnsureDatabaseAsync(string database)
    {
        await using var connection = await factory.OpenMaintenanceAsync();
        await using var lockCommand = new NpgsqlCommand("SELECT pg_advisory_lock(hashtext(@name))", connection);
        lockCommand.Parameters.AddWithValue("name", "database:" + database);
        await lockCommand.ExecuteNonQueryAsync();
        await using var exists = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=@name)", connection);
        exists.Parameters.AddWithValue("name", database);
        if ((bool)(await exists.ExecuteScalarAsync())!) return false;
        await using var create = new NpgsqlCommand("CREATE DATABASE " + new NpgsqlCommandBuilder().QuoteIdentifier(database) + " TEMPLATE template0", connection);
        await create.ExecuteNonQueryAsync();
        return true;
    }
}
/// <summary>
/// 就绪检查 使用独立连接验证数据库可访问 不返回连接信息
/// </summary>
/// <param name="configuration">数据库配置</param>
/// <param name="factory">注入的数据库连接工厂</param>
public sealed class DatabaseHealthCheck(IConfiguration configuration, DatabaseFactory factory) : IHealthCheck
{
    /// <summary>
    /// 检查数据库连接和简单查询 设置超时避免探针长时间等待
    /// </summary>
    /// <param name="context">检查上下文</param>
    /// <param name="cancellationToken">超时或请求取消标识</param>
    /// <returns>数据库健康状态</returns>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var db = factory.Create(factory.CatalogName, timeoutSeconds: configuration.GetValue<int>("Database:HealthTimeoutSeconds"));
            await db.Queryable<Organization>().Take(1).AnyAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("数据库不可用", exception);
        }
    }
}
