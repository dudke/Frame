namespace API.Domains.Games.Dtos;
public sealed record GameStartInput(string ClientRequestId, string Game, int RulesVersion, string Board);
public sealed record GameSaveInput(string ClientRequestId, int Version, string Board, int Score, int Moves, int DurationSeconds, string? Result);
public sealed record GameDeleteInput(string ClientRequestId, int Version);
