using API.Authentication.Services;
using API.Common.Dtos;
using API.Common.Entities;
using API.Common.Repositories;
// 公共主子表业务 主表和明细共享事务与组织边界
using API.Tools.Common;
using FluentValidation;
using Mapster;
namespace API.Common.Services;

/// <summary>
/// 主子表通用业务 保存完整明细集合 不允许跨主表引用
/// </summary>
/// <typeparam name="TEntity">主表实体</typeparam>
/// <typeparam name="TDto">主表模型</typeparam>
/// <typeparam name="TDetail">明细实体</typeparam>
/// <typeparam name="TDetailDto">明细模型</typeparam>
/// <param name="repository">主表仓储</param>
/// <param name="validator">主表验证器</param>
/// <param name="current">当前用户</param>
/// <param name="unit">共享事务</param>
/// <param name="details">明细仓储</param>
/// <param name="detailValidator">明细验证器</param>
/// <param name="references">关联编码名称服务</param>
public class MasterDetailService<TEntity, TDto, TDetail, TDetailDto>(IRepository<TEntity> repository,
    IValidator<TDto> validator, CurrentUser current, DatabaseUnitOfWork unit, IRepository<TDetail> details,
    IValidator<TDetailDto> detailValidator, DorpService? references = null) : BaseService<TEntity, TDto>(repository, validator, current, unit, references)
    where TEntity : BaseEntity, new() where TDto : BaseDto, IMasterDto<TDetailDto>, new()
    where TDetail : BaseEntity, IDetailEntity, new() where TDetailDto : BaseDto, new()
{
    /// <summary>
    /// 主子表使用编辑弹窗保存完整明细 不开放不包含明细的工作簿导入
    /// </summary>
    protected override bool SupportsImport => false;
    /// <summary>
    /// 子表查询字段复用公共字段白名单
    /// </summary>
    /// <returns>子表字段元数据</returns>
    public FieldDefinition[] DetailFields() => FieldCatalog.For(typeof(TDetail));
    /// <summary>
    /// 校验主表可访问后分页查询其明细 主表归属条件不能由客户端覆盖
    /// </summary>
    /// <param name="id">主表标识</param>
    /// <param name="input">分页及字段查询条件</param>
    /// <returns>当前主表的明细分页</returns>
    public async Task<PageResponse<TDetailDto>> DetailPageAsync(long id, PageQuery input)
    {
        await FindAsync(id);
        var page = await details.PageAsync(input, row => row.MasterId == id);
        return new(page.Items.Adapt<List<TDetailDto>>(), page.Total, page.Page, page.PageSize);
    }
    /// <summary>
    /// 读取主表及当前有效明细
    /// </summary>
    /// <param name="id">主表标识</param>
    /// <returns>聚合详情</returns>
    public override async Task<TDto> GetAsync(long id)
    {
        var result = await base.GetAsync(id);
        var items = await details.ListAsync(x => x.MasterId == id, Current.Options.MaxTreeNodes + 1);
        if (items.Count > Current.Options.MaxTreeNodes) throw new BusinessException("明细数量超过配置上限");
        result.Details = items.Adapt<List<TDetailDto>>();
        return result;
    }
    /// <summary>
    /// 同一事务新增主表和明细
    /// </summary>
    /// <param name="input">聚合入参</param>
    /// <returns>聚合详情</returns>
    public override Task<TDto> CreateAsync(TDto input) => Unit.ExecuteAsync(async () =>
    {
        var result = await base.CreateAsync(input);
        await SaveDetailsAsync(result.Id, input.Details, true);
        return await GetAsync(result.Id);
    }, TransactionLockKey, catalog: UsesCatalog);
    /// <summary>
    /// 同一事务更新主表及完整明细集合
    /// </summary>
    /// <param name="id">主表标识</param>
    /// <param name="input">聚合入参</param>
    /// <returns>聚合详情</returns>
    public override Task<TDto> UpdateAsync(long id, TDto input) => Unit.ExecuteAsync(async () =>
    {
        await base.UpdateAsync(id, input);
        await SaveDetailsAsync(id, input.Details, false);
        return await GetAsync(id);
    }, TransactionLockKey, catalog: UsesCatalog);
    /// <summary>
    /// 同一事务软删除主表及明细
    /// </summary>
    /// <param name="id">主表标识</param>
    /// <returns>删除任务</returns>
    public override async Task DeleteAsync(long id) => await Unit.ExecuteAsync(async () =>
    {
        await FindAsync(id);
        var items = await details.ListAsync(x => x.MasterId == id, Current.Options.MaxTreeNodes + 1);
        if (items.Count > Current.Options.MaxTreeNodes) throw new BusinessException("明细数量超过配置上限");
        foreach (var item in items) await details.SoftDeleteAsync(item);
        await base.DeleteAsync(id);
        return true;
    }, TransactionLockKey, catalog: UsesCatalog);
    /// <summary>
    /// 保存明细 更新必须属于当前主表 未提交的旧明细软删除
    /// </summary>
    /// <param name="masterId">主表标识</param>
    /// <param name="input">明细入参</param>
    /// <param name="creating">是否新建主表</param>
    /// <returns>保存任务</returns>
    private async Task SaveDetailsAsync(long masterId, List<TDetailDto> input, bool creating)
    {
        if (input is null || input.Count > Current.Options.MaxTreeNodes) throw new BusinessException("明细数量超过配置上限");
        // 保存和删除均按明细容量读取 避免普通分页上限导致遗漏旧明细
        var existing = await details.ListAsync(x => x.MasterId == masterId, Current.Options.MaxTreeNodes + 1);
        if (existing.Count > Current.Options.MaxTreeNodes) throw new BusinessException("明细数量超过配置上限");
        var ids = new HashSet<long>();
        foreach (var dto in input)
        {
            if (dto.Id < 0 || (dto.Id != 0 && !ids.Add(dto.Id))) throw new BusinessException("明细标识重复或无效");
            var item = dto.Id == 0 ? new TDetail { MasterId = masterId, OrganizationId = Current.OrganizationId, CreatedByUserId = Current.Id }
                : existing.SingleOrDefault(x => x.Id == dto.Id) ?? throw new BusinessException("明细不属于当前主表", HttpStatusCode.Conflict);
            if (creating && dto.Id != 0) throw new BusinessException("新增主表不能引用已有明细");
            if (dto.Id != 0 && dto.UpdatedAt != item.UpdatedAt)
                throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
            if (dto.Id != 0)
                foreach (var property in typeof(TDetailDto).GetProperties())
                {
                    var flags = property.GetCustomAttributes(typeof(GeneratedWriteAttribute), false).Cast<GeneratedWriteAttribute>().SingleOrDefault();
                    if (flags is not null && !flags.Edit) property.SetValue(dto, typeof(TDetail).GetProperty(property.Name)!.GetValue(item));
                }
            await detailValidator.ValidateAndThrowAsync(dto);
            GeneratedMapping.Apply(dto, item, dto.Id == 0);
            // 明细归属仅由服务端绑定 不接受客户端覆盖
            item.MasterId = masterId;
            if (dto.Id == 0) await details.InsertAsync(item); else await details.UpdateAsync(item);
        }
        foreach (var item in existing.Where(x => !ids.Contains(x.Id))) await details.SoftDeleteAsync(item);
    }
}

/// <summary>
/// 生成字段按新增编辑标记写入 公共字段及主表关联始终由服务端维护
/// </summary>
public static class GeneratedMapping
{
    /// <summary>
    /// 仅复制显式允许写入的业务属性
    /// </summary>
    /// <param name="dto">公开模型</param>
    /// <param name="entity">目标实体</param>
    /// <param name="creating">是否新增</param>
    public static void Apply(object dto, object entity, bool creating)
    {
        foreach (var property in dto.GetType().GetProperties())
        {
            var flags = property.GetCustomAttributes(typeof(GeneratedWriteAttribute), false).Cast<GeneratedWriteAttribute>().SingleOrDefault();
            if (flags is not null && (creating ? flags.Create : flags.Edit))
                entity.GetType().GetProperty(property.Name)?.SetValue(entity, property.GetValue(dto));
        }
    }
}
