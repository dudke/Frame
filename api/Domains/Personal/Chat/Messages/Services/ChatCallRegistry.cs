using API.Infrastructure;
using API.Tools.Common;
using System.Security.Cryptography;

namespace API.Domains.Personal.Chat.Services;

// A single API instance owns the short-lived signaling state. Media never passes through this registry.
public sealed class ChatCallRegistry
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, Call> calls = new();
    private readonly Dictionary<string, Ticket> tickets = new();
    private readonly Dictionary<string, Ticket> credentials = new();

    public sealed record Ticket(Call Call, ChatConnection Identity, DateTimeOffset Expires);
    public sealed class Call(long conversationId, long caller, long callee, string name, string kind)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public long ConversationId { get; } = conversationId;
        public long Caller { get; } = caller;
        public long Callee { get; } = callee;
        public string CallerName { get; } = name;
        public string Kind { get; } = kind;
        public DateTimeOffset Expires { get; set; } = DateTimeOffset.UtcNow.AddSeconds(60);
        public DateTimeOffset CallerSeen { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset CalleeSeen { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? NegotiationDeadline { get; set; }
        public string State { get; set; } = "ringing";
        public string? Offer { get; set; }
        public string? Answer { get; set; }
    }

    public string Start(long conversationId, long callee, string name, string kind, ChatConnection identity)
    {
        lock (gate)
        {
            Clean();
            if (calls.Count >= 256) throw new BusinessException("通话暂时繁忙，请稍后重试", HttpStatusCode.ServiceUnavailable);
            if (calls.Values.Any(call => call.State != "ended" && (
                call.Caller == identity.User || call.Callee == identity.User || call.Caller == callee || call.Callee == callee)))
                throw new BusinessException("你或对方已有通话", HttpStatusCode.Conflict);
            var call = new Call(conversationId, identity.User, callee, name, kind);
            calls.Add(call.Id, call);
            return Issue(call, identity);
        }
    }

    public object? Incoming(long actor)
    {
        lock (gate)
        {
            Clean();
            var call = calls.Values.FirstOrDefault(call => call.Callee == actor && call.State == "ringing");
            return call == null ? null : new { call.Id, call.ConversationId, call.CallerName, call.Kind };
        }
    }

    public long Conversation(Guid id, long callee)
    {
        lock (gate) { return Waiting(id, callee).ConversationId; }
    }

    public string Join(Guid id, ChatConnection identity)
    {
        lock (gate) { return Issue(Waiting(id, identity.User), identity); }
    }

    public string Redeem(string key)
    {
        lock (gate)
        {
            Clean();
            if (!tickets.Remove(key, out var ticket) || ticket.Call.State == "ended") throw Expired();
            if (credentials.Values.Any(item => item.Call == ticket.Call && item.Identity.User == ticket.Identity.User))
                throw new BusinessException("此通话已在另一个页面打开", HttpStatusCode.Conflict);
            var credential = NewKey();
            credentials.Add(credential, ticket with { Expires = DateTimeOffset.UtcNow.AddMinutes(31) });
            return credential;
        }
    }

    public Ticket Authenticate(string key)
    {
        lock (gate)
        {
            Clean();
            return credentials.TryGetValue(key, out var ticket) ? ticket : throw Expired();
        }
    }

    public object Update(Ticket ticket, string? action, string? sdp)
    {
        lock (gate)
        {
            Clean();
            var call = ticket.Call;
            var caller = call.Caller == ticket.Identity.User;
            var now = DateTimeOffset.UtcNow;
            if (caller) call.CallerSeen = now;
            else call.CalleeSeen = now;
            switch (action)
            {
                case null: break;
                case "end":
                    End(call, now);
                    break;
                case "accept" when !caller && call.State == "ringing":
                    call.State = "accepted";
                    call.Expires = now.AddMinutes(30);
                    call.NegotiationDeadline = now.AddSeconds(40);
                    break;
                case "offer" when caller && call.State == "accepted" && call.Offer == null && ValidSdp(sdp):
                    call.Offer = sdp;
                    break;
                case "answer" when !caller && call.State == "accepted" && call.Offer != null && call.Answer == null && ValidSdp(sdp):
                    call.Answer = sdp;
                    call.NegotiationDeadline = null;
                    break;
                default:
                    throw new BusinessException("通话状态已变化，请重新发起", HttpStatusCode.Conflict);
            }
            return new { call.Kind, call.State, caller, offer = caller ? null : call.Offer, answer = caller ? call.Answer : null };
        }
    }

    private Call Waiting(Guid id, long callee)
    {
        Clean();
        return calls.TryGetValue(id, out var call) && call.Callee == callee && call.State == "ringing" ? call : throw Expired();
    }

    private string Issue(Call call, ChatConnection identity)
    {
        foreach (var old in tickets.Where(pair => pair.Value.Call == call && pair.Value.Identity.User == identity.User).Select(pair => pair.Key).ToArray())
            tickets.Remove(old);
        var key = NewKey();
        tickets.Add(key, new Ticket(call, identity, DateTimeOffset.UtcNow.AddSeconds(45)));
        return key;
    }

    private void Clean()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var call in calls.Values)
            if (call.State != "ended" && (call.Expires <= now ||
                call.NegotiationDeadline is DateTimeOffset deadline && deadline <= now ||
                call.State == "accepted" && (now - call.CallerSeen > TimeSpan.FromSeconds(25) || now - call.CalleeSeen > TimeSpan.FromSeconds(25))))
                End(call, now);
        foreach (var id in calls.Where(pair => pair.Value.State == "ended" && pair.Value.Expires <= now).Select(pair => pair.Key).ToArray())
            calls.Remove(id);
        foreach (var key in tickets.Where(pair => pair.Value.Expires <= now || pair.Value.Call.State == "ended").Select(pair => pair.Key).ToArray())
            tickets.Remove(key);
        foreach (var key in credentials.Where(pair => pair.Value.Expires <= now || !calls.ContainsKey(pair.Value.Call.Id)).Select(pair => pair.Key).ToArray())
            credentials.Remove(key);
    }

    private static void End(Call call, DateTimeOffset now)
    {
        if (call.State == "ended") return;
        call.State = "ended";
        call.Expires = now.AddSeconds(10);
        call.Offer = call.Answer = null;
    }

    private static string NewKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static bool ValidSdp(string? sdp) => sdp is { Length: > 0 and <= 32768 } && sdp.StartsWith("v=0", StringComparison.Ordinal);
    private static BusinessException Expired() => new("通话邀请已失效", HttpStatusCode.Gone);
}
