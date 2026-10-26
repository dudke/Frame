// 页面路由 /personal/accounting/currencies
using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

/// <summary>
/// 2026 年十月十九日参考汇率 每单位币种折合人民币
/// </summary>
public static class AccountingCurrencies
{
    /// <summary>
    /// 仅用于初始化数据库 不覆盖用户编辑
    /// </summary>
    public static readonly AccountingCurrencyOption[] Options = [new("CNY", "人民币", 2, 1m), new("USD", "美元", 2, 6.6808m), new("VND", "越南盾", 0, 0.000258000246m)];

}

/// <summary>
/// 录入与汇总共用币种定义
/// </summary>
/// <param name="Code">ISO 币种编码</param>
/// <param name="Name">显示名称</param>
/// <param name="Decimals">小数位数</param>
/// <param name="ExchangeRate">折合人民币参考汇率</param>
public sealed record AccountingCurrencyOption(string Code, string Name, int Decimals, decimal ExchangeRate);

/// <summary>
/// 新增币种配置 编码与金额精度创建后固定
/// </summary>
public sealed class AccountingCurrencyCreateInput
{
    /// <summary>
    /// 三位字母币种编码
    /// </summary>
    [Required, RegularExpression("^[A-Za-z]{3}$")] public string Code { get; set; } = "";
    /// <summary>
    /// 币种名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// 金额小数位 与现有金额存储精度一致
    /// </summary>
    [Range(0, 2)] public int Decimals { get; set; } = 2;
    /// <summary>
    /// 币种折合人民币报价 越南盾沿用反向报价
    /// </summary>
    public decimal QuotedRate { get; set; }
    /// <summary>
    /// 人民币折外币或外币折人民币 空值保留已有方向
    /// </summary>
    [RegularExpression("^(cny-to-foreign|foreign-to-cny)$")] public string? QuoteDirection { get; set; }
}

/// <summary>
/// 汇率维护输入 编码及精度不允许更改
/// </summary>
public sealed class AccountingCurrencyInput
{
    /// <summary>
    /// 显示名称
    /// </summary>
    [Required, StringLength(80)] public string Name { get; set; } = "";
    /// <summary>
    /// 美元报价为美元折人民币 越南盾报价为人民币折越南盾
    /// </summary>
    public decimal QuotedRate { get; set; }
    /// <summary>
    /// 人民币折外币或外币折人民币 空值保留已有方向
    /// </summary>
    [RegularExpression("^(cny-to-foreign|foreign-to-cny)$")] public string? QuoteDirection { get; set; }
    /// <summary>
    /// 当前并发版本
    /// </summary>
    public DateTime? Version { get; set; }
}
