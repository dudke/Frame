// 页面路由 /platform/organizations
using API.Authentication.Services;
using API.Common.Repositories;
using API.Common.Services;
using API.Domains.Platform.Dtos;
using API.Domains.Platform.Entities;
using API.Domains.Platform.Repositories;
// 组织目录与独立数据库 业务规则
using API.Tools.Common;
using FluentValidation;
namespace API.Domains.Platform.Services;
/// <summary>
/// 组织目录维护 创建时初始化独立数据库 组织只允许停用
/// </summary>
/// <param name="repository">组织目录仓储</param>
/// <param name="validator">组织验证器</param>
/// <param name="current">当前账号</param>
/// <param name="unit">目录事务</param>
/// <param name="provider">管理引用校验</param>
/// <param name="provisioning">数据库初始化服务</param>
/// <param name="organizationRepository">数据库统计仓储</param>
public sealed class OrganizationService(IRepository<Organization> repository, IValidator<OrganizationDto> validator,
    CurrentUser current, DatabaseUnitOfWork unit, IServiceProvider provider, OrganizationProvisioningService provisioning, OrganizationRepository organizationRepository)
    : ManagementService<Organization, OrganizationDto>(repository, validator, current, unit, provider)
{
    /// <summary>
    /// 平台管理员查看主库统计 不暴露连接信息
    /// </summary>
    /// <returns>主库只读记录</returns>
    public Task<CatalogDatabaseDto> CatalogAsync()
    {
        if (!Current.IsAdministrator) throw new BusinessException("只有管理员可以查看主库", HttpStatusCode.Forbidden);
        return organizationRepository.CatalogAsync();
    }

    /// <summary>
    /// 组织目录永久保留，只能通过启用状态停用。
    /// </summary>
    public override Task DeleteAsync(long id) => throw new BusinessException("组织不能删除，请停用组织", HttpStatusCode.MethodNotAllowed);
    /// <summary>
    /// 列表附带组织数据库真实占用和表数量
    /// </summary>
    /// <param name="input">分页条件</param>
    /// <returns>组织及数据库统计</returns>
    public override async Task<PageResponse<OrganizationDto>> PageAsync(PageQuery input)
    {
        var page = await base.PageAsync(input);
        await FillStatisticsAsync(page.Items);
        return page;
    }
    /// <summary>
    /// 详情附带数据库统计
    /// </summary>
    /// <param name="id">组织标识</param>
    /// <returns>组织详情</returns>
    public override async Task<OrganizationDto> GetAsync(long id)
    {
        var result = await base.GetAsync(id);
        await FillStatisticsAsync([result]);
        return result;
    }
    /// <summary>
    /// 仅统计当前请求有权读取的组织目录
    /// </summary>
    /// <param name="rows">已过滤权限的组织</param>
    /// <returns>填充任务</returns>
    private async Task FillStatisticsAsync(IEnumerable<OrganizationDto> rows)
    {
        var data = rows.ToArray();
        var statistics = await organizationRepository.StatisticsAsync(data.Select(x => x.DatabaseName));
        foreach (var row in data)
            if (statistics.TryGetValue(row.DatabaseName, out var value)) { row.DatabaseSizeBytes = value.Size; row.TableCount = value.Tables; }
    }

    /// <summary>
    /// 创建数据库必须逐组织执行 不提供事务式批量导入
    /// </summary>
    protected override bool SupportsImport => false;
    /// <summary>
    /// 全局管理员新建组织和独立数据库
    /// </summary>
    /// <param name="input">组织目录信息</param>
    /// <returns>初始化完成的组织</returns>
    public override async Task<OrganizationDto> CreateAsync(OrganizationDto input)
    {
        if (!Current.IsAdministrator) throw new BusinessException("只有管理员可以创建其他组织", HttpStatusCode.Forbidden);
        if (input.ParentId is long parent && await Repository.GetAsync(parent) is null) throw new BusinessException("上级组织不存在");
        return await provisioning.CreateAsync(input);
    }
}
