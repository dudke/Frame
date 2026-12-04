# Frame 后端通用架构

.NET 10 通用管理框架，包含个人便签和个人记账。开发要求见 [开发规范](../开发规范README.md)，命令和部署见 [文件与发布说明](../文件与发布说明.md)。

## api 根目录

| 文件或目录 | 用途 |
| --- | --- |
| API.csproj | 目标框架与 NuGet 依赖 |
| API.slnx | IDE 解决方案入口 |
| Program.cs | DI 注册、请求管道、结构同步及启动入口 |
| appsettings.json | 公开默认配置；本机凭据放 appsettings.Local.json，环境变量优先 |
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
| platform | 组织目录、生成器及生成历史 |
| system | 共享账号、角色、菜单、授权及会话 |
| organization | 部门、岗位、组织成员及组织访问 |
| configuration | 参数、语言、字典、通知、邮件、Redis、RabbitMQ、任务及安全策略 |
| logs | 上线、操作、业务审计、异常和基础服务日志 |
| dashboard | 请求及登录趋势、实时在线、主机及基础服务监控、异常与慢接口 |
| personal | 本人便签与人民币记账 包括账户 收支分类 转账和月度预算 |

## 配置文件阅读方式

`appsettings.json` 按配置项给出用途、单位和生效条件，已有注释继续保留。环境变量覆盖同名层级，例如 `Wechat__AppSecret` 对应 `Wechat:AppSecret`；修改配置不会自动更新已运行的容器，需在明确授权后按发布流程应用。

`appsettings.Local.json` 被 Git 忽略，运行和发布读取时覆盖默认配置；环境变量对应用运行配置继续拥有最高优先级。真实连接和密钥只放在本机文件或环境变量中。

云端发布读取 `Deployment.FullBackend`（`false` 增量、`true` 全量），并自动采用 `Deployment.Cloud.ConnectionStrings.Default` 和 `Deployment.Cloud.Infrastructure.Redis`。本机运行仍使用根级的数据库与 Redis 配置；无需切换注释，也无需在服务器手工填写连接字符串。修改后执行原发布命令即可应用。

`Properties/launchSettings.json` 是标准 JSON，字段说明如下：

| 字段 | 含义 |
| --- | --- |
| `profiles.API` | IDE 或 dotnet run 可选择的本地启动配置名；不等于生产服务名称。 |
| `commandName: Project` | 启动当前 .NET 项目；此文件不负责 Docker 启动。 |
| `launchBrowser: false` | 本启动配置不要求工具打开浏览器；应用自己的 Swagger:OpenOnStartup 是独立开关。 |

此文件当前没有配置监听端口，地址由 `appsettings.json` 的 `Urls` 或环境变量决定。微信工程等不支持注释的 JSON 也保留原格式，见小程序 README。

## 个人记账与未来 App 接入

个人空间的记账目录包含收支概览、记账流水、我的账户、分类与预算、快捷模板、汇率维护。原收支报表已并入概览，旧报表读取授权迁移至概览，菜单软删除，保留授权历史；快捷模板配置使用独立的 accounting-templates 权限，不自动授予已有角色。

