# Frame 后端

.NET 10 + PostgreSQL + SqlSugar，采用 Controller → Service → Repository。前端使用见 [web/README](../web/README.md)，开发规范见 [根 README](../README.md)。

## 启动与配置

在 `api` 目录执行：

```powershell
dotnet restore API.csproj
dotnet run --project API.csproj
```

默认监听 `http://localhost:6661`，Swagger 由 `Swagger:Enabled` 控制。本地首次初始化账号为 `admin / admin`，对外部署必须更改。

| 配置 | 用途 |
| --- | --- |
| `appsettings.json` | 数据库、JWT、初始化、基础设施与运行限制 |
| `ConnectionStrings:Default` | 主库连接；组织库名称为 `Frame-组织编码` |
| `Security:UseLocalSecrets` | 本地生成 JWT 密钥，仅允许回环监听 |
| `Jwt`、`Cors:AllowedOrigins` | 令牌配置与允许的前端来源 |
| `Database`、`Bootstrap` | 建库、结构同步、初始组织及管理员 |
| `Framework`、`Snowflake:WorkId` | 分页等运行限制；同时运行的实例使用不同 WorkId |
| `Infrastructure` | 全局 Redis、文件目录、Webhook、SignalR、调度器 |
| `Serilog:WriteTo` | 普通及 Warning 以上文件日志；`Args.fileSizeLimitMB` 默认 10 MB |

配置统一写在 `appsettings.json`，不再按环境拆分文件。环境变量仍可覆盖，双下划线替换冒号，如 `ConnectionStrings__Default`、`Jwt__SigningKey`。对外部署请在同一配置文件中关闭不需要的注册、Bootstrap、启动迁移、代码生成及 Swagger，并将 UseLocalSecrets 设为 false。必须设置数据库连接和至少 32 字节的 JWT 密钥，配置可信来源及代理。

结构同步命令为 `dotnet run --project API.csproj -- --migrate`，执行前备份主库和组织库。该命令同时执行受 Bootstrap 开关控制的初始化；全新部署需配置强密码并临时开启 Bootstrap。持久保留 `.secrets/data-protection`、文件目录及日志目录。

## 身份、组织与权限

主库保存共享账号、组织成员、组织、会话、刷新令牌、登录及异常日志；组织库保存部门、岗位、角色、业务数据和组织配置。实体统一雪花主键、JSON 字符串 ID、软删除，不建外键。组织只允许停用，不提供删除。

登录页初始化时一次加载启用且就绪的组织，仅公开标识、名称和编码，默认组织排在首位。账号、密码和组织一次提交登录，组织列表不校验密码。身份先读取主库账号表的管理员标记，管理员跳过成员查询，普通账号校验成员资格。登录组织固定；管理请求通过 `X-Organization-Id` 指定有管理资格的目标组织，权限按目标组织重新校验。平台管理员在配置的默认组织授予，共享账号维护由平台管理员负责。

角色分配菜单及按钮的 `PermissionCode`，前端控制显示，后端负责最终授权。数据范围为本组织全部、本部门、本部门及下级、仅本人；同资源有效角色取并集，无有效部门退回仅本人。部门不可形成循环，有下级或有效成员时受删除及停用限制。跨库操作不是分布式事务。

| 接口 | 用法 |
| --- | --- |
| `GET /api/auth/registration-settings` | 注册开关与限制 |
| `POST /api/auth/register` | 账号、密码、组织名称及编码；创建组织和独立库 |
| `GET /api/auth/organizations` | 登录页初始化加载启用组织的标识、名称和编码 |
| `POST /api/auth/login` | 加上 `organizationId`；返回访问与刷新令牌 |
| `POST /api/auth/refresh` | `refreshToken`；同时替换两枚令牌，旧令牌重放撤销会话 |
| `GET /api/auth/me`、`GET /api/auth/settings` | 当前身份权限、运行限制 |
| `POST /api/auth/logout` | 撤销当前会话 |
| `PUT /api/auth/password` | `currentPassword`、`password`；改密并撤销全部会话 |

受保护接口携带 `Authorization: Bearer <accessToken>`。密码使用 Identity PBKDF2 加盐摘要。

## 通用接口与开发

响应统一为 `code/message/data/traceId`，分页为 `items/total/page/pageSize`，时间使用 UTC。资源接口按权限提供：

