using API.Domains.SystemManagement.Entities;
namespace API.Common.Services;

/// <summary>账号功能菜单；已有账号通过授权界面显式升级，不在登录时补权。</summary>
public static class AccountFeatureMenus
{
    public static void Add(List<Menu> rows, long organization)
    {
        var personal = rows.Single(x => x.Code == "personal");
        var todos = new Menu { Code = "todos-group", Name = "个人待办", Kind = "directory", ParentId = personal.Id };
        var chat = new Menu { Code = "chat-group", Name = "在线聊天", Kind = "directory", ParentId = personal.Id };
        var games = new Menu { Code = "games", Name = "小游戏", Kind = "directory" };
        rows.AddRange([todos, chat, games]);
        void Page(Menu parent, string resource, string title, string path, string[] actions)
        {
            var menu = new Menu { Code = resource, Name = title, Path = path, Kind = "menu", ParentId = parent.Id, PermissionCode = resource + ":read" };
            rows.Add(menu);
            foreach (var action in actions)
                rows.Add(new Menu { Code = resource + ":" + action, Name = Labels[action], Kind = "button", ParentId = menu.Id, PermissionCode = resource + ":" + action });
        }
        Page(todos, "todos-tasks", "我的待办", "/personal/todos/tasks", ["create", "update", "delete", "complete", "reopen", "archive", "reminders"]);
        Page(todos, "todos-lists", "待办清单", "/personal/todos/lists", ["create", "update", "delete"]);
        Page(todos, "todos-history", "完成记录", "/personal/todos/history", []);
        Page(chat, "chat-messages", "我的消息", "/personal/chat/messages", ["send", "read-state", "preferences"]);
        Page(chat, "chat-contacts", "联系人", "/personal/chat/contacts", ["apply", "handle", "remove", "block"]);
        Page(games, "games-lobby", "游戏大厅", "/games/lobby", []);
        Page(games, "games-twenty-forty-eight", "2048", "/games/twenty-forty-eight", ["play"]);
        Page(games, "games-gomoku", "五子棋", "/games/gomoku", ["play"]);
        Page(games, "games-records", "我的记录", "/games/records", ["delete"]);
        foreach (var row in rows.Where(x => x.Code == "games" || x.Code.StartsWith("games-") || x.Code.StartsWith("todos-") || x.Code.StartsWith("chat-"))) row.OrganizationId = organization;
    }
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["create"] = "新增", ["update"] = "编辑", ["delete"] = "删除", ["complete"] = "完成", ["reopen"] = "重新打开", ["archive"] = "归档与取消归档", ["reminders"] = "查看与已读提醒",
        ["send"] = "发送消息", ["read-state"] = "标记已读", ["preferences"] = "置顶与隐藏", ["apply"] = "申请联系人", ["handle"] = "处理申请", ["remove"] = "移除联系人", ["block"] = "屏蔽与取消屏蔽", ["play"] = "开始与提交对局"
    };
}
