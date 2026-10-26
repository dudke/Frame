namespace API.Domains.Games;
/// <summary>自由五子棋，无禁手；联机落子由服务器验证。</summary>
public static class GameRulesGomoku
{
    public const string Code = "gomoku";
    public const int Version = 1;
    public static bool ValidCell(int value) => value is >= 0 and <= 2;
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