- `/api/{resource}`：GET 分页、POST 新增；`/{id}`：GET 详情、PUT 修改、DELETE 软删除。日志等只读资源不提供写入。
- `filters`：JSON 数组，包含 `field/operator/values`，条件之间为 AND。文本支持 contains、eq、notContains、in；日期范围左闭右开，数值及布尔支持 eq，空值使用 isNull。列表与导出共用条件。
- `/export`、`/import-template`、`/import-preview`、`/import`：Excel 导出、模板、预览及导入。按编码更新或新增，无编码表仅新增；导入整批回滚，不导入 ID。
- `/api/dorp/{resource}?keyword=...`：搜索编码名称；`?code=...` 精确回显。表单显示名称、绑定编码，需来源资源 read 或 dorp 权限。
- `/api/users/{id}/roles`、`/api/roles/{id}/menus`：GET 读取、PUT 整体替换授权；`/options` 获取选项。`PUT /api/users/{id}/password` 重置密码。

业务文件按模块放在 `Controllers`、`Services`、`Repositories`、`Models`。Autofac 自动注册对应命名空间下的公开 Service、Repository 和 `IValidator<T>`，特殊基础设施显式注册。构造函数注入依赖即可；同库事务使用 `DatabaseUnitOfWork.ExecuteAsync`，同一作用域数据库操作顺序 await。

代码生成仅供平台管理员使用，需启用 `CodeGeneration`。支持单表、主子表、预览、可选菜单、历史快照及字段默认值和索引。生成后需重新加载后端源码；不覆盖已有文件或修改已有表。业务表按组织隔离，共享配置表存主库并采用全局唯一编码。

## 基础设施与使用

| 能力 | 实现及入口 |
| --- | --- |
| 缓存 | `IAppCache` JSON 缓存，SetAsync/GetAsync/RemoveAsync；优先组织 Redis 配置，其次全局 Redis 或内存，键按组织隔离 |
| 分布式锁 | `IDistributedLock.TryAcquireAsync`；Redis SET NX + TTL + 所有者校验释放，未启用 Redis 时用 PostgreSQL 会话锁；通过 await using 释放 |
| 文件 | `IFileStorage` + Local；`POST /api/files` 上传 file，GET/DELETE 用 key；私有组织目录，按实际流长度限制大小 |
| 邮件 | MailKit/MimeKit；`IEmailSender` 或 `/api/mail`，配置、草稿及发送历史保存组织库 |
| 通知 | `/api/notifications` POST 发送、GET 查询本人通知、`/{id}/read` PUT 已读；`before` 按最后 ID 翻页 |
| SignalR | `/hubs/notifications`，监听 notification；按组织及用户分组，重连后查询数据库补齐通知，可启用 Redis 背板 |
| EventBus | 注入 `IEventBus`，PublishAsync 发布；显式注册 `IEventHandler<T>`，进程内顺序执行 |
| Webhook | `IWebhookSender.SendAsync` 或 `/api/messages/webhooks/{endpoint}`；服务器配置命名 HTTPS 目标及至少 32 字符密钥 |
| 定时任务 | Quartz.NET，`/api/job-maintenance` 管理数据库任务；`/api/scheduled-jobs` 管理配置文件静态任务 |
| 日志 | `/api/audit-logs`、`/api/login-logs`、`/api/operation-logs`、`/api/exception-logs`；业务审计、登录、HTTP 操作及异常索引，堆栈写 Serilog |
| 系统配置 | 配置与功能 → 系统配置；`/api/system/configs` GET、`/{code}` GET/PUT/DELETE；字符串值，可存 JSON；业务调用 ConfigAsync |
| 字典 | 配置与功能 → 业务字典；`/api/system/dictionary-types` 查询类型，`/api/system/dictionaries/{type}` GET、`/{code}` PUT/DELETE；支持排序、启停、软删除，业务调用 DictionaryAsync |

系统配置的常用设置已接入侧栏名称、浏览器标题和工作台欢迎语，使用 `ui:system-name`、`ui:welcome-message`；`GET /api/system/appearance` 只对已登录用户返回这两个非敏感界面参数。任意自定义参数仍需对应业务模块读取后才生效。配置可填写用途说明，内置界面参数禁止删除。

字典类型元数据使用 `/api/system/dictionary-definitions` GET、`/{code}` PUT/DELETE；类型为空时也可创建，删除有条目的类型会拒绝。`GET /api/system/dictionary-options/{type}` 对已登录用户返回当前组织启用类型中的启用条目。通知发送的 `category` 使用内置 `notification_category` 字典，服务端拒绝停用或不存在的类别。类别编码与发送时的中文名称一同持久化，字典修改不破坏历史通知可读性。`PUT /api/notifications/read-all` 更新本人当前组织全部未读记录，包括未加载的分页。基础数据和旧字典类型在正常结构同步与组织初始化时幂等补齐，既有值不覆盖。
| 流水号 | `/api/system/sequences/{code}/next` POST 或 NextAsync；PostgreSQL 原子递增，按组织编码隔离，从 1 开始，允许断号 |

