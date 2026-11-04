namespace API.Domains.Games;
/// <summary>自由五子棋 无禁手 联机落子由服务器验证</summary>
public static class GameRulesGomoku
{
    // 兼容旧的纯数组存档；新存档在原有文本列中保存棋盘与顺序，无需迁移真实数据。
    public static int[] Cells(string json)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        var root=doc.RootElement;
        return System.Text.Json.JsonSerializer.Deserialize<int[]>((root.ValueKind==System.Text.Json.JsonValueKind.Array?root:root.GetProperty("cells")).GetRawText())!;
    }
    public static List<API.Domains.Games.Dtos.GomokuStep>? Steps(string json)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        if(doc.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Object || !doc.RootElement.TryGetProperty("steps",out var steps) || steps.ValueKind==System.Text.Json.JsonValueKind.Null)return null;
        return System.Text.Json.JsonSerializer.Deserialize<List<API.Domains.Games.Dtos.GomokuStep>>(steps.GetRawText());
    }
    /// <summary>业务编码。</summary>
    public const string Code = "gomoku";
    /// <summary>并发版本号。</summary>
    public const int Version = 1;
    /// <summary>五子棋规则：验证棋盘单元值是否合法。</summary>
    /// <param name="value">待处理值。</param>
    /// <returns>操作结果。</returns>
    public static bool ValidCell(int value) => value is >= 0 and <= 2;
    /// <summary>五子棋规则：执行落子并判断胜负。</summary>
    /// <param name="cells">棋盘格子状态。</param>
    /// <param name="index">棋盘位置索引。</param>
    /// <param name="color">棋子颜色。</param>
    /// <returns>操作结果。</returns>
    public static int Place(int[] cells,int index,int color)
    {
        if(cells.Length!=225||cells.Any(x=>!ValidCell(x))||index is <0 or >=225||color is <1 or >2)throw new API.Tools.Common.BusinessException("落子位置无效");
        var black=cells.Count(x=>x==1);var white=cells.Count(x=>x==2);
        if((black!=white&&black!=white+1)||(black==white?1:2)!=color)throw new API.Tools.Common.BusinessException("尚未轮到你落子");
        if(cells[index]!=0)throw new API.Tools.Common.BusinessException("此处已有棋子");
        cells[index]=color;var row=index/15;var col=index%15;
        foreach(var (dr,dc) in new[]{(1,0),(0,1),(1,1),(1,-1)})
        {
            var count=1;
            foreach(var sign in new[]{-1,1})for(var step=1;step<15;step++)
            {var r=row+dr*step*sign;var c=col+dc*step*sign;if(r<0||r>=15||c<0||c>=15||cells[r*15+c]!=color)break;count++;}
            if(count>=5)return color;
        }
        return 0;
    }
}
