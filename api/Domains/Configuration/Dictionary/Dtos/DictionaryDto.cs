// 页面路由 /configuration/dictionary
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Configuration.Dtos;

/// <summary>字典维护摘要，不返回完整实体审计字段。</summary>
public sealed record DictionaryDefinitionDto(string Code, string Name, string Remark, string Category, bool Enabled, bool IsSystem);

/// <summary>字典条目摘要，业务值使用类型和编码定位。</summary>
public sealed record DictionaryItemDto(string Type, string Code, string Name, int Sort, bool Enabled, string Remark, bool IsSystem);

/// <summary>
/// 字典条目名称 排序及启用状态
/// </summary>
/// <param name="Name">名称</param>
/// <param name="Sort">排序值</param>
/// <param name="Enabled">是否启用</param>
/// <param name="Remark">备注</param>
public sealed record DictionaryInput([Required, StringLength(100)] string Name, int Sort = 0, bool Enabled = true,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "");

/// <summary>
/// 字典类型的中文名称 用途与状态
/// </summary>
/// <param name="Name">显示名称</param>
/// <param name="Remark">备注</param>
/// <param name="Enabled">启用状态</param>
/// <param name="Category">所属业务菜单或公共分类</param>
public sealed record DictionaryTypeInput([Required, StringLength(100)] string Name,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Remark = "", bool Enabled = true, [Required, StringLength(100)] string Category = "公共");
