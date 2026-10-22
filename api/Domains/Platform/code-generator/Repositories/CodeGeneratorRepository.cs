// 页面路由 /platform/code-generator
using API.Domains.Platform.Dtos;
using API.Common.Repositories;
using API.Domains.Platform.Entities;
// 系统管理代码生成 仓储负责源码文件持久化及占用检查
using API.Infrastructure;
using API.Tools.Common;
namespace API.Domains.Platform.Repositories;

/// <summary>
/// 生成文件的受限持久化 只新增文件 已有文件拒绝覆盖
/// </summary>
/// <param name="environment">运行目录</param>
/// <param name="configuration">代码生成配置</param>
/// <param name="connections">组织数据库连接</param>
/// <param name="logger">补偿失败日志</param>
/// <param name="history">历史记录仓储</param>
/// <param name="options">查询限制</param>
public sealed class CodeGeneratorRepository(IWebHostEnvironment environment, IConfiguration configuration,
    DatabaseConnections connections, ILogger<CodeGeneratorRepository> logger, IRepository<CodeGenerationHistory> history, FrameworkOptions options)
{
    /// <summary>
    /// 串行写入生成文件，避免同时创建同一路径。
    /// </summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);
    /// <summary>
    /// 新增操作记录 组织和操作者由业务层绑定
    /// </summary>
    /// <param name="record">操作记录</param>
    /// <returns>保存任务</returns>
    public Task InsertHistoryAsync(CodeGenerationHistory record) => history.InsertAsync(record);
    /// <summary>
    /// 更新操作结果与源码快照
    /// </summary>
    /// <param name="record">操作记录</param>
    /// <returns>更新任务</returns>
    public Task UpdateHistoryAsync(CodeGenerationHistory record) => history.UpdateAsync(record);
    /// <summary>
    /// 读取当前组织的历史快照
    /// </summary>
    /// <param name="id">记录标识</param>
    /// <returns>操作记录</returns>
    public Task<CodeGenerationHistory?> GetHistoryAsync(long id) => history.GetAsync(id);
    /// <summary>
    /// 软删除历史 保留生成文件和菜单
    /// </summary>
    /// <param name="record">已校验组织的历史</param>
    /// <returns>删除任务</returns>
    public Task DeleteHistoryAsync(CodeGenerationHistory record) => history.SoftDeleteAsync(record);

    /// <summary>
    /// 检查当前组织是否成功完成过指定表的代码生成
    /// </summary>
    /// <param name="organizationId">当前组织</param>
    /// <param name="tableName">表名称</param>
    /// <returns>是否生成成功</returns>
    public Task<bool> CompletedAsync(long organizationId, string tableName) => connections.Tenant.Queryable<CodeGenerationHistory>()
        .Where(x => x.OrganizationId == organizationId && x.TableName == tableName && x.Action == "generate" && x.Status == "success").AnyAsync();
    /// <summary>
    /// 分页读取历史概要 不加载大型结构与源码快照
    /// </summary>
    /// <param name="organizationId">当前组织标识</param>
    /// <param name="input">分页参数</param>
    /// <returns>历史概要</returns>
    public async Task<PageResponse<CodeGenerationHistory>> HistoryAsync(long organizationId, PageQuery input)
    {
        var query = connections.Tenant.Queryable<CodeGenerationHistory>().Where(x => !x.IsDeleted && x.OrganizationId == organizationId);
        var predicate = FieldCatalog.Predicate<CodeGenerationHistory>(input.Filters, options);
        if (predicate is not null) query = query.Where(predicate);
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(x => x.Id).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize)
            .Select(x => new CodeGenerationHistory { Id = x.Id, TableName = x.TableName, Description = x.Description,
                Action = x.Action, Status = x.Status, CreateMenu = x.CreateMenu, CreatedAt = x.CreatedAt,
                CreatedByUserId = x.CreatedByUserId, FinishedAt = x.FinishedAt, Error = x.Error }).ToListAsync();
        foreach (var row in rows)
        {
            row.CreatedAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc);
            if (row.FinishedAt.HasValue) row.FinishedAt = DateTime.SpecifyKind(row.FinishedAt.Value, DateTimeKind.Utc);
        }
        return new(rows, total, input.Page, input.PageSize);
    }
    /// <summary>
    /// 服务端固定的源码根目录 不接受请求指定路径
    /// </summary>
    public string Root => Path.GetFullPath(configuration["CodeGeneration:SourceRoot"] ?? "..", environment.ContentRootPath);
    /// <summary>
    /// 检查生成定义是否已持久化 资源名称只能由业务层校验后的表名派生
    /// </summary>
    /// <param name="resource">资源名称</param>
    /// <returns>是否存在生成定义</returns>
    public bool DefinitionExists(string resource) => File.Exists(Path.Combine(Root, "api/Tools/GeneratedDefinitions", resource + ".json"));
    /// <summary>
    /// 检查目标表是否已存在 不覆盖数据库表
    /// </summary>
    /// <param name="table">表名称</param>
    /// <param name="catalog">是否主库配置表</param>
    /// <returns>是否占用</returns>
    public Task<bool> TableExistsAsync(string table, bool catalog = false)
        => Task.FromResult((catalog ? connections.Catalog : connections.Tenant).DbMaintenance.IsAnyTable(table, false));
    /// <summary>
    /// 校验所有文件必须位于源码树内 且路径不能穿过符号链接
    /// </summary>
    /// <param name="files">生成文件</param>
    public void Check(IReadOnlyList<GeneratedFile> files)
    {
        if (!File.Exists(Path.Combine(Root, "api/API.csproj")) || !File.Exists(Path.Combine(Root, "web/package.json")))
            throw new BusinessException("代码生成源码根目录无效 请检查 CodeGeneration SourceRoot");
        foreach (var file in files)
        {
            var target = Path.GetFullPath(Path.Combine(Root, file.Path));
            if (!target.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new BusinessException("生成路径越界");
            if (File.Exists(target)) throw new BusinessException("目标文件已存在 不覆盖 {0}", HttpStatusCode.Conflict, file.Path);
            var directory = new DirectoryInfo(Path.GetDirectoryName(target)!);
            for (var current = directory; current is not null; current = current.Parent)
            {
                if (current.Exists && current.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new BusinessException("生成路径不能包含符号链接");
                if (current.FullName.Equals(Root, StringComparison.OrdinalIgnoreCase)) break;
            }
        }
    }
    /// <summary>
    /// 新增源码并提交菜单 失败时只补偿本次成功新建的文件
    /// </summary>
    /// <param name="files">生成文件</param>
    /// <param name="commitMenus">菜单事务</param>
    /// <returns>写入任务</returns>
    public async Task WriteAsync(IReadOnlyList<GeneratedFile> files, Func<Task> commitMenus)
    {
        await Gate.WaitAsync();
        var created = new List<string>();
        try
        {
            Check(files);
            foreach (var file in files)
            {
                var target = Path.Combine(Root, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created.Add(target);
                await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
                await writer.WriteAsync(file.Content);
            }
            await commitMenus();
        }
        catch
        {
            foreach (var path in created.AsEnumerable().Reverse())
                try { File.Delete(path); }
                catch (Exception error) { logger.LogError(error, "生成失败后文件补偿失败 {Path}", path); }
            throw;
        }
        finally { Gate.Release(); }
    }
}
