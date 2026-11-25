namespace API.Authentication.Dtos;

/// <summary>本人小程序模块偏好。</summary>
public sealed class MiniProgramPreferencesDto
{
    /// <summary>自动进入上次模块。</summary>
    public bool AutoLoad { get; set; } = true;
    /// <summary>已启用模块。</summary>
    public string[] Enabled { get; set; } = [];
    /// <summary>上次使用模块。</summary>
    public string Last { get; set; } = "";
}
