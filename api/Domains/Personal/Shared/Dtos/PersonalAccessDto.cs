namespace API.Domains.Personal.Dtos;
public sealed record PersonalAccessInput(long ReaderUserId, long OwnerUserId, string Resource, bool Enabled);
public sealed record PersonalRoleInput(long UserId, string[] MenuCodes, bool Enabled);
