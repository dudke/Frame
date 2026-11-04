using API.Common.Entities;
using API.Tools.Common;
using SqlSugar;
namespace API.Domains.Personal.News;

/// <summary>采集的公开资讯，GitHub 保留每次榜单，OpenAI 按文章地址去重。</summary>
[SharedConfiguration, SugarTable("personal_news_item")]
[SugarIndex("ix_news_source_collected", nameof(Source), OrderByType.Asc, nameof(CollectedAt), OrderByType.Desc)]
public sealed class NewsArticle : BaseEntity
{
    /// <summary>资讯来源。</summary>
    [SugarColumn(Length = 20)] public string Source { get; set; } = "";
    /// <summary>标题。</summary>
    [SugarColumn(Length = 500)] public string Title { get; set; } = "";
    /// <summary>根据原文生成的中文标题。</summary>
    [SugarColumn(Length = 500, IsNullable = true)] public string? ChineseTitle { get; set; }
    /// <summary>原文地址。</summary>
    [SugarColumn(Length = 2000)] public string Url { get; set; } = "";
    /// <summary>摘要。</summary>
    [SugarColumn(ColumnDataType = "text")] public string Description { get; set; } = "";
    /// <summary>原文发布时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? PublishedAt { get; set; }
    /// <summary>采集时间，GitHub 榜单的批次标识。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone")] public DateTime CollectedAt { get; set; }
    /// <summary>榜单顺位。</summary>
    public int Rank { get; set; }
}

/// <summary>每个来源的采集状态。</summary>
[SharedConfiguration, SugarTable("personal_news_source")]
[SugarIndex("ux_news_source", nameof(Source), OrderByType.Asc, true)]
public sealed class NewsSourceState : BaseEntity
{
    /// <summary>资讯来源。</summary>
    [SugarColumn(Length = 20)] public string Source { get; set; } = "";
    /// <summary>最近一次成功时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? LastSuccessAt { get; set; }
    /// <summary>最近一次尝试时间。</summary>
    [SugarColumn(ColumnDataType = "timestamp with time zone", IsNullable = true)] public DateTime? LastAttemptAt { get; set; }
    /// <summary>最近一次采集是否失败。</summary>
    public bool Failed { get; set; }
}
