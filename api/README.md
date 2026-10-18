# Frame 后端通用架构

.NET 10 通用管理框架，当前不预建具体业务。开发要求见 [开发规范](../开发规范README.md)，命令、部署和验证结果见 [文件与发布说明](../文件与发布说明.md)。

## api 根目录

| 文件或目录 | 用途 |
| --- | --- |
| API.csproj | 目标框架与 NuGet 依赖 |
| API.slnx | IDE 解决方案入口 |
| Program.cs | DI 注册、请求管道、结构同步及启动入口 |
| appsettings.json | 唯一默认配置，按五个 region 分组；环境变量覆盖相应值 |
| Properties/launchSettings.json | IDE 和 dotnet run 的开发监听配置 |
| API.http | 手工接口请求示例 |
| Authentication/ | 登录、令牌、当前身份、Identity 存储及数据权限 |
| Common/ | 公共实体、DTO、仓储、CRUD、主子表、Excel、事务及初始化 |
| Domains/ | 按一级菜单组织的管理功能，域内按 Controller、Service、Repository、Entity、DTO 分层 |
| Tools/ | 公共契约、基础设施、本地化与生成定义 |
| .secrets/ | 本机 JWT 和数据保护密钥，属于真实运行数据 |
| storage/ | 私有文件，按组织和日期分类 |
| logs/ | 运行及异常日志 |
| bin/、obj/、.vs/、publish/ | 编译、验证、IDE 或发布产物，可重建，不提交 |
| README.md、后端配置说明.png | 使用说明与目录概览图 |

| Domains 内模块 | 职责 |
| --- | --- |
| Platform | 组织目录、生成器及生成历史 |
| SystemManagement | 共享账号、角色、菜单、授权及会话 |
| OrganizationManagement | 部门、岗位、组织成员及组织访问 |
| Configuration | 参数、语言、字典、通知、邮件、Redis、RabbitMQ、任务及安全策略 |
| Logs | 上线、操作、业务审计、异常和基础服务日志 |
| Dashboard | 请求及登录趋势、实时在线、主机及基础服务监控、异常与慢接口 |

Tools/Common 保存响应、分页、字段与校验契约；Tools/Infrastructure 保存数据库工厂、DI、日志、缓存、锁、文件、消息及调度；Tools/Resources/Localization 保存内置翻译；Tools/GeneratedDefinitions 保存生成器功能定义，不是代码备份。

## 开发与发布

在 api 目录执行：

```powershell
$env:ConnectionStrings__Default='Host=127.0.0.1;Port=5432;Database=Frame;Username=postgres;Password=本机密码;Timeout=15'
dotnet run --project API.csproj
```

默认 http://localhost:6661。数据库要求密码时，空密码会导致启动失败。docker/.env 不会由 dotnet run 自动加载。开发端口修改 Properties/launchSettings.json；也可用 `dotnet run --no-launch-profile --urls http://localhost:7001` 临时覆盖。

在 docker 目录发布后端：

```powershell
docker compose up -d --build backend
```

构建镜像并启动或更新后台服务，默认宿主机 http://127.0.0.1:5000，容器内 backend:8080。配置直接只读挂载 api/appsettings.json，不再复制到 docker/runtime，不再把组织配置写回 appsettings。端口与首次环境准备见根目录说明。

只生成可手工部署的文件，在 api 目录执行：

```powershell
dotnet publish -c Release -o ./publish
```

此命令生成文件，不启动服务。当前容器程序来自镜像，复制文件进去后需要重启后端，重建容器会恢复镜像内容；正式采用手工替换方式需配置发布目录挂载。

## 数据与实现要求

- 主库保存共享账号、组织、成员、认证、上线记录和共享安全策略；组织库按 Frame-组织编码分开。组织和审计字段由服务器设置，雪花 ID 以字符串传输。
- 常规查询、联表、统计、增删改查使用 SqlSugar，通过注入的仓储或数据库工厂访问。参数化原生 SQL 仅保留在 PostgreSQL 建库、系统元数据和跨实例事务锁等数据库专属边界。
- 认证逐请求验证会话、账号、组织和成员资格；请求内复用角色及身份查询。撤销会话不会等待缓存过期。
- 配置保存复用事务及业务键锁，保留原始主键、创建时间和创建人。数据库组织配置是唯一持久化来源，凭据加密存储，不回显密码。
- 普通操作日志由有界队列批量入库，所有已识别组织请求仍计入日统计。成功且快速的固定监控轮询不重复写明细；失败和慢请求保留。业务审计与业务事务一同提交。进程被强制终止时，尚未落库的队列记录可能丢失。
- LocalFileStorage 新键格式为 `组织ID/UTC年/月/日/图片或视频或excel或pdf或word或其他文件/随机名.扩展名`。按扩展名分类，旧文件键继续可读；校验实际上传字节数、组织边界和路径。
- 在线记录包括登录、当前在线、断开连接。心跳每15秒，租约45秒，正常断开宽限10秒，后台每5秒回收；多标签页按会话合并、人数按账号去重，在线秒数持久化。数据库时间统一转换 UTC 后计算。
- 生成器限开发环境和平台管理员；先预览，再按授权写入源码。Quartz 使用 RAMJobStore，多实例仅一个实例开启调度；本地文件和数据保护密钥需共享存储。

## 验证

按当前任务授权执行编译与测试，验证原则和实测结果统一见 [开发规范](../开发规范README.md) 与 [文件与发布说明](../文件与发布说明.md)。

```powershell
dotnet build API.csproj -c Release
```

真实接口回归从 web/scripts 执行，必须显式指定独立测试实例，见根目录说明。对外部署前配置可信来源、代理、密钥与数据库凭据，并按用途关闭 Bootstrap、公开注册、生成器、Swagger 和自动同步。已有数据库、文件和密钥不能作为冗余代码清理。
