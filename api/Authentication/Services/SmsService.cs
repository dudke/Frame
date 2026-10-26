using API.Authentication.Repositories;
using API.Tools.Common;
using Microsoft.AspNetCore.DataProtection;
namespace API.Authentication.Services;
/// <summary>
/// 短信供应商接入边界 当前只模拟发送 正文加密后交仓储留痕
/// </summary>
/// <param name="repository">发送记录仓储</param>
/// <param name="configuration">短信模式</param>
/// <param name="protection">正文加密</param>
public sealed class SmsService(SmsRepository repository, IConfiguration configuration, IDataProtectionProvider protection)
{
    /// <summary>
    /// 模拟发送与实际送达分别处理 不把正文写入程序日志
    /// </summary>
    /// <param name="phone">目标号码</param>
    /// <param name="content">短信正文</param>
    /// <param name="eventKey">幂等业务键</param>
    /// <returns>发送状态</returns>
    public Task<string> SendAsync(string phone, string content, string eventKey)
    {
        if (configuration["Sms:Mode"] != "Development") throw new BusinessException("短信供应商尚未配置");
        return repository.SaveAsync(phone, protection.CreateProtector("Frame.Sms.v1").Protect(content), eventKey);
    }
}
