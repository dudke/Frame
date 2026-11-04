namespace API.Domains.Configuration.Dtos;

/// <summary>收件箱显示字段，正文保留完整内容，不传实体审计及归属冗余字段。</summary>
public sealed record NotificationItemDto(long Id, string Title, string Content, string Category, string CategoryName, DateTime CreatedAt, DateTime? ReadAt);
