using API.Domains.Personal.Chat.Repositories;
using API.Domains.Personal.Chat.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace API.Domains.Personal.Chat.Controllers;

[PersistentAccountCommands, ApiController, Authorize, Route("api/personal/chat/calls"), ResourcePermission("chat-messages")]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("account-chat")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ChatCallsController(ChatRepository chat, ChatAccessRepository access, ChatCallRegistry registry, IConfiguration configuration) : ControllerBase
{
    public sealed record StartCall(string Kind);
    public sealed record RedeemCall(string Ticket);
    public sealed record CallAction(string Action, string? Sdp);

    private Uri? PageUrl => Uri.TryCreate(configuration["ChatCalls:PublicPageUrl"], UriKind.Absolute, out var url) &&
        url.Scheme == Uri.UriSchemeHttps && url.UserInfo.Length == 0 &&
        url.Query.Length == 0 && url.Fragment.Length == 0 ? url : null;

    [HttpGet("incoming"), ResourceAction("read")]
    public ApiResponse<object> Incoming() => OkData(new { enabled = PageUrl != null, incoming = PageUrl == null ? null : registry.Incoming(chat.Store.Actor) });

    [HttpPost("conversations/{id:long}"), ResourceAction("send")]
    public async Task<ApiResponse<object>> Start(long id, StartCall input)
    {
        var page = RequirePage();
        if (input.Kind is not ("voice" or "video")) throw new BusinessException("通话类型无效");
        var identity = Current();
        await access.RequireCall(identity, id);
        var (conversation, _) = await chat.Participant(id);
        var peer = conversation.LowUserId == identity.User ? conversation.HighUserId : conversation.LowUserId;
        var caller = await chat.Store.Db.Queryable<API.Domains.SystemManagement.Entities.User>().Where(user => user.Id == identity.User)
            .Select(user => user.DisplayName).FirstAsync();
        return Link(page, registry.Start(id, peer, string.IsNullOrWhiteSpace(caller) ? "好友" : caller, input.Kind, identity));
    }

    [HttpPost("{id:guid}/join"), ResourceAction("read")]
    public async Task<ApiResponse<object>> Join(Guid id)
    {
        var page = RequirePage();
        var identity = Current();
        await access.RequireCall(identity, registry.Conversation(id, identity.User));
        return Link(page, registry.Join(id, identity));
    }

    [AllowAnonymous, HttpPost("redeem"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("chat-call-page")]
    public async Task<ApiResponse<object>> Redeem(RedeemCall input)
    {
        RequirePage();
        var credential = registry.Redeem(ValidateKey(input.Ticket));
        await CheckAccess(registry.Authenticate(credential));
        var stun = configuration["ChatCalls:StunUrl"];
        var turn = configuration["ChatCalls:TurnUrl"];
        var secret = configuration["ChatCalls:TurnSecret"];
        var servers = new List<object>();
        if (!string.IsNullOrEmpty(stun)) servers.Add(new { urls = stun });
        if (!string.IsNullOrEmpty(turn) && !string.IsNullOrEmpty(secret))
        {
            var username = DateTimeOffset.UtcNow.AddMinutes(35).ToUnixTimeSeconds() + ":frame-" + credential[..16];
            var password = Convert.ToBase64String(HMACSHA1.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(username)));
            servers.Add(new { urls = turn, username, credential = password });
        }
        return OkData(new { credential, iceServers = servers });
    }

    [AllowAnonymous, HttpGet("state"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("chat-call-page")]
    public Task<ApiResponse<object>> State() => Update(null, null);

    [AllowAnonymous, HttpPost("state"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("chat-call-page")]
    [RequestSizeLimit(70000)]
    public Task<ApiResponse<object>> Act(CallAction input) => Update(input.Action, input.Sdp);

    private async Task<ApiResponse<object>> Update(string? action, string? sdp)
    {
        RequirePage();
        var ticket = registry.Authenticate(ValidateKey(Request.Headers["X-Frame-Call"].ToString()));
        if (action != "end") await CheckAccess(ticket);
        return OkData(registry.Update(ticket, action, sdp));
    }

    private async Task CheckAccess(ChatCallRegistry.Ticket ticket)
    {
        try { await access.RequireCall(ticket.Identity, ticket.Call.ConversationId); }
        catch (BusinessException)
        {
            registry.Update(ticket, "end", null);
            throw;
        }
    }

    private ChatConnection Current()
    {
        if (!long.TryParse(User.FindFirstValue("sid"), out var session) ||
            !long.TryParse(User.FindFirstValue("org"), out var org))
            throw new BusinessException("登录状态已失效", HttpStatusCode.Unauthorized);
        return new("", chat.Store.Actor, session, org, User.FindFirstValue("stamp") ?? "", () => {});
    }

    private ApiResponse<object> OkData(object data) => ApiResponse<object>.Create(HttpContext, data);
    private ApiResponse<object> Link(Uri page, string ticket) => OkData(new { url = new UriBuilder(page) { Fragment = ticket }.Uri.AbsoluteUri });
    private Uri RequirePage() => PageUrl ?? throw new BusinessException("通话服务尚未启用", HttpStatusCode.ServiceUnavailable);
    private static string ValidateKey(string? key) => key is { Length: 64 } && key.All(char.IsAsciiHexDigit)
        ? key : throw new BusinessException("通话凭据无效", HttpStatusCode.Unauthorized);
}