配置、字典、流水号使用 `SystemInfrastructureService`。未实现 MinIO/S3、Hangfire、消息队列或 Outbox。

### 邮件、Redis 与任务

这些页面在一级菜单「配置与功能」，运行日志在「日志审计」。普通角色需分配对应 read/configure/write/send/test 或任务 update/trigger/delete 权限。

| 功能 | 操作与数据 |
| --- | --- |
| 邮件 | 保存 SMTP 配置后测试连接；草稿选择附件，保存或发送；发送历史记录每次结果和耗时。表：`sys_mail_account`、`sys_mail_message`、`log_mail_delivery` |
| Redis | 配置页签保存地址、端口、数据库、认证及 SSL；连接测试页签测试 PING 和键读写。表：`sys_redis_connection` |
| 任务 | 新建编码、名称、可重复任务组、Cron、时区和 JSON 参数；可立即执行并查看日志。表：`sys_scheduled_job`、`log_scheduled_job_run` |

邮件接口：`/api/mail/config` GET/PUT、`/test` POST、`/drafts` GET/POST、`/drafts/{id}/send` POST、`/history` GET。附件通过页面文件选择上传。密码留空保留原值，凭据使用 Data Protection 加密。

Redis 接口：`/api/redis/config` GET/PUT、`/test` POST、`/values` POST 写入及 GET 读取。组织配置只影响组织缓存；分布式锁和 SignalR 背板仍使用全局 `Infrastructure:Redis`。启用 Redis 后故障报错，不静默降级。

任务接口：`/api/job-maintenance` GET 查询、POST 保存，修改通过 id 参数指定；`/{id}/trigger` POST 执行，`/{id}` DELETE 删除，`/logs` GET 日志。Cron 为六或七段，如 `0 */5 * * * ?` 每五分钟执行；默认时区 `+8`。处理器支持心跳 `{}`、邮件 `{"to":"a@example.com","subject":"提醒","body":"正文","html":false}`、Webhook `{"endpoint":"order","payload":{}}`。

## 发布边界

- Quartz 使用 RAMJobStore，从数据库每 30 秒同步定义，错过触发跳过；同任务不重入，多实例仅一个实例启用 Scheduler。
- Redis 锁没有自动续租；PostgreSQL 锁随连接释放。各实例必须使用相同锁提供者及键前缀，关键一致性依赖事务、约束与幂等。
- SMTP 同步发送，无自动重试或送达回执；SMTP 成功但记录落库失败时需人工核查。Webhook 无自动重试及持久化投递记录。
- Webhook 使用 X-Webhook-Timestamp 与 X-Webhook-Signature；HMAC-SHA256 签名内容为时间戳、点号及原始正文，接收方验证时效并去重。
- SignalR 不保证离线投递，EventBus 不跨进程且异常向发布者传播。Local 多实例需共享文件目录及加密密钥环。
- 结构同步只补齐相关结构；已有普通角色需手动授权，旧账号成员关系不自动迁移。发布检查见 [第一版发布检查](../第一版发布检查.md)，配置图见 [后端配置说明](../后端配置说明.png)。

## 目录与清理

| 项目 | 用途与处理 |
| --- | --- |
| `Tools/Common` | 通用响应 查询和校验契约 |
| `Controllers`、`Services`、`Repositories` | 接口 业务与数据访问三层 保留并维持分层 |
| `Models/Dtos`、`Models/Entities` | 统一归入模型目录 分别存放接口数据与数据库实体 |
| `Tools/Infrastructure` | 数据库 认证 日志 缓存及外部服务适配 |
| `Tools/GeneratedDefinitions` | 代码生成定义及重复生成检查 |
| `.secrets` | JWT 密钥及邮件 Redis 凭据加密密钥 必须持久保留 |
| `.vs` | Visual Studio 缓存 关闭 IDE 后可删除 会自动重建 |
| `bin`、`obj` | 编译产物及中间文件 停止服务和构建进程后可删除 会重新生成 |
| `logs` | 运行和异常日志 按保留要求清理 无需合并到源码目录 |
| `Properties/launchSettings.json` | IDE 启动入口 不包含业务配置 命令行运行可不使用 |
| `API.csproj` | 框架 依赖及编译配置 必须保留 |
| `API.slnx` | IDE 解决方案入口 不参与业务运行 保留便于打开项目 |
| `API.http` | 手动接口请求示例 不参与运行 保留便于联调 |
| `Program.cs`、`appsettings.json` | 程序入口及统一运行配置 必须保留 |

当前未发现上述源码目录可直接合并删除的重复职责。缓存和日志不属于源码 已通过根目录忽略规则排除 不需要为了缩短目录列表合并业务分层。

模型集中在 Models 基础设施与生成定义归入 Tools 文件命名空间保持原有约定 代码生成路径使用新目录

