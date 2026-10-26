using System.ComponentModel.DataAnnotations;
namespace API.Domains.Logs.Dtos;
public sealed record ExceptionAcknowledgeInput([Required,MinLength(1),MaxLength(200)]long[] Ids);
