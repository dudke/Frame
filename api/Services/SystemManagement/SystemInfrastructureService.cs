using API.Entities;
using API.Repositories;
using API.Tools.Common;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace API.Services;

/// <summary>
/// 组织配置 字典 流水号以及显式业务审计
/// </summary>
/// <param name="repository">组织数据访问仓储</param>
/// <param name="current">当前认证用户</param>
/// <param name="http">当前 HTTP 请求访问器</param>
public sealed class SystemInfrastructureService(InfrastructureRepository repository, CurrentUser current, IHttpContextAccessor http)
{
    /// <summary>
    /// 校验配置 字典或序列编码格式 拒绝空值与非法字符
    /// </summary>
    /// <param name="value">待保存的值</param>
    /// <returns>处理后的字符串</returns>
    public static string Code(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100 ||
            !Regex.IsMatch(value, "^[a-zA-Z0-9_:-]+$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
            throw new BusinessException("编码仅允许字母、数字、下划线、冒号和短横线，最多 100 字符");
        return value;
    }

    /// <summary>
    /// 读取当前组织系统配置列表
    /// </summary>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<SystemConfig>> ConfigsAsync() => repository.ConfigsAsync();
    /// <summary>
    /// 按校验后的编码读取组织配置
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<SystemConfig?> ConfigAsync(string code) => repository.ConfigAsync(Code(code));
    /// <summary>
    /// 维护组织配置及审计字段 保存后记录业务审计
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <param name="name">名称</param>
    /// <param name="value">待保存的值</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveConfigAsync(string code, string name, string value)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || value.Length > 16000) throw new BusinessException("配置名称或值长度无效");
        await repository.SaveConfigAsync(new SystemConfig { Code = Code(code), Name = name, Value = value,
            OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await AuditAsync("config:save", code);
    }
    /// <summary>
    /// 读取指定字典类型 可按权限包含停用项
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="includeDisabled">是否包含停用条目</param>
    /// <returns>符合当前组织与筛选范围的记录集合</returns>
    public Task<List<DictionaryItem>> DictionaryAsync(string type, bool includeDisabled = false) => repository.DictionaryAsync(Code(type), includeDisabled);
    /// <summary>
    /// 按类型与编码保存组织字典条目
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <param name="name">名称</param>
    /// <param name="sort">排序值</param>
    /// <param name="enabled">是否启用</param>
    /// <returns>异步操作完成任务</returns>
    public async Task SaveDictionaryAsync(string type, string code, string name, int sort, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new BusinessException("字典名称长度必须为 1 至 100");
        await repository.SaveDictionaryAsync(new DictionaryItem { Type = Code(type), Code = Code(code), Name = name, Sort = sort,
            Enabled = enabled, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await AuditAsync("dictionary:save", type + ":" + code);
    }
    /// <summary>
    /// 软删除指定字典条目并记录操作审计
    /// </summary>
    /// <param name="type">字典类型编码</param>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作完成任务</returns>
    public async Task DeleteDictionaryAsync(string type, string code)
    {
        await repository.DeleteDictionaryAsync(Code(type), Code(code), current.Id);
        await AuditAsync("dictionary:delete", type + ":" + code);
    }
    /// <summary>
    /// 获取当前组织序列下一个值 由数据库保证原子递增
    /// </summary>
    /// <param name="code">组织内业务编码</param>
    /// <returns>异步操作的业务结果 未命中时按契约返回空或默认值</returns>
    public Task<long> NextAsync(string code) => repository.NextAsync(Code(code), current.Id);
    /// <summary>
    /// 记录当前操作账号 客户端地址及链路关联信息
    /// </summary>
    /// <param name="action">审计操作编码</param>
    /// <param name="target">被操作的业务对象</param>
    /// <returns>异步操作完成任务</returns>
    public Task AuditAsync(string action, string target)
    {
        if (string.IsNullOrWhiteSpace(action) || action.Length > 100 || target.Length > 200) throw new BusinessException("审计动作或目标长度无效");
        var userName = http.HttpContext?.User.Identity?.Name ?? "";
        return repository.InsertAuditAsync(new BusinessAuditLog { Action = action, Target = target,
            Module = action.Split(':')[0], UserName = userName[..Math.Min(100, userName.Length)],
            ClientIp = API.Infrastructure.RequestClient.Ip(http.HttpContext),
            OrganizationId = current.OrganizationId, CreatedByUserId = current.Id, TraceId = Activity.Current?.Id ?? "" });
    }
}
