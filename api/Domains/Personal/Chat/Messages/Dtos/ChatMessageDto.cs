namespace API.Domains.Personal.Chat.Dtos;
public sealed record ChatSendInput(string ClientRequestId, string Body, long? AttachmentId = null);
public sealed record ChatReadInput(long MessageId);
public sealed record ChatPreferenceInput(string ClientRequestId, int Version, bool Pinned, bool Hidden);
