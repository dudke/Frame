# Frame API

.NET 10 后台基础框架 开发前先读取根目录 README.md

## 启动

在 Frame 根目录执行

```powershell
dotnet run --project api/API/API.csproj -- --environment Development
```

Swagger 页面 http://localhost:5251/swagger 仅开发环境启用
数据库为本机 PostgreSQL localhost:5432 用户 postgres 数据库 Frame

## 配置位置

| 文件与配置 | 作用 |
| --- | --- |
| API/appsettings.json → ConnectionStrings:Default | PostgreSQL 地址 端口 数据库 账号和密码 |
| 同上 → Database:MigrateOnStartup | true 时启动自动同步业务实体到数据库 false 时启动不改表 |
| 同上 → Urls | 默认监听 http://localhost:5251 |
| 同上 → Serilog:MinimumLevel | 程序日志等级 |
| 同上 → Serilog:WriteTo | 控制台与 API/logs 本地文件输出 按天滚动 保留最近 14 个文件 |
| 同上 → App | 应用名 分页大小 启用标记 供后续业务使用 |
| 同上 → AllowedHosts | 允许的请求 Host |
| API/appsettings.Development.json | 开发环境日志等级覆盖为 Debug |

## 自动更新数据库

修改 API/Entities 下的业务实体后 启动或执行下面命令即可同步 无需编写迁移类和版本号

```powershell
dotnet run --project api/API/API.csproj -- --migrate
```

该命令始终执行结构同步 不受 MigrateOnStartup 开关影响 完成后退出 不启动 HTTP 服务
成功直接显示 数据库同步成功 退出码 0 失败直接显示 数据库同步失败 退出码 1 不需要额外执行 LASTEXITCODE
在 api/API 项目目录中也可直接执行 dotnet run --migrate

| 变更 | 实现方式 |
| --- | --- |
| 新增表 | 在 API/Entities 或其子命名空间新增实体并标注 SugarTable 自动发现 |
| 新增字段 修改长度或类型 | 修改实体及 SugarColumn 声明 执行同步 普通字段不需要写 ColumnName |
| 表和字段注释 | 使用中文 TableDescription 和 ColumnDescription 同步 XML 文档注释统一使用多行格式 注释说明不使用标点 |
| 索引 | 在实体声明 SugarIndex 同步创建 操作日志包含时间倒序索引 |
| 删除字段或实体 | 自动同步保留旧列和旧表 删除须明确确认后单独处理 |
| 字段改名 | 保持 ColumnName 可只改 C# 属性名 数据库列改名用 OldColumnName 声明旧名字 再启动或执行同步 |

同步代码 API/Infrastructure/Database.cs
实现逻辑 扫描带 SugarTable 的业务实体 → PostgreSQL 事务锁 → SqlSugar CodeFirst 比对并同步 → 提交事务
失败时回滚本次变更 已有数据与新字段的类型或约束不兼容时会报错 不会自动转换业务数据
新环境需预先创建 Frame 数据库 历史 sys_notes 和 sys_schema_migrations 表保留但不再参与自动同步

## 基础功能与代码

| 功能 | 作用与位置 |
| --- | --- |
| Swagger 与 OpenAPI | 接口说明和测试页面 API/Program.cs |
| API Response | 统一 code message data traceId API/Common/ApiResponse.cs |
| Global Exception Handler | 捕获未处理异常 返回统一错误并记录原因 API/Infrastructure/GlobalExceptionHandler.cs |
| Serilog 与 Request Logging | 记录运行异常 请求状态 耗时和 TraceId 输出到控制台和本地日志 |
| SqlSugar 与 PostgreSQL | 数据库访问和连接注册 API/Infrastructure/Database.cs |
| BaseEntity | UUID 主键 UTC 创建时间 修改时间和软删除 API/Entities/BaseEntity.cs |
| 操作日志 | 业务操作记录 API/Entities/OperationLog.cs 和 Infrastructure/OperationLogMiddleware.cs |

log_operation_log 表自动记录控制器 POST PUT PATCH DELETE 的成功和失败结果
GET /api/operation-logs 查询最近 100 条记录 GET 请求不写操作表
当前未接入认证 操作人为 anonymous 不保存请求正文 查询参数或认证头
操作日志写入失败只记录程序日志 不改变业务响应
接口调用示例 API/API.http

数据库列改名示例 仅示意 不修改现有操作日志字段

```csharp
/// <summary>
/// 显示名称
/// </summary>
[SugarColumn(ColumnName = "display_name", OldColumnName = "name", ColumnDescription = "显示名称", Length = 100)]
public string DisplayName { get; set; } = string.Empty;
```

OldColumnName 告诉 CodeFirst 这是旧列改名而非新增列 同步完成后可继续保留声明 仍有未更新的环境时不要提前移除
改名与合并字段或转换数据含义不同 数据转换仍需明确转换规则

询问功能的实现方式或必要性时先说明逻辑 删除功能需明确确认

## 命名约定

C# 属性使用大驼峰 数据库列自动使用小写下划线 例如 CreatedAt 对应 created_at UserId 对应 user_id
转换配置位于 API/Infrastructure/Database.cs 特殊映射保留显式 ColumnName
表名称在 SugarTable 中声明 采用模块前缀加小写下划线名称 当前操作日志为 log_operation_log
模块前缀 sys 系统基础 org 组织架构 auth 权限认证 wf 工作流 job 定时任务 log 日志 mes 制造执行 erp 企业资源
旧表名称兼容处理位于 DatabaseSchemaSynchronizer 使用改名保留原数据
## 文件组织

同一功能的代码集中维护 避免过度拆分
数据库连接注册 列名转换 自动同步与历史表名兼容处理统一放在 API/Infrastructure/Database.cs
同一业务的请求类和响应类放在一个 XxxDto.cs 文件中 保留不同类的职责 数量少时不增加子目录
控制器 通用响应 数据库实体与中间件分别保留 不将请求响应类直接作为数据库实体