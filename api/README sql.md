# API 配置与数据库

代码路径相对于 `api`。接口见 [readme登录.md](readme登录.md)。

## 启动

在项目根目录执行：

```powershell
dotnet run --project api/API/API.csproj
```

Swagger：`http://localhost:6661/swagger`，开发环境启动成功后自动打开。关闭网页不停止后端；关闭启动终端或按 `Ctrl+C` 停止。
Visual Studio 使用 API 配置；需要独立黑色控制台时按 `Ctrl+F5`。端口只配置在 `appsettings.json`，`Properties/launchSettings.json` 设置开发环境并禁用 IDE 自行打开浏览器。
健康检查：`GET /health/live` 检查进程，`GET /health/ready` 检查数据库；可用返回 200，不可用返回 503，仅公开状态。
首次启动自动创建主库 Frame 和默认组织库 Frame-demo，连接账号需要 CREATEDB 权限。本机 postgres 默认账号可用。已有旧版单库开发数据需要先由你删除旧主库再启动，本次不做兼容迁移；代码不会自动清理旧数据库。

只同步表结构和初始化数据，在 `api/API` 执行：

```powershell
dotnet run --migrate
```

成功退出码 `0`，失败 `1`，命令直接显示结果。

## 配置

文件：`API/appsettings.json`。开发环境覆盖：`API/appsettings.Development.json`。

| 配置 | 当前值 / 作用 |
| --- | --- |
| `Urls` | `http://localhost:6661` 监听地址 |
| `Swagger:OpenOnStartup` | `true`：开发环境服务就绪后打开默认浏览器；设为 `false` 仅关闭自动打开 |
| `ConnectionStrings:Default` | PostgreSQL `localhost:5432`，数据库 `Frame`，账号 `postgres` |
| `Database:MigrateOnStartup` | `true`：启动同步主库及所有已就绪组织库，初始化首个管理员 |
| `Database:RegistrationEnabled` | `true`：登录页允许注册新组织及普通账号 |
| `Database:MaintenanceDatabase` | `postgres`，创建数据库使用的维护库 |
| `Database:ProvisionTimeoutSeconds` | `120`，建库命令及流程超时检查；前端另预留响应等待时间 |
| `Database:MaxPoolSize` | `20`，每个数据库连接池上限 |
| `Framework` | 分页、导入导出、文件、查询、树节点、密码及锁定限制，集中绑定 Common/Contracts.cs |
| `Snowflake:WorkId` | `1`，范围 `0–31`；同时运行的 API 进程使用不同编号 |
| `Jwt:Issuer / Audience` | `Frame / Frame.Admin`，令牌签发方和接收方 |
| `Jwt:SigningKey` | 本机留空生成 `API/.secrets/jwt.key`；对外部署设置至少 32 字节密钥 |
| `Jwt:AccessMinutes / RefreshDays` | 访问令牌 15 分钟，会话及刷新令牌 7 天 |
| `Bootstrap:Enabled` | `true`：首次创建默认组织及管理员 |
| `Bootstrap:AdminUserName / AdminPassword` | `admin / admin`；只创建初始账号，不重置已有密码 |
| `Security:UseLocalSecrets` | `true`：自动生成 JWT 密钥，只允许回环监听；对外部署改为 `false` 并配置密钥和初始密码 |
| `Security:AuthRequestsPerMinute` | 同一客户端每分钟登录与刷新合计 30 次 |
| `Cors:AllowedOrigins` | 允许的前端来源，当前为本机 `6660` |
| `Serilog:MinimumLevel` | 默认 `Information`，开发环境 `Debug` |
| `Serilog:WriteTo` | 控制台、普通日志和 NG 日志 |
| `AllowedHosts` | `*`，允许的请求 Host |

## 日志

| 输出 | 规则 |
| --- | --- |
| `API/logs/api-日期.log` | 普通日志，按天滚动，保留最近 14 个文件 |
| `API/logs/ng-日期.log` | `Warning / Error / Fatal`，按天及约 1 MiB 分卷，保留最近 14 个文件 |

NG 参数位于 `Serilog:WriteTo` 最后一个 `File → Args`：
`fileSizeLimitBytes = 1048576`、`rollOnFileSizeLimit = true`、`restrictedToMinimumLevel = Warning`。
HTTP `4xx` 记警告，`5xx` 记错误；NG 包含业务拒绝，不全是程序故障。配置修改后重启。

## 数据库规则与代码

