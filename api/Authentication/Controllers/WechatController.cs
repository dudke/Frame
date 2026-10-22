using API.Authentication.Dtos;
using API.Authentication.Services;
using API.Infrastructure;
using API.Tools.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Authentication.Controllers;

/// <summary>
/// 小程序微信登录和本人身份绑定
/// </summary>
/// <param name="service">微信身份业务</param>
[ApiController, Authorize, AuthenticatedOnly, Route("api/auth/wechat"), EnableRateLimiting("auth")]
public sealed class WechatController(WechatService service) : ControllerBase
{
    /// <summary>
    /// 返回微信登录可用状态
    /// </summary>
    /// <returns>是否已配置</returns>
    [AllowAnonymous, HttpGet("settings")]
    public ApiResponse<object> Settings() => ApiResponse<object>.Create(HttpContext, new { enabled = service.Enabled, phoneEnabled = service.PhoneEnabled });
    /// <summary>
    /// 验证微信手机号后登录 未确认过的联系手机号要求先验证已有账号
    /// </summary>
    /// <param name="input">微信登录及手机号授权凭据</param>
    /// <returns>令牌或短期绑定证明</returns>
    [AllowAnonymous, HttpPost("phone-login")]
    public async Task<ApiResponse<object>> PhoneLogin(WechatPhoneLoginDto input) => ApiResponse<object>.Create(HttpContext, await service.PhoneLoginAsync(input));
    /// <summary>
    /// 已登录本人确认手机号并绑定微信
    /// </summary>
    /// <param name="input">短期证明或新授权凭据</param>
    /// <returns>验证后的本人手机号</returns>
    [HttpPost("phone-binding")]
    public async Task<ApiResponse<object>> BindPhone(WechatPhoneBindDto input) => ApiResponse<object>.Create(HttpContext, await service.BindPhoneAsync(input));
    /// <summary>
    /// 使用微信一次性凭据登录
    /// </summary>
    /// <param name="input">微信凭据和组织</param>
    /// <returns>绑定提示或令牌</returns>
    [AllowAnonymous, HttpPost("login")]
    public async Task<ApiResponse<object>> Login(WechatDto input) => ApiResponse<object>.Create(HttpContext, await service.LoginAsync(input));
    /// <summary>
    /// 查询本人微信绑定状态
    /// </summary>
    /// <returns>绑定状态</returns>
    [HttpGet("binding")]
    public async Task<ApiResponse<object>> Binding() => ApiResponse<object>.Create(HttpContext, new { bound = await service.BoundAsync() });
    /// <summary>
    /// 绑定当前微信与已登录账号
    /// </summary>
    /// <param name="input">微信凭据</param>
    /// <returns>处理结果</returns>
    [HttpPost("binding")]
    public async Task<ApiResponse<object>> Bind(WechatDto input)
    {
        await service.BindAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
    /// <summary>
    /// 解除当前微信绑定并撤销账号会话
    /// </summary>
    /// <param name="input">微信凭据</param>
    /// <returns>处理结果</returns>
    [HttpPost("unbind")]
    public async Task<ApiResponse<object>> Unbind(WechatDto input)
    {
        await service.UnbindAsync(input);
        return ApiResponse<object>.Create(HttpContext, null);
    }
}
