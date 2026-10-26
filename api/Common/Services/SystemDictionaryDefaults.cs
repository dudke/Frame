using API.Domains.Configuration.Entities;
using API.Domains.OrganizationManagement.Entities;
using SqlSugar;
using API.Infrastructure;
using System.Reflection;
namespace API.Common.Services;
/// <summary>
/// 非共享空间系统选项统一随代码初始化 协议值不由用户新增删除
/// </summary>
public static class SystemDictionaryDefaults
{
    /// <summary>
    /// 补齐公共及模块系统字典 恢复被误删的代码内置条目并保留名称修改
    /// </summary>
    /// <param name="db">当前组织连接</param>
    /// <param name="organizationId">组织</param>
    /// <returns>初始化任务</returns>
    public static async Task SeedAsync(SqlSugarClient db, long organizationId)
    {
        var definitions = new List<(string Code, string Name, string Category, (string Code, string Name)[] Items)> {
            ("sys_audit_module", "审计业务模块", "日志审计", [("config","系统配置"),("dictionary","字典"),("mail","邮件维护"),("redis","Redis维护"),("scheduled-jobs","定时任务维护")]),
            ("sys_audit_action", "审计操作", "日志审计", [("config:save","维护系统配置"),("dictionary:save","维护字典"),("dictionary:delete","删除字典"),("mail:configure","配置邮件"),("redis:configure","配置Redis"),("scheduled-jobs:create","新增定时任务"),("scheduled-jobs:update","修改定时任务"),("scheduled-jobs:trigger","立即执行"),("scheduled-jobs:delete","删除定时任务")]),
            ("sys_log_module", "接口业务模块", "日志审计", [("Auth","登录认证"),("Sessions","登录会话管理"),("Users","用户维护"),("Roles","角色维护"),("Menus","菜单维护"),("Organizations","组织维护"),("Positions","岗位维护"),("Departments","部门维护"),("OrganizationMembers","组织成员维护"),("ServiceFiles","服务文件维护"),("CodeGenerator","代码生成"),("Files","文件存储"),("Notifications","站内通知"),("InfrastructureMessaging","邮件与Webhook"),("SystemInfrastructure","系统配置与字典"),("ScheduledJobs","定时任务维护"),("OperationLogs","操作审计"),("LoginLogs","上线记录"),("MailAdmin","邮件维护"),("RedisAdmin","Redis维护"),("JobAdmin","定时任务维护"),("Dashboard","工作台")]),
            ("sys_log_action", "接口操作", "日志审计", [("Review","审核组织申请"),("Apply","提交组织申请"),("PhoneCode","发送验证码"),("Credentials","设置账号密码"),("SwitchOrganization","切换组织"),("Create","新增"),("CreateAsync","新增"),("Update","修改"),("UpdateAsync","修改"),("Delete","删除"),("DeleteAsync","删除"),("Import","导入"),("ImportAsync","导入"),("Export","导出"),("ExportAsync","导出"),("Login","登录"),("LoginAsync","登录"),("Logout","退出登录"),("LogoutAsync","退出登录"),("Refresh","延长登录有效期"),("RefreshAsync","延长登录有效期"),("ResetPassword","重置密码"),("ResetPasswordAsync","重置密码"),("ChangePassword","修改密码"),("ChangePasswordAsync","修改密码"),("AssignRoles","分配角色"),("AssignRolesAsync","分配角色"),("AssignMenus","分配菜单"),("AssignMenusAsync","分配菜单"),("SaveConfig","保存配置"),("SaveDictionary","保存字典"),("DeleteDictionary","删除字典"),("Next","生成流水号"),("Send","发送"),("Read","标记已读"),("Email","发送邮件"),("Webhook","发送Webhook"),("Upload","上传文件"),("Generate","生成代码"),("GenerateAsync","生成代码"),("Preview","预览代码"),("PreviewAsync","预览代码"),("Save","保存"),("SaveDraft","保存草稿"),("SendDraft","发送邮件"),("Test","测试连接"),("Write","写入测试"),("Trigger","立即执行"),("Pause","停用任务"),("Page","分页查询"),("PageAsync","分页查询"),("Get","查询详情"),("GetAsync","查询详情"),("Fields","查询字段"),("List","查询列表"),("Tree","查询层级"),("TreeAsync","查询层级"),("Config","读取配置"),("Drafts","查询草稿"),("Profile","读取本人资料"),("ProfileAsync","读取本人资料"),("Register","注册"),("RegisterAsync","注册"),("SelectOrganization","选择组织"),("SelectOrganizationAsync","选择组织"),("Revoke","退出登录"),("RevokeAsync","退出登录"),("SaveConfigAsync","保存配置"),("TestAsync","测试连接"),("GenerateCode","生成代码"),("GetRoles","查询角色"),("GetRolesAsync","查询角色"),("SetRoles","分配角色"),("SetRolesAsync","分配角色"),("GetMenus","查询菜单"),("GetMenusAsync","查询菜单"),("SetMenus","分配菜单"),("SetMenusAsync","分配菜单"),("History","查询历史"),("HistoryAsync","查询历史"),("HistoryDetail","查询历史详情"),("HistoryDetailAsync","查询历史详情"),("Options","读取选项"),("OptionsAsync","读取选项"),("Me","读取本人资料"),("MeAsync","读取本人资料"),("Template","下载模板"),("TemplateAsync","下载模板"),("Download","下载文件"),("Configs","查询系统配置"),("Dictionary","查询字典"),("Organizations","查询可用组织"),("OrganizationsAsync","查询可用组织"),("ManagedOrganizations","查询维护组织"),("ManagedOrganizationsAsync","查询维护组织"),("RegistrationSettings","读取注册设置"),("Settings","读取设置"),("Overview","查询工作台"),("OverviewAsync","查询工作台"),("Roles","查询角色"),("RolesAsync","查询角色"),("Status","查询状态"),("StatusAsync","查询状态"),("System","查询系统状态"),("SystemAsync","查询系统状态"),("Message","查询邮件详情"),("Logs","查询任务日志"),("ReadValue","读取测试值"),("WriteValue","写入测试值")]),
            ("sys_log_status", "请求状态", "日志审计", [("200","成功"),("201","创建成功"),("202","已接受"),("204","成功（无正文）"),("400","参数错误"),("401","尚未登录或登录已过期"),("403","无权限"),("404","不存在"),("405","不支持该操作"),("409","数据冲突"),("413","文件过大"),("429","请求过于频繁"),("500","服务器异常"),("502","网关异常"),("503","服务不可用"),("504","网关超时")]),
            ("sys_gender", "性别", "系统管理", [("male","男"),("female","女")]),
            ("sys_menu_kind", "菜单类型", "系统管理", [("directory","目录"),("menu","菜单"),("button","按钮")]),
            ("sys_http_method", "请求方法", "日志审计", [("GET","GET"),("POST","POST"),("PUT","PUT"),("PATCH","PATCH"),("DELETE","DELETE"),("HEAD","HEAD"),("OPTIONS","OPTIONS")]),
            ("sys_login_record_type", "上线记录状态", "日志审计", [("登录","登录"),("当前在线","当前在线"),("断开连接","断开连接")]),
            ("personal_accounting_kind", "记账收支类型", "个人空间", [("expense","支出"),("income","收入"),("transfer","转账")]),
            ("personal_template_kind", "记账模板收支类型", "个人空间", [("expense","支出"),("income","收入")]),
            ("personal_quote_direction", "汇率报价方向", "个人空间", [("foreign-to-cny","1 外币 = 多少人民币"),("cny-to-foreign","1 人民币 = 多少外币")]),
            ("personal_currency", "常用币种", "个人空间", [("CNY","人民币"),("USD","美元"),("VND","越南盾")]),
            ("generator_status", "代码生成状态", "平台管理", [("running","进行中"),("success","成功"),("failed","失败")]),
            ("generator_action", "代码生成操作", "平台管理", [("preview","预览"),("generate","生成代码")]),
            ("personal_note_operation", "便签历史操作", "个人空间", [("create","新增"),("update","修改"),("delete","删除"),("move","移动"),("import","导入"),("baseline","原有版本")]),
            ("organization_application_status", "组织申请状态", "平台管理", [("pending","待审核"),("processing","创建中"),("approved","已通过"),("rejected","已驳回"),("failed","创建失败")]),
            ("sms_dispatch_status", "短信发送状态", "平台管理", [("pending","待发送"),("simulated","模拟发送"),("sent","已发送")]),
            ("notification_category", "通知类别", "公共", [("system","系统消息"),("business","业务提醒"),("todo","待办提醒")]),
            ("note_label", "便签标签", "个人空间", []),

        };
        // 注册实际控制器对应的模块 生成模块也随程序集自动补齐
        var menus = DatabaseSeeder.CreateMenus(organizationId);
        var modules = definitions.FindIndex(x => x.Code == "sys_log_module");
        var moduleDefinition = definitions[modules];
        var moduleItems = moduleDefinition.Items.ToDictionary(x => x.Code, x => x.Name);
        foreach (var controller in typeof(SystemDictionaryDefaults).Assembly.GetTypes().Where(x => x.IsClass && !x.IsAbstract && !x.ContainsGenericParameters && x.Name.EndsWith("Controller", StringComparison.Ordinal)))
        {
            var code = controller.Name[..^10];
            var resource = controller.GetCustomAttribute<ResourcePermissionAttribute>()?.Resource;
            if (resource is null) resource = controller.GetMethods().SelectMany(x => x.GetCustomAttributes<PermissionAttribute>()).FirstOrDefault()?.Code.Split(':')[0];
            moduleItems.TryAdd(code, menus.FirstOrDefault(x => x.Code == resource)?.Name ?? code);
        }
        definitions[modules] = (moduleDefinition.Code, moduleDefinition.Name, moduleDefinition.Category, moduleItems.Select(x => (x.Key, x.Value)).ToArray());
        definitions.Add(("sys_data_scope", "数据范围", "系统管理", Enum.GetValues<DataScope>().Select(value => (Convert.ToInt64(value).ToString(), typeof(DataScope).GetField(value.ToString())?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Cast<System.ComponentModel.DescriptionAttribute>().FirstOrDefault()?.Description ?? value.ToString())).ToArray()));
        definitions.Add(("sys_http_status_code", "HTTP状态码", "日志审计", Enum.GetValues<System.Net.HttpStatusCode>().Distinct().Select(value => (Convert.ToInt64(value).ToString(), value.ToString())).ToArray()));
        var existingTypes = await db.Queryable<DictionaryType>().Where(x => x.OrganizationId == organizationId).ToListAsync();
        var existingItems = await db.Queryable<DictionaryItem>().Where(x => x.OrganizationId == organizationId).ToListAsync();
        var typeCodes = existingTypes.Select(x => x.Code).ToHashSet();
        var itemKeys = existingItems.Select(x => (x.Type, x.Code)).ToHashSet();
        var newTypes = new List<DictionaryType>(); var newItems = new List<DictionaryItem>();
        foreach (var definition in definitions)
        {
            if (!typeCodes.Contains(definition.Code)) newTypes.Add(new DictionaryType { Code = definition.Code, Name = definition.Name, Category = definition.Category, IsSystem = true, OrganizationId = organizationId });
            var sort = 0;
            foreach (var item in definition.Items)
            {
                sort += 10;
                if (!itemKeys.Contains((definition.Code, item.Code))) newItems.Add(new DictionaryItem { Type = definition.Code, Code = item.Code, Name = item.Name, IsSystem = true, Sort = sort, OrganizationId = organizationId });
            }
        }
        if (newTypes.Count > 0) await db.Insertable(newTypes).ExecuteCommandAsync();
        if (newItems.Count > 0) await db.Insertable(newItems).ExecuteCommandAsync();
        var requiredTypes = definitions.Select(x => x.Code).ToHashSet();
        var requiredItems = definitions.SelectMany(x => x.Items.Select(item => (x.Code, item.Code))).ToHashSet();
        var typeIds = existingTypes.Where(x => requiredTypes.Contains(x.Code) && (!x.IsSystem || x.IsDeleted)).Select(x => x.Id).ToArray();
        var itemIds = existingItems.Where(x => requiredItems.Contains((x.Type, x.Code)) && (!x.IsSystem || x.IsDeleted)).Select(x => x.Id).ToArray();
        if (typeIds.Length > 0) await db.Updateable<DictionaryType>().SetColumns(x => new DictionaryType { IsSystem = true, IsDeleted = false }).Where(x => typeIds.Contains(x.Id)).ExecuteCommandAsync();
        if (itemIds.Length > 0) await db.Updateable<DictionaryItem>().SetColumns(x => new DictionaryItem { IsSystem = true, IsDeleted = false }).Where(x => itemIds.Contains(x.Id)).ExecuteCommandAsync();
    }
}