录入顺序为账户、收入或支出、具体分类、币种金额、时间和标签。默认人民币、美元、越南盾，币种与账户一样按组织和用户记忆。流水保存原币金额和当时汇率及折合人民币金额，余额与预算按人民币汇总，概览及流水汇总可切换显示币种直接折算。汇率实体持久化于 personal_accounting_currency 通过独立汇率维护页面按本人编辑 初始值只在首次访问补齐 不覆盖已编辑汇率 人民币基准固定为一 已有流水的汇率快照不重算 初始参考日 2026-10-19，USD/CNY 6.6808，CNY/VND 3875.9653，越南盾折人民币保留十二位小数。来源：[USD/CNY](https://www.investing.com/currencies/usd-cny-historical-data)、[CNY/VND](https://www.investing.com/currencies/cny-vnd-historical-data)。账户优先使用上次选择，否则使用首个未删除账户；无账户必须提示用户新建，不自动创建日常账户。网页账户记忆按用户及组织隔离，成功记账同时保存服务端偏好。全部账户均可软删除，历史流水及私有图片保留。旧备注、商户、正文和文件字段继续归档，简化编辑省略时不会覆盖旧内容。

金额右侧提供拍照入口，点击后打开摄像头，也可在该窗口选择已有图片。每条最多五张图片，前后端同时限制数量；上传仍遵循组织 maxUploadMB 限制，校验扩展名、文件头、归属与实际大小。只展示照片，不再提供任意附件录入。网页不增加移动端专用布局，未来 UniApp 可复用接口与表结构。

默认分类按版本补充，含早餐、午餐、晚餐、夜宵、咖啡奶茶、买菜、数码配件、家用电器、加班费、租金、彩票、别人转账等两级分类；不覆盖自定义内容，不恢复已删除的默认项。录入中可直接新增分类，分类页同步可见。

分类与预算包含分类列表、预算、预算历史三个页签：分类采用左侧树、右侧详情；预算卡片每行四个 按 yyyy-MM 月份维护一级支出分类额度，子分类实际支出归并至一级，显示预算、实际支出、剩余额度及进度图。每次保存生成不可变快照，保留当时分类名称、额度、保存时间；历史列表使用标准筛选及分页。预算可保存为命名模板，确认套用后写入当前月份并形成历史。旧分类表上的 MonthlyBudget 仅保留归档，不再作为所有月份的动态额度来源。

快捷模板持久保存名称、收入或支出、分类、币种、金额和标签。配置页使用标准 ResourceList 与字段查询分页；仅在录入窗口提供快捷入口，点击并确认后使用服务端当前 UTC 时间记账。单次确认保持相同 UUID，网络重试不会重复记账。预算模板与快捷模板分开使用，均按本人和组织隔离。转账作为单条双账户流水保存，统计时同时计入收入和支出，账户总余额不会因此增加。

接口前缀 `/api/personal/accounting`，沿用 Bearer 会话及 `X-Organization-Id`。归属由服务端赋值，雪花 ID 以字符串传输，日期和并发版本统一 UTC 微秒精度。列表、导出共用标准 filters，分页上限遵循组织配置，独立页面各按对应动作授权。

| 接口 | 用途 |
| --- | --- |
| GET /、GET /{id}、GET /fields | 标准流水分页、详情、字段 |
| POST /、PUT /{id} | JSON 流水接口 |
| POST /capture、PUT /capture/{id} | 流水与图片的原子提交 |
| GET /context | 列表仅获取分类名称及汇总汇率 |
| GET /capture-context、GET /capture-context/{id} | 按新增或本人流水编辑权限获取录入分类、账户、偏好、精简快捷模板及上传限制 |
| POST /capture/accounts、POST /capture/{id}/accounts | 已获权录入动作中创建必要账户 |
| POST /capture/categories、POST /capture/{id}/categories | 已获权录入动作中创建两级分类 |
| GET /attachments/{id} | 验证本人流水及附件归属后读取私有图片 |
| GET /overview | 紧凑的月度汇总、前十分类加其他、前三预算进度及最近五条摘要 不含账户分类完整实体和图片列表 |
| GET /currencies、GET /currencies/fields、GET /currencies/{id}、PUT /currencies/{id} | 标准汇率查询及按版本编辑 使用 accounting-currencies:read/update 权限 |
| GET /accounts、GET /accounts/fields、GET /accounts/{id} | 标准账户维护查询 |
| POST /accounts、PUT /accounts/{id} | 账户维护 |
| POST /categories、PUT /categories/{id} | 分类树维护 |
| GET /budgets、POST /budgets、GET /budgets/history | 分类树、月度预算及历史 |
| GET /budget-templates、POST /budget-templates、DELETE /budget-templates/{id} | 预算模板 |
| GET /templates/page、GET /templates/fields、GET /templates/{id}、GET /templates/context | 快捷模板标准配置列表和编辑上下文 |
| POST /templates、PUT /templates/{id}、DELETE /templates/{id} | 快捷模板维护 |
| POST /quick/{id} | 确认快捷记账 |
| DELETE /{type}/{id}?version=UTC时间 | 软删除 entries、accounts 或 categories |
| GET /export、GET /import-template、POST /import | Excel 筛选导出、模板及原子导入 |

JSON 录入示例：

```json
{"kind":"expense","amount":28.50,"accountId":"账户ID","categoryId":"分类ID","occurredAt":"2026-10-19T04:00:00Z","tags":"午餐","source":"app","clientRequestId":"c9805f51-b051-429c-a45d-01f3b0929d40"}
```

图片录入使用 multipart/form-data：payload 为 AccountingInput JSON，files 为新增图片，retainedAttachmentIds 为保留的原附件 ID。新图片只接受 JPG、PNG、WebP、GIF、BMP。移除图片或流水均软删除元数据；保存失败只清理本次新上传残留。历史普通文件可原样保留，但不占新增图片额度。

导出为随当前语言生成表头的 xlsx 并兼容中英文工作簿回导，沿用 [MiniExcel](https://github.com/mini-software/MiniExcel) 的数据导出，以 [ImageSharp](https://docs.sixlabors.com/articles/imagesharp/thumbnails.html) 生成 PNG 缩略图，嵌入每行图片1至图片5列，并设置对应行高及列宽。当前版本导入账目数据，重复导入保留原记录及图片，不从 Excel 绘图新增附件。导出最多一万条，导入最多两千条，并服从组织行列、解压容量及上传限制，导入文件额外不超过 10 MB。分类使用 大类 / 子类 完整路径，旧长正文仍分段归档于详细说明工作表；错误或冲突整批回滚。

参考 [Firefly III](https://github.com/firefly-iii/firefly-iii) 与 [Wallos](https://github.com/ellite/Wallos) 的个人财务及分类统计方向，按本项目架构独立实现。App 客户端和离线同步尚未实现。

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
- 生成器限开发环境和平台管理员；先预览，再按授权写入源码。Quartz 使用 RAMJobStore：在线状态、聊天巡检和资讯等内部任务在每个实例运行，其中资讯使用数据库锁去重；多实例仅一个实例将 `Infrastructure:Scheduler:Enabled` 设为 true，以运行提醒和可维护任务。本地文件和数据保护密钥需共享存储。
- 资讯中文标题使用服务器上的轻量 MyMemory 适配服务。云端使用 `Deployment.Cloud.News.Translation.Endpoint`，本机使用 `News.Translation.Endpoint`；本机运行前可在项目根目录执行 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File docker/connect-news-translation.ps1` 建立仅限本机访问的 SSH 隧道。隧道随 SSH 进程退出或电脑重启而关闭，届时需重新执行。翻译额度用完或网络异常时保留原文并稍后重试，适配程序见 `docker/news-translation-proxy.py`。

## 验证

按当前任务授权执行编译与测试，验证原则和实测结果统一见 [开发规范](../开发规范README.md) 与 [文件与发布说明](../文件与发布说明.md)。

```powershell
dotnet build API.csproj -c Release
```

真实接口回归从 web/scripts 执行，必须显式指定独立测试实例，见根目录说明。对外部署前配置可信来源、代理、密钥与数据库凭据，并按用途关闭 Bootstrap、公开注册、生成器、Swagger 和自动同步。已有数据库、文件和密钥不能作为冗余代码清理。

结构同步：CodeFirst 按实体新增和修改列，实体移除的列也同步删除。改名必须标注 SugarColumn.OldColumnName 防止被当成删旧列加新列。保留在实体中的历史归档字段不会被删除。`dotnet run -- --schema-plan` 只读列出新增表和增删列，`dotnet run -- --migrate` 执行主库和组织库结构同步及菜单迁移，不启动 HTTP 服务。类型转换不兼容时事务回滚，不以删列重建兜底。

概况独立聚合余额及月度收支 复用一次月度分类聚合生成图表和预算支出 最近流水单独取五条投影 不再调用完整流水分页或预算工作区 因而不再查询其分页计数和附件列表 性能修改仅核对调用链 未使用登录会话实测耗时 全局资源详情及账单详情均使用居中对话框 分类树默认收起子分类 按层级手风琴展开并限高滚动

汇率维护页面使用常见报价方向：美元显示 1 美元等于多少人民币，越南盾显示 1 人民币等于多少越南盾。维护接口使用 quotedRate 并返回 baseCurrency 和 quoteCurrency 明确单位；内部汇率与流水快照仍统一为每单位币种折人民币，越南盾报价保存时取倒数，汇总用同一内部汇率换算。历史流水不重新计价。报价四位小数，越南盾内部折算率保留十二位小数。

导入导出统一沿用 MiniExcel。通用列表从 FieldCatalog 读取字段白名单；便签和记账的工作簿模型限定业务列，实体 ColumnDescription 优先，合成列使用 DisplayName。表头、工作表、文件名和状态说明按请求语言及组织语言资源生成；导入兼容固定属性名、内置中英文及当前组织语言别名，旧中文模板继续识别。重复或歧义映射不得自动选择，金额和时间仍使用固定精度及 ISO UTC 格式。字段元数据缓存不包含语言，避免请求间语言串用。本次仅静态核对，未编译、测试或修改数据库。