Redis 维护包含配置 连接测试和连接历史三个页签 手动连接测试记录保存在组织库 log_redis_connection 包含测试时间 操作人 目标 结果及耗时 历史支持统一字段查询和分页 接口 GET /api/redis/history 使用 redis:test 权限 新表需通过现有结构同步流程创建

## 实体模块

Entities 按数据表建模 Controller 按接口职责划分 不要求一对一关联 多个接口可共用实体 一个接口也可组合多个实体

| Models/Entities 子目录 | 内容 |
| --- | --- |
| Common | 公共实体基类 |
| Authentication | 登录会话 刷新令牌 |
| SystemManagement | 用户 角色 菜单 授权关系 配置 字典 流水号 通知 |
| PlatformManagement | 组织与代码生成历史 |
| Organization | 部门 岗位 组织成员 数据范围枚举 |
| Mail Redis Scheduling | 邮件 Redis 配置 定时任务定义 |
| Logs | 登录 操作 审计 异常 邮件发送 任务运行 Redis 连接记录 |
| Dashboard | 工作台接口访问日统计 |
| Generated | 代码生成的业务实体 |

每个实体独立文件 通过模块目录区分归属 命名空间及数据库表名保持不变 本次目录整理不需要数据库迁移 先前新增 Redis 日志表仍需结构同步

## DTO 模块

Models/Dtos 与实体采用相同的模块目录规则 每个类型独立文件

| 子目录 | 内容 |
| --- | --- |
| Authentication | 登录 注册 刷新令牌 当前身份 修改密码 |
| SystemManagement | 用户 角色 菜单 |
| PlatformManagement | 组织 |
| Organization | 部门 岗位 组织成员 |
| Common | 公共基类 标识集合 导入预览及列映射 |
| Generated | 代码生成的业务 DTO |

实体描述持久化数据 DTO 描述接口输入输出 二者各自按职责归类 不强制一一对应


## 在线资源与实时参数

- 语言资源维护保存到组织库 `sys_language_resource` 按稳定键与语言唯一 前后端共用 仅授权的目标组织生效
- 内置默认文案按模块保存在 `Tools/Resources/Localization` 停用或删除覆盖后回退默认值 未登录及非 HTTP 调用使用内置资源
- 语言覆盖保留源文案中的数字占位符 参数值不翻译 新前端代码可用语义化文案键 既有前端词典也可在页面维护
- 系统配置的实时参数使用 `sys_config` 的 `runtime:framework:` 白名单编码 数据库配置覆盖 appsettings 默认值 版本更新与参数保存及业务审计同事务提交
- 参数作用于当前目标组织的新请求 支持分页 导入导出 上传与解压 查询 树节点 导入等待及趋势天数 多项关联约束需一起保存 上传不能超过服务启动硬上限
- 账号安全策略位于主库 `sys_security_policy` 所有组织共享 仅平台管理员可维护 没有保存策略时回退 appsettings 密码强度用于新建 改密与重置 已有密码与锁定到期时间不重置
- 数据库连接 JWT 密钥 雪花节点 代理 限流器及其他启动配置继续留在 appsettings 不从维护接口暴露
- 新实体由现有结构同步流程创建 主库同步安全策略 各组织库同步语言资源 现有菜单补齐流程注册语言维护及策略动作权限 普通角色需显式授权
- 后端每次请求检查持久化版本并复用实例内快照 浏览器在后续请求观察到版本变化时刷新界面参数和翻译 不自动重置当前页面查询


### 中文调用 会话与参数回退

业务代码直接使用中文模板 例如 `throw new BusinessException("请选择有效的所属组织")` 或 `new BusinessException("密码长度必须为 {0} 至 {1} 字符", HttpStatusCode.BadRequest, min, max)` 内置词典及组织源文案映射到对应翻译 响应仍保留稳定消息键 中文源文案变更时需同步维护词典

共享账号的 AllowMultipleSessions 默认 false 新登录在主库账号锁内撤销所有旧会话和刷新令牌 再创建新会话 仅平台管理员可在用户维护中开启多处登录 关闭时撤销全部已有会话

退出接口使用本机刷新凭据精确撤销 即使访问令牌过期也可退出 本机先清除状态并跳转 不等待网络响应 撤销失败会提示 已撤销会话通过推送或后续请求识别 会话页排除到期记录 软删除历史保留

appsettings 的默认参数保留 数据库仅存组织覆盖 普通配置接口禁止维护或删除 runtime 前缀 恢复默认值只软删除白名单覆盖 并同事务更新版本与审计 如果旧覆盖与新默认值不兼容 请求回退整组默认参数 并在维护页面显示修复提示

新增用户字段需要按现有结构同步流程更新主库 本次未自动执行结构同步
