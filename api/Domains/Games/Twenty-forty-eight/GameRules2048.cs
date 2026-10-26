namespace API.Domains.Games;
/// <summary>第一版规则标识；成绩由客户端上报，仅作为个人娱乐记录。</summary>
public static class GameRules2048
{
    public const string Code = "twenty-forty-eight";
    public const int Version = 1;
    public static bool ValidCell(int value) => value >= 0 && value <= 1073741824 && (value == 0 || (value & (value - 1)) == 0);
}
