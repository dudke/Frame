using API.Domains.Personal.Couple.Dtos;
using API.Tools.Common;

namespace API.Domains.Personal.Couple.Services;

/// <summary>
/// 共享空间业务分类使用组织字典 不把界面分类写死在业务中
/// </summary>
public sealed partial class CoupleService
{
    /// <summary>
    /// 新建或变更分类时校验启用字典 历史未修改的分类保持可读可编辑
    /// </summary>
    /// <param name="kind">业务类型</param>
    /// <param name="input">当前提交内容</param>
    /// <param name="previous">编辑前的分类</param>
    /// <returns>校验任务</returns>
    private async Task ValidateCategory(string kind, CoupleInput input, string? previous)
    {
        if (kind is not ("anniversary" or "wish" or "event" or "checklist") || input.Category == previous) return;
        if (string.IsNullOrWhiteSpace(input.Category) || !await repository.CategoryEnabled("couple_" + kind + "_category", input.Category))
            throw new BusinessException("请选择有效的业务分类");
    }
}
