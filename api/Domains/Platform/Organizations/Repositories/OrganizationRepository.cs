// 页面路由 /platform/organizations
using API.Common.Repositories;
using API.Domains.Platform.Dtos;
using API.Domains.OrganizationManagement.Entities;
using API.Domains.Platform.Entities;
using API.Domains.SystemManagement.Entities;
// 组织目录与独立数据库 持久化边界
using API.Infrastructure;
using API.Tools.Common;
using Npgsql;
namespace API.Domains.Platform.Repositories;
/// <summary>
/// 组织建库仓储 主库事务与非事务建库分开执行 失败只清理本次创建的库
/// </summary>
/// <param name="connections">主库连接</param>
/// <param name="factory">连接工厂</param>
/// <param name="unit">主库事务</param>
/// <param name="configuration">建库配置</param>
/// <param name="logger">初始化失败日志</param>
public sealed class OrganizationRepository(DatabaseConnections connections, DatabaseFactory factory, DatabaseUnitOfWork unit,
    IConfiguration configuration, ILogger<OrganizationRepository> logger)
{
    /// <summary>
    /// 获取目录中指定数据库的真实占用与用户表数量 不保存缓存数据
    /// </summary>
    /// <param name="databases">服务端组织目录中的数据库名称</param>
    /// <returns>可访问数据库的统计 不存在或无法连接的项不返回</returns>
    public async Task<Dictionary<string, (long Size, int Tables)>> StatisticsAsync(IEnumerable<string> databases)
    {
        // PostgreSQL 系统目录和库大小函数没有对应业务实体 仅此维护边界保留参数化元数据查询
        var result = new Dictionary<string, (long, int)>();
        await using var maintenance = await factory.OpenMaintenanceAsync();
        foreach (var database in databases.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
        {
            try
            {
                await using var size = new NpgsqlCommand("SELECT pg_database_size(datname) FROM pg_database WHERE datname=@name", maintenance);
                size.Parameters.AddWithValue("name", database);
                var bytes = await size.ExecuteScalarAsync();
                if (bytes is null or DBNull) continue;
                await using var connection = new NpgsqlConnection(factory.ConnectionString(database));
                await connection.OpenAsync();
                await using var count = new NpgsqlCommand("SELECT count(*) FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE c.relkind IN ('r','p') AND NOT c.relispartition AND n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_toast%'", connection);
                result[database] = (Convert.ToInt64(bytes), Convert.ToInt32(await count.ExecuteScalarAsync()));
            }
            catch (NpgsqlException) { /* 单个组织库无法连接时保留空统计 不影响目录查询 */ }
        }
        return result;
    }

    /// <summary>
    /// 读取主库实际大小和表数量 不创建组织记录
    /// </summary>
    /// <returns>主库只读统计</returns>
    public async Task<CatalogDatabaseDto> CatalogAsync()
    {
        var name = factory.CatalogName;
        var statistics = await StatisticsAsync([name]);
        return statistics.TryGetValue(name, out var value) ? new(name, value.Size, value.Tables) : new(name, null, null);
    }

    /// <summary>
    /// 检查目录与真实数据库占用 创建组织库并初始化账号和授权
    /// </summary>
    /// <param name="org">新组织</param>
    /// <param name="owner">注册账号或初始管理员 后台建组织时为空</param>
    /// <param name="menus">初始菜单按钮</param>
    /// <returns>已准备好的组织</returns>
    public async Task<Organization> CreateAsync(Organization org, User? owner, List<Menu> menus)
    {
        // 建库不能处于业务事务内 必须使用独立维护连接及 PostgreSQL 会话锁
        var database = factory.TenantName(org.Code);
        org.DatabaseName = database;
        org.OrganizationId = org.Id;
        if (owner is not null) owner.OrganizationId = null;
        var timeout = configuration.GetValue<int>("Database:ProvisionTimeoutSeconds");
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
        await using var maintenance = await factory.OpenMaintenanceAsync();
        await using var lease = new NpgsqlCommand("SELECT pg_try_advisory_lock(hashtext(@key))", maintenance) { CommandTimeout = timeout };
        lease.Parameters.AddWithValue("key", "organization:" + database);
        if (!(bool)(await lease.ExecuteScalarAsync(cancellation.Token))!) throw new BusinessException("该组织正在创建 请稍后重试", HttpStatusCode.Conflict);
        var catalog = connections.Catalog;
        if (await catalog.Queryable<Organization>().Where(x => x.Code == org.Code || x.DatabaseName == database).AnyAsync())
            throw new BusinessException("组织编码已被使用 包括已软删除的组织", HttpStatusCode.Conflict);
        await using var exists = new NpgsqlCommand("SELECT oid::bigint FROM pg_database WHERE datname=@name", maintenance);
        exists.Parameters.AddWithValue("name", database);
        if (await exists.ExecuteScalarAsync(cancellation.Token) is not null) throw new BusinessException("组织编码对应的数据库已存在 请更换组织编码", HttpStatusCode.Conflict);
        long? createdOid = null;
        try
        {
            // 主库可能与维护库同为 postgres 独立连接已持有 organization: 会话锁
            // 主库事务必须使用不同锁名 避免等待本次创建操作自身释放锁
            return await unit.ExecuteAsync(async () =>
            {
                await catalog.Insertable(org).ExecuteCommandAsync();
                if (owner is not null)
                {
                    if (!await catalog.Queryable<User>().Where(x => x.Id == owner.Id).AnyAsync())
                        { await catalog.Insertable(owner).ExecuteCommandAsync(); }
                    await catalog.Insertable(new OrganizationMember
                    {
                        UserId = owner.Id, UserName = owner.UserName, OrganizationId = org.Id,
                        CreatedByUserId = owner.Id
                    }).ExecuteCommandAsync();
                }
                // PostgreSQL 不允许在事务连接内创建数据库 使用独立维护连接执行
                await using var create = new NpgsqlCommand("CREATE DATABASE " + new NpgsqlCommandBuilder().QuoteIdentifier(database) + " TEMPLATE template0", maintenance) { CommandTimeout = timeout };
                try { await create.ExecuteNonQueryAsync(cancellation.Token); }
                catch (PostgresException error) when (error.SqlState == "42P04") { throw new BusinessException("组织数据库已存在 请更换组织编码", HttpStatusCode.Conflict); }
                // 建库成功后必须取得标识 即使请求已超时也要保留失败清理的依据
                createdOid = Convert.ToInt64(await exists.ExecuteScalarAsync());
                await factory.SynchronizeAsync(database, false);
                cancellation.Token.ThrowIfCancellationRequested();
                await InitializeAsync(database, org.Id, owner, menus);
                using (var infrastructureDb = factory.Create(database))
                    await API.Common.Services.InfrastructurePermissionService.SeedOrganizationAsync(infrastructureDb, org.Id);
                // 基础设施菜单初始化完成后补齐组织负责人权限 始终排除平台功能
                if (owner is { IsAdministrator: false })
                {
                    using var tenant = factory.Create(database);
                    var role = await tenant.Queryable<Role>().Where(x => x.Code == "organization_owner" && x.OrganizationId == org.Id && !x.IsDeleted).FirstAsync();
                    var allMenus = await tenant.Queryable<Menu>().Where(x => !x.IsDeleted && x.OrganizationId == org.Id).ToListAsync();
                    var linked = (await tenant.Queryable<RoleMenu>().Where(x => !x.IsDeleted && x.RoleId == role.Id).Select(x => x.MenuId).ToListAsync()).ToHashSet();
                    foreach (var menu in allMenus.Where(x => !linked.Contains(x.Id) && x.Code != "platform" && !x.Code.StartsWith("organizations", StringComparison.Ordinal)
                        && !x.Code.StartsWith("organization-applications", StringComparison.Ordinal) && !x.Code.StartsWith("code-generator", StringComparison.Ordinal)))
                        await tenant.Insertable(new RoleMenu { RoleId = role.Id, MenuId = menu.Id, OrganizationId = org.Id, CreatedByUserId = owner.Id }).ExecuteCommandAsync();
                }
                org.IsReady = true;
                await catalog.Updateable(org).ExecuteCommandAsync();
                return org;
            }, "organization-catalog:" + database, catalog: true);
        }
        catch
        {
            // 精确匹配本次创建的数据库 OID 不回收原有数据库 不强制踢出其他连接
            if (createdOid.HasValue)
            {
                try
                {
                    var actual = await exists.ExecuteScalarAsync();
                    if (actual is not null && Convert.ToInt64(actual) == createdOid.Value)
                    {
                        await using var drop = new NpgsqlCommand("DROP DATABASE " + new NpgsqlCommandBuilder().QuoteIdentifier(database), maintenance) { CommandTimeout = timeout };
                        await drop.ExecuteNonQueryAsync();
                    }
                }
                catch (Exception cleanup) { logger.LogError(cleanup, "本次初始化失败的数据库 {Database} 未能清理 请人工检查", database); }
            }
            throw;
        }
    }
    /// <summary>
    /// 在新组织库事务中初始化菜单与组织内管理角色 注册账号永不成为全局管理员
    /// </summary>
    /// <param name="database">本次新建数据库</param>
    /// <param name="orgId">组织标识</param>
    /// <param name="owner">注册账号</param>
    /// <param name="menus">菜单树</param>
    /// <returns>初始化任务</returns>
    private async Task InitializeAsync(string database, long orgId, User? owner, List<Menu> menus)
    {
        using var db = factory.Create(database, false);
        await db.Ado.BeginTranAsync();
        try
        {
            await db.Insertable(menus).ExecuteCommandAsync();
            if (owner is not null && !owner.IsAdministrator)
            {
                var role = new Role { DataScope = DataScope.Organization, Name = "组织管理", Code = "organization_owner", OrganizationId = orgId, CreatedByUserId = owner.Id };
                await db.Insertable(role).ExecuteCommandAsync();
                // 组织注册不授予创建其他组织或修改全局管理员标记的能力
                var allowed = menus.Where(menu => menu.Code != "platform" && !menu.Code.StartsWith("organizations", StringComparison.Ordinal) && !menu.Code.StartsWith("organization-applications", StringComparison.Ordinal) && !menu.Code.StartsWith("code-generator", StringComparison.Ordinal)).ToArray();
                await db.Insertable(allowed.Select(menu => new RoleMenu { RoleId = role.Id, MenuId = menu.Id, OrganizationId = orgId, CreatedByUserId = owner.Id }).ToArray()).ExecuteCommandAsync();
                await db.Insertable(new UserRole { UserId = owner.Id, RoleId = role.Id, OrganizationId = orgId, CreatedByUserId = owner.Id }).ExecuteCommandAsync();
            }
            await db.Ado.CommitTranAsync();
        }
        catch { await db.Ado.RollbackTranAsync(); throw; }
    }
}
