using SqlSugar;
namespace API.Common.Services;
/// <summary>仅由既有显式结构同步流程调用 不在请求或登录时修改数据库</summary>
public static class AccountFeatureSchema
{
    /// <summary>个人功能表结构：同步数据库索引。</summary>
    /// <param name="db">数据库客户端。</param>
    public static Task SynchronizeIndexes(SqlSugarClient db) => db.Ado.ExecuteCommandAsync(
        "CREATE UNIQUE INDEX IF NOT EXISTS ux_personal_game_active ON personal_game_session(owner_user_id, game, rules_version) WHERE is_deleted = false AND ended_at IS NULL");
}