| 位置 | 职责 |
| --- | --- |
| `API/Infrastructure/Database.cs` | 连接、snake_case、CodeFirst 同步、数据库就绪检查 |
| `API/Entities/BaseEntity.cs` | 雪花 `long` 主键、UTC 时间、创建用户、`UpdateByUserId`、所属组织、软删除 |
| `API/Services/Common/DatabaseSeeder.cs` | 初始化基础数据，不覆盖已有账号和授权 |
| `API/Common/SnowflakeJsonConverter.cs` | `long` 以 JSON 字符串返回，前端原样传递 |
| `API/Common/ApiResponse.cs` | 统一 `code / message / data / traceId` |
| `API/Infrastructure/GlobalExceptionHandler.cs` | 统一异常响应 |
| `API/Program.cs` | Swagger、请求管道、请求日志等级 |

默认主库连接名称决定组织库前缀，组织 demo 创建 Frame-demo。主库集中身份目录，业务数据按登录组织选择独立库；编码与实际数据库双重防重，并发创建加锁，失败仅回收本次创建的库。不要手动修改组织数据库名或已创建组织编码。

修改 `Entities` 中带 `SugarTable` 的实体后启动或执行同步，所有已就绪组织库一起更新。删除实体或字段不会自动删除旧表或旧列。
不编写旧数据兼容迁移；遇到不兼容变更再说明需清理的数据，由你处理。已有账号初始化时不重置密码、角色和授权。

## 工具包

版本声明：`API/API.csproj`。

| 包 | 版本 | 用途 |
| --- | --- | --- |
| SqlSugarCore | 5.1.4.221 | PostgreSQL、CodeFirst、雪花 ID |
| Serilog.AspNetCore | 10.0.0 | 程序和请求日志 |
| Swashbuckle.AspNetCore | 10.2.3 | Swagger / OpenAPI |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.12 | JWT 认证 |
| FluentValidation | 12.1.1 | 参数验证 |
| Mapster | 10.0.13 | 实体与 DTO 映射 |
| MiniExcel | 1.46.0 | Excel 导入导出 |

健康检查使用 [ASP.NET Core 内置功能](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0)，未新增 NuGet 包。

前端已确认使用 Element Plus，按用户要求新增 ECharts 6.1.0 绘制工作台图表；版本锁定见 web/package-lock.json。注册、独立数据库、查询与导入复用原有包，无新增后端依赖。

## 代码生成配置与验证

本次增加组织库表 `sys_code_generation_history`，重新构建并重启后由结构同步创建，保存结构与源码快照，无需新增依赖。已有操作不补录；不会清理原数据库。历史分页复用 Framework:MaxPageSize，不另设显示上限。

`API/appsettings.json → CodeGeneration`：Enabled 启用开关；SourceRoot 默认 `../..`，相对 API 内容根目录定位实际源码根目录；MaxFields 默认每表最多 100 个业务字段。只允许开发环境全局管理员预览和写入，不新增依赖。前端关键查询数量由 `web/src/query-config.ts` 或生成模块 queryFields 数组控制，与 Framework:MaxFilterCount 的服务端上限区分。

执行 `node tools/test-code-generator.cjs` 在系统临时目录创建源码副本和独立测试主库 / 组织库，验证生成源码构建、字段写入范围、菜单与文件补偿、主子表事务、软删除及组织隔离，结束后清理。脚本使用现有本机 PostgreSQL 与项目依赖，不修改原有 Frame 库；本机数据库客户端路径在脚本顶部 psql 配置。


统一下拉分页配置：`appsettings.json → Dorp:DefaultPageSize` 默认 20，`MaxPageSize` 默认 100，同时受 Framework:MaxPageSize 约束。关键字长度复用 Framework:MaxFilterLength。无新增依赖或数据库字段，后端源码更新后重新构建并重启。

`ConnectionStrings:Default` 指向共享主库 Frame，当前已保存账号、组织目录、会话、刷新令牌和登录日志；各组织库仍按 Frame-组织编码保存业务数据，不再额外创建共享库。代码生成器仅使用五列字段表格模板，不接受 SQL；表归属、默认值及索引配置随生成源码生效，构建重启后由结构同步创建新表和索引。

默认组织配置为 Bootstrap:DefaultOrganizationCode=demo、DefaultOrganizationName=演示组织。已通过现有管理接口创建 demo 和 Frame-demo；default/Frame-default 未删除。生成器配置表使用主库 Frame 并跨组织共享，业务表使用当前组织库；修改生成表归属只影响新源码，不自动迁移已有表。业务自增功能已移除。

主子表生成控制器新增 GET /api/{resource}/details/fields 与 GET /api/{resource}/{id}/details，沿用主表读取权限。明细分页先校验主表访问范围，再强制 MasterId 条件，复用字段白名单及分页上限。DorpController 的独立枚举下拉 region 注册 GET /api/dorp/enum-http-status-code，使用 HttpStatusCode 枚举去重生成数值编码选项，不查询数据库。