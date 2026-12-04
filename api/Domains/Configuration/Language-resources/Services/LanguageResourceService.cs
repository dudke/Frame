// 页面路由 /configuration/language-resources
using API.Authentication.Services;
using API.Common.Repositories;
using API.Domains.Configuration.Dtos;
using API.Domains.Configuration.Entities;
using API.Domains.Configuration.Repositories;
using API.Tools.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace API.Domains.Configuration.Services;
/// <summary>
/// 组织语言覆盖维护 内置文案只作回退 不直接修改程序资源
/// </summary>
/// <param name="repository">语言仓储</param>
/// <param name="current">当前账号</param>
/// <param name="unit">组织事务边界</param>
/// <param name="audit">审计服务</param>
public sealed class LanguageResourceService(RuntimeSettingsRepository repository, CurrentUser current,
    DatabaseUnitOfWork unit, SystemInfrastructureService audit)
{
    /// <summary>
    /// 合并内置文案与组织覆盖供维护页面筛选
    /// </summary>
    /// <returns>语言列表</returns>
    public async Task<List<LanguageResourceItem>> ListAsync()
    {
        var saved = (await repository.LanguagesAsync()).ToDictionary(x => (x.Code, x.Culture));
        var result = new List<LanguageResourceItem>();
        foreach (var item in ApiMessages.Definitions())
            foreach (var culture in new[] { "zh-CN", "en-US", "vi-VN" })
            {
                var value = item.Values.GetValueOrDefault(culture) ?? item.Values["zh-CN"];
                saved.Remove((item.Code, culture), out var row);
                result.Add(new(item.Code, item.Module, culture, item.Values["zh-CN"], row?.Value ?? value,
                    value, row is not null, row?.Enabled ?? true));
            }
        result.AddRange(saved.Values.Select(x => new LanguageResourceItem(x.Code, x.Module, x.Culture, x.Source, x.Value, "", true, x.Enabled)));
        return result.OrderBy(x => x.Module).ThenBy(x => x.Code).ThenBy(x => x.Culture).ToList();
    }
    /// <summary>
    /// 保存语言覆盖并校验模板 禁止改变内置键的参数契约
    /// </summary>
    /// <param name="code">稳定文案键</param>
    /// <param name="culture">支持的语言</param>
    /// <param name="input">翻译内容</param>
    /// <returns>保存任务</returns>
    public Task SaveAsync(string code, string culture, LanguageResourceInput input) => unit.ExecuteAsync(async () =>
    {
        ValidateKey(code, culture);
        var defaults = ApiMessages.Definitions().FirstOrDefault(x => x.Code == code);
        var source = defaults?.Values["zh-CN"] ?? input.Source;
        var module = defaults?.Module ?? input.Module.Trim();
        if (string.IsNullOrWhiteSpace(input.Value) || input.Value.Length > 4000 || source.Length > 4000
            || string.IsNullOrWhiteSpace(module) || module.Length > 100) throw new BusinessException("模块和翻译内容不能为空或超过长度限制");
        try
        {
            var sourceKeys = Slots(source); var valueKeys = Slots(input.Value);
            if (!sourceKeys.SetEquals(valueKeys)) throw new BusinessException("翻译参数与源文案不一致 请保留全部参数索引");
            if (Regex.Matches(input.Value, @"(?<!\{)\{([^{}]*)\}(?!\})", RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(100)).Any(x => !Regex.IsMatch(x.Groups[1].Value, @"^\d+$")))
                throw new FormatException();
            var format = CompositeFormat.Parse(input.Value);
            if (format.MinimumArgumentCount > 32) throw new FormatException();
            _ = string.Format(CultureInfo.InvariantCulture, input.Value, new object?[format.MinimumArgumentCount]);
        }
        catch (Exception error) when (error is FormatException or OverflowException) { throw new BusinessException("翻译模板格式无效 请检查花括号与参数索引"); }
        var existing = await repository.LanguagesAsync();
        if (existing.Any(x => x.Code == code && x.Culture != culture && (x.Source != source || x.Module != module)))
            throw new BusinessException("同一文案键的模块和源文案必须一致");
        if (!existing.Any(x => x.Code == code && x.Culture == culture) && existing.Count >= 10000)
            throw new BusinessException("组织语言资源数量已达到上限");
        if (source.Length > 0 && (existing.Any(x => x.Code != code && x.Source == source)
            || ApiMessages.Definitions().Any(x => x.Code != code && x.Values["zh-CN"] == source)))
            throw new BusinessException("源文案已由其他资源键使用");
        await repository.SaveLanguageAsync(new LanguageResource { Code = code, Module = module, Culture = culture,
            Source = source, Value = input.Value, Enabled = input.Enabled, OrganizationId = current.OrganizationId, CreatedByUserId = current.Id });
        await repository.TouchAsync(current.Id);
        await audit.AuditAsync("language-resource:save", code + ":" + culture);
        return true;
    }, "infrastructure-data:" + current.OrganizationId);
    /// <summary>
    /// 删除组织覆盖并恢复内置默认文案
    /// </summary>
    /// <param name="code">文案键</param>
    /// <param name="culture">语言</param>
    /// <returns>删除任务</returns>
    public Task DeleteAsync(string code, string culture) => unit.ExecuteAsync(async () =>
    {
        ValidateKey(code, culture);
        await repository.DeleteLanguageAsync(code, culture, current.Id);
        await repository.TouchAsync(current.Id);
        await audit.AuditAsync("language-resource:delete", code + ":" + culture);
        return true;
    }, "infrastructure-data:" + current.OrganizationId);
    /// <summary>
    /// 校验语言与文案键格式
    /// </summary>
    /// <param name="code">稳定键</param>
    /// <param name="culture">语言编码</param>
    private static void ValidateKey(string code, string culture)
    {
        if (culture is not ("zh-CN" or "en-US" or "vi-VN") || code.Length > 150
            || !Regex.IsMatch(code, "^[A-Za-z][A-Za-z0-9_.:-]*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
            throw new BusinessException("文案键或语言编码无效");
    }
    /// <summary>
    /// 提取复合格式模板的参数索引
    /// </summary>
    /// <param name="value">模板</param>
    /// <returns>参数集合</returns>
    private static HashSet<int> Slots(string value) => Regex.Matches(value, @"(?<!\{)\{(\d+)(?:[^{}]*)\}(?!\})",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)).Select(x => int.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();
}
