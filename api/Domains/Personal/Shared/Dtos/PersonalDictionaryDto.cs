namespace API.Domains.Personal.Dtos;
public sealed record PersonalDictionaryInput(string Code, string Name, bool Enabled, int Sort, long? SpaceId, string Action);
