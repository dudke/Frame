using System.ComponentModel.DataAnnotations;

namespace API.Domains.Personal.Dtos;

public sealed record NoteInviteInput([Required, StringLength(100)] string UserName);
public sealed record NoteReplyInput([Required] bool? Accept);
