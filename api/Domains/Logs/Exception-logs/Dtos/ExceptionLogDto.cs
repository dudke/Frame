using System.ComponentModel.DataAnnotations;
namespace API.Domains.Logs.Dtos;
/// <summary>异常日志确认请求</summary>
/// <param name="Ids">标识列表。</param>
public sealed record ExceptionAcknowledgeInput([Required,MinLength(1),MaxLength(200)]long[] Ids);
