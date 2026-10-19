using API.Authentication.Services;
using API.Common.Dtos;
using API.Common.Entities;
using API.Common.Repositories;
// 公共基础复用 业务规则
using API.Infrastructure;
using FluentValidation;
using Mapster;
using API.Tools.Common;

namespace API.Common.Services;
/// <summary>
/// 面向控制器的模块业务契约 不暴露数据库实体和连接
/// </summary>
/// <typeparam name="TDto">模块入参与出参</typeparam>
public interface ICrudService<TDto> where TDto : BaseDto, new()
{
    /// <summary>
    /// 分页查询
    /// </summary>
    /// <param name="input">分页条件</param>
    /// <returns>分页数据</returns>
    Task<PageResponse<TDto>> PageAsync(PageQuery input);
    /// <summary>
    /// 查询详情
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>详情</returns>
    Task<TDto> GetAsync(long id);
    /// <summary>
    /// 创建数据
    /// </summary>
    /// <param name="input">模块入参</param>
    /// <returns>创建结果</returns>
    Task<TDto> CreateAsync(TDto input);
    /// <summary>
    /// 更新数据
    /// </summary>
    /// <param name="id">主键</param>
    /// <param name="input">模块入参</param>
    /// <returns>更新结果</returns>
    Task<TDto> UpdateAsync(long id, TDto input);
    /// <summary>
    /// 软删除数据
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>删除任务</returns>
    Task DeleteAsync(long id);
    /// <summary>
    /// 导出数据或模板
    /// </summary>
    /// <param name="template">是否只生成模板</param>
    /// <param name="query">当前字段查询条件</param>
    /// <returns>工作簿内容</returns>
    Task<byte[]> ExportAsync(bool template = false, PageQuery? query = null);
    /// <summary>
    /// 整批导入数据
    /// </summary>
    /// <param name="file">工作簿文件</param>
    /// <param name="resource">模块权限前缀</param>
    /// <param name="mapping">一对一列映射 JSON</param>
    /// <returns>导入行数</returns>
    Task<int> ImportAsync(IFormFile file, string resource, string mapping);
    /// <summary>
    /// 返回公开字段定义
    /// </summary>
    /// <returns>字段元数据</returns>
    FieldDefinition[] Fields();
    /// <summary>
    /// 验证文件并解析来源列头
    /// </summary>
    /// <param name="file">工作簿</param>
    /// <returns>列头及允许导入的字段</returns>
    Task<ImportPreview> PreviewAsync(IFormFile file);
}
/// <summary>
/// 通用业务服务 包含分页 CRUD 和 Excel 导入导出 写入均执行验证与业务钩子
/// </summary>
/// <typeparam name="TEntity">数据库实体</typeparam>
/// <typeparam name="TDto">模块 DTO</typeparam>
/// <param name="repository">实体仓储</param>
/// <param name="validator">模块验证器</param>
/// <param name="current">当前用户和数据范围</param>
/// <param name="unit">请求事务</param>
/// <param name="references">关联编码名称服务</param>
public partial class BaseService<TEntity, TDto>(IRepository<TEntity> repository, IValidator<TDto> validator,
    CurrentUser current, DatabaseUnitOfWork unit, DorpService? references = null) : ICrudService<TDto> where TEntity : BaseEntity, new() where TDto : BaseDto, new()
{
    /// <summary>
    /// 实体仓储 仅服务层访问
    /// </summary>
    protected readonly IRepository<TEntity> Repository = repository;
    /// <summary>
    /// 当前用户
    /// </summary>
    protected readonly CurrentUser Current = current;
    /// <summary>
    /// 事务管理器
    /// </summary>
    protected readonly DatabaseUnitOfWork Unit = unit;
    /// <summary>
    /// 当前实体的事务连接边界
    /// </summary>
    protected bool UsesCatalog => DatabaseFactory.IsCatalog(typeof(TEntity));
    /// <summary>
    /// 默认允许工作簿导入 独立建库模块按单组织创建
    /// </summary>
    protected virtual bool SupportsImport => true;
    /// <summary>
    /// 同类写操作使用相同事务锁 跨模块关联服务可覆盖为共同锁
    /// </summary>
    protected virtual string TransactionLockKey => typeof(TEntity).FullName!;
    #region CRUD 公共流程
    /// <summary>
    /// 分页查询
    /// </summary>
    /// <param name="input">分页参数</param>
    /// <returns>模块分页数据</returns>
    public virtual async Task<PageResponse<TDto>> PageAsync(PageQuery input)
    {
        ValidateQuery(input);
        var page = await Repository.PageAsync(input);
        var items = page.Items.Adapt<List<TDto>>();
        await EnrichAsync(items);
        return new(items, page.Total, page.Page, page.PageSize);
    }
    /// <summary>
    /// 读取单条数据
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>公开 DTO</returns>
    public virtual async Task<TDto> GetAsync(long id)
    {
        var item = (await FindAsync(id)).Adapt<TDto>();
        await EnrichAsync([item]);
        return item;
    }
    /// <summary>
    /// 批量补齐列表详情和导出共用的只读展示字段
    /// </summary>
    /// <param name="items">已通过数据范围校验的公开数据</param>
    /// <returns>补齐任务</returns>
    protected virtual Task EnrichAsync(IReadOnlyList<TDto> items) => Task.CompletedTask;
    /// <summary>
    /// 校验查询字段确实向当前身份公开 阻止隐藏字段探测
    /// </summary>
    /// <param name="input">当前查询</param>
    protected void ValidateQuery(PageQuery? input)
    {
        if (FieldCatalog.For(typeof(TEntity)).Any(x => x.Searchable && !ExposesField(x.Key)))
            FieldCatalog.Predicate<TEntity>(input?.Filters, Current.Options, ExposesField);
    }
    /// <summary>
    /// 控制当前身份可见的元数据和工作簿字段
    /// </summary>
    /// <param name="name">字段名</param>
    /// <returns>是否公开</returns>
    protected virtual bool ExposesField(string name) => true;
    /// <summary>
    /// 读取且校验数据权限 不暴露无权限对象是否存在
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>现有实体</returns>
    protected async Task<TEntity> FindAsync(long id) => await Repository.GetAsync(id) ?? throw new BusinessException("数据不存在或无权访问", HttpStatusCode.NotFound);
    /// <summary>
    /// 事务新增数据
    /// </summary>
    /// <param name="input">模块入参</param>
    /// <returns>新增 DTO</returns>
    public virtual Task<TDto> CreateAsync(TDto input) => Unit.ExecuteAsync(() => CreateCoreAsync(input), TransactionLockKey, catalog: UsesCatalog);
    /// <summary>
    /// 事务更新数据
    /// </summary>
    /// <param name="id">主键</param>
    /// <param name="input">模块入参</param>
    /// <returns>更新 DTO</returns>
    public virtual Task<TDto> UpdateAsync(long id, TDto input) => Unit.ExecuteAsync(() => UpdateCoreAsync(id, input), TransactionLockKey, catalog: UsesCatalog);
    /// <summary>
    /// 执行软删除 业务钩子可阻止删除仍被使用的对象
    /// </summary>
    /// <param name="id">主键</param>
    /// <returns>删除任务</returns>
    public virtual async Task DeleteAsync(long id)
    {
        await Unit.ExecuteAsync(async () =>
        {
            await BeforeReadForWriteAsync(id);
            var entity = await FindAsync(id);
            await BeforeDeleteAsync(entity);
            await Repository.SoftDeleteAsync(entity);
            return true;
        }, TransactionLockKey, catalog: UsesCatalog);
    }
    /// <summary>
    /// 新增核心流程 可在导入事务中复用
    /// </summary>
    /// <param name="input">保存入参</param>
    /// <returns>保存结果</returns>
    protected virtual async Task<TDto> CreateCoreAsync(TDto input)
    {
        await validator.ValidateAndThrowAsync(input);
        var entity = new TEntity { CreatedByUserId = Current.Id, OrganizationId = Current.OrganizationId };
        MapInput(input, entity, true);
        await BeforeSaveAsync(entity, input, true);
        await CheckTargetScopeAsync(entity);
        await PersistCreateAsync(entity, input);
        return entity.Adapt<TDto>();
    }
    /// <summary>
    /// 更新核心流程 不允许覆盖主键 时间 密码摘要和删除标记
    /// </summary>
    /// <param name="id">现有主键</param>
    /// <param name="input">保存入参</param>
    /// <param name="importedFields">导入更新时只覆盖匹配字段</param>
    /// <returns>保存结果</returns>
    protected async Task<TDto> UpdateCoreAsync(long id, TDto input, ISet<string>? importedFields = null)
    {
        await BeforeReadForWriteAsync(id);
        var entity = await FindAsync(id);
        if (importedFields is not null)
        {
            var existing = entity.Adapt<TDto>();
            await EnrichAsync([existing]);
            foreach (var property in typeof(TDto).GetProperties().Where(x => x.CanWrite && !importedFields.Contains(x.Name)))
                property.SetValue(input, property.GetValue(existing));
        }
        if (input.UpdatedAt != entity.UpdatedAt)
            throw new BusinessException("数据已被其他人修改，请刷新后重试", HttpStatusCode.Conflict);
        // 生成模块不可编辑的字段从现有实体恢复 再执行完整验证
        if (Attribute.IsDefined(typeof(TDto), typeof(GeneratedEntityAttribute)))
            foreach (var property in typeof(TDto).GetProperties())
            {
                var flags = property.GetCustomAttributes(typeof(GeneratedWriteAttribute), false).Cast<GeneratedWriteAttribute>().SingleOrDefault();
                if (flags is not null && !flags.Edit) property.SetValue(input, typeof(TEntity).GetProperty(property.Name)!.GetValue(entity));
            }
        await validator.ValidateAndThrowAsync(input);
        var previousOrganizationId = entity.OrganizationId;
        MapInput(input, entity, false);
        await BeforeSaveAsync(entity, input, false);
        await CheckTargetScopeAsync(entity, previousOrganizationId);
        await Repository.UpdateAsync(entity);
        return entity.Adapt<TDto>();
    }
    /// <summary>
    /// 只映射允许写入的模块字段
    /// </summary>
    /// <param name="input">DTO 入参</param>
    /// <param name="entity">目标实体</param>
    /// <param name="creating">是否新增</param>
    protected static void MapInput(TDto input, TEntity entity, bool creating)
    {
        if (Attribute.IsDefined(typeof(TDto), typeof(GeneratedEntityAttribute))) GeneratedMapping.Apply(input, entity, creating);
        else input.Adapt(entity, InputMapping);
    }
    /// <summary>
    /// 保存入参的字段映射规则 排除服务端维护字段
    /// </summary>
    private static readonly TypeAdapterConfig InputMapping = CreateInputMapping();
    /// <summary>
    /// 每个模块只创建一次写入白名单映射配置
    /// </summary>
    /// <returns>编译缓存的映射配置</returns>
    private static TypeAdapterConfig CreateInputMapping()
    {
        var config = new TypeAdapterConfig();
        config.NewConfig<TDto, TEntity>().Ignore(x => x.Id).Ignore(x => x.CreatedAt).Ignore(x => x.UpdatedAt)
            .Ignore(x => x.OrganizationId).Ignore(x => x.IsDeleted).Ignore(x => x.CreatedByUserId).Ignore(x => x.UpdateByUserId);
        config.Compile();
        return config;
    }
    /// <summary>
    /// 检查写入后的归属 防止把数据移入无权访问的组织
    /// </summary>
    /// <param name="entity">目标实体</param>
    /// <param name="previousOrganizationId">修改前组织 新增时为空</param>
    /// <returns>检查任务</returns>
    protected virtual Task CheckTargetScopeAsync(TEntity entity, long? previousOrganizationId = null)
    {
        if (!DatabaseFactory.IsShared(typeof(TEntity)) && (!Current.IsAdministrator || !UsesCatalog) && entity.OrganizationId != Current.OrganizationId) throw new BusinessException("不能向其他组织写入数据", HttpStatusCode.Forbidden);
        return Task.CompletedTask;
    }
    /// <summary>
    /// 写入前获取业务并发锁 默认不额外加锁
    /// </summary>
    /// <param name="id">目标主键</param>
    /// <returns>加锁任务</returns>
    protected virtual Task BeforeReadForWriteAsync(long id) => Task.CompletedTask;
    /// <summary>
    /// 新增持久化 默认保存实体 用户模块可改用 Identity
    /// </summary>
    /// <param name="entity">实体</param>
    /// <param name="input">入参</param>
    /// <returns>保存任务</returns>
    protected virtual Task PersistCreateAsync(TEntity entity, TDto input) => Repository.InsertAsync(entity);
    /// <summary>
    /// 保存前业务校验
    /// </summary>
    /// <param name="entity">映射后的实体</param>
    /// <param name="input">模块入参</param>
    /// <param name="creating">是否新增</param>
    /// <returns>检查任务</returns>
    protected virtual Task BeforeSaveAsync(TEntity entity, TDto input, bool creating) => Task.CompletedTask;
    /// <summary>
    /// 删除前业务校验
    /// </summary>
    /// <param name="entity">目标实体</param>
    /// <returns>检查任务</returns>
    protected virtual Task BeforeDeleteAsync(TEntity entity) => Task.CompletedTask;
    #endregion

}
