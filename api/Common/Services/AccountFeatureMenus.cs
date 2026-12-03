using API.Domains.SystemManagement.Entities;
namespace API.Common.Services;

/// <summary>账号功能菜单定义，功能与按钮统一由普通角色分配，不在登录时补权</summary>
public static class AccountFeatureMenus
{
    /// <summary>账号功能入口由创建菜单和后续同步共用，避免被改写到 /system。</summary>
    public static string? PagePath(string code) => code switch
    {
        "news-github" => "/personal/news/github",
        "news-chatgpt" => "/personal/news/chatgpt",
        "todos-tasks" => "/personal/todos/tasks",
        "todos-lists" => "/personal/todos/lists",
        "todos-history" => "/personal/todos/history",
        "chat-messages" => "/personal/chat/messages",
        "chat-contacts" => "/personal/chat/contacts",
        "games-lobby" => "/games/lobby",
        "games-twenty-forty-eight" => "/games/twenty-forty-eight",
        "games-gomoku" => "/games/gomoku",
        "games-records" => "/games/records",
        _ => null
    };
    /// <summary>个人功能编码分类，只用于选择账号数据边界，授权仍使用普通角色菜单。</summary>
    public static bool IsPermission(string code)=>code.StartsWith("notes:",StringComparison.Ordinal)||code.StartsWith("notebooks:",StringComparison.Ordinal)
        ||code.StartsWith("note-history:",StringComparison.Ordinal)||code.StartsWith("accounting:",StringComparison.Ordinal)||code.StartsWith("accounting-",StringComparison.Ordinal)
        ||code.StartsWith("couple:",StringComparison.Ordinal)||code.StartsWith("couple-",StringComparison.Ordinal)||code.StartsWith("todos-",StringComparison.Ordinal)
        ||code.StartsWith("news-",StringComparison.Ordinal)||code.StartsWith("chat-",StringComparison.Ordinal)||code.StartsWith("games-",StringComparison.Ordinal);
    /// <summary>个人功能菜单：添加记录。</summary>
    /// <param name="rows">数据记录列表。</param>
    /// <param name="organization">组织标识。</param>
    public static void Add(List<Menu> rows, long organization)
    {
        var personal = rows.Single(x => x.Code == "personal");
        var todos = new Menu { Code = "todos-group", Name = "个人待办", Kind = "directory", ParentId = personal.Id };
        var chat = new Menu { Code = "chat-group", Name = "在线聊天", Kind = "directory", ParentId = personal.Id };
        var news = new Menu { Code = "news-group", Name = "热点咨询", Kind = "directory", ParentId = personal.Id };
        var games = new Menu { Code = "games", Name = "小游戏", Kind = "directory" };
        rows.AddRange([todos, chat, news, games]);
        void Page(Menu parent, string resource, string title, string[] actions)
        {
            var path = PagePath(resource) ?? throw new InvalidOperationException("Missing account page: " + resource);
            var menu = new Menu { Code = resource, Name = title, Path = path, Component = DatabaseSeeder.PageComponent(path), Kind = "menu", ParentId = parent.Id, PermissionCode = resource + ":read" };
            rows.Add(menu);
            foreach (var action in actions)
                rows.Add(new Menu { Code = resource + ":" + action, Name = Labels[action], Kind = "button", ParentId = menu.Id, PermissionCode = resource + ":" + action });
        }
        Page(news, "news-github", "GitHub", []);
        Page(news, "news-chatgpt", "ChatGPT", []);
        Page(todos, "todos-tasks", "我的待办", ["create", "update", "delete", "complete", "reopen", "archive", "reminders"]);
        Page(todos, "todos-lists", "待办清单", ["create", "update", "delete", "share"]);
        Page(todos, "todos-history", "完成记录", []);
        Page(chat, "chat-messages", "我的消息", ["send", "read-state", "preferences"]);
        Page(chat, "chat-contacts", "联系人", ["apply", "handle", "remark", "remove", "block"]);
        Page(games, "games-lobby", "游戏大厅", []);
        Page(games, "games-twenty-forty-eight", "2048", ["play"]);
        Page(games, "games-gomoku", "五子棋", ["play"]);
        Page(games, "games-records", "游戏记录", ["delete", "view-others"]);
        foreach (var row in rows.Where(x => x.Code == "games" || x.Code.StartsWith("games-") || x.Code.StartsWith("todos-") || x.Code.StartsWith("chat-") || x.Code.StartsWith("news-"))) row.OrganizationId = organization;
    }
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["create"] = "新增", ["update"] = "编辑", ["delete"] = "删除", ["complete"] = "完成", ["reopen"] = "重新打开", ["archive"] = "归档与取消归档", ["reminders"] = "查看与已读提醒",
        ["share"] = "管理共享清单", ["send"] = "发送消息", ["read-state"] = "标记已读", ["preferences"] = "置顶与隐藏", ["apply"] = "申请联系人", ["handle"] = "处理申请", ["remark"] = "设置联系人备注", ["remove"] = "移除联系人", ["block"] = "屏蔽与取消屏蔽", ["play"] = "开始与提交对局", ["view-others"] = "查看他人"
    };
}
