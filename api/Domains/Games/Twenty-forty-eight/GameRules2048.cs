namespace API.Domains.Games;
/// <summary>第一版规则标识 成绩由客户端上报 仅作为个人娱乐记录</summary>
public static class GameRules2048
{
    /// <summary>业务编码。</summary>
    public const string Code = "twenty-forty-eight";
    /// <summary>并发版本号。</summary>
    public const int Version = 1;
    /// <summary>2048 游戏规则：验证棋盘单元值是否合法。</summary>
    /// <param name="value">待处理值。</param>
    /// <returns>操作结果。</returns>
    public static bool ValidCell(int value) => value >= 0 && value <= 1073741824 && (value == 0 || (value & (value - 1)) == 0);
}
