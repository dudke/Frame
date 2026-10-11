# 登录与管理接口

路径相对于 api。启动与配置见 [README sql.md](README%20sql.md)。

## 登录与注册

初始账号 / 密码：`admin / admin`，配置在 `API/appsettings.json → Bootstrap`，仅首次初始化创建。

| 接口 | 入参 / 作用 |
| --- | --- |
| GET /api/auth/registration-settings | 注册开关、密码长度、建库等待时间 |
| POST /api/auth/register | organizationName, organizationCode, userName, displayName, password；创建账号、组织和独立数据库 |
| POST /api/auth/organizations | userName, password；验证后返回可登录组织 |
| POST /api/auth/login | userName, password, organizationId；选定组织登录 |
| POST /api/auth/refresh | refreshToken；换新令牌对 |
| GET /api/auth/me | 用户、角色、菜单、按钮编码、当前组织 |
| GET /api/auth/settings | 已登录用户读取统一运行限制 |
| POST /api/auth/logout | 撤销当前会话 |
| PUT /api/auth/password | currentPassword, password；改密并撤销全部会话 |

登录返回 `data.accessToken / refreshToken / expiresAt / user`。受保护请求携带 `Authorization: Bearer <accessToken>`。刷新后同时替换两枚令牌，重放旧刷新令牌会撤销会话。

密码使用 Identity PBKDF2 加盐摘要，不能解密。普通密码默认 6–200 字符，无复杂度要求；失败锁定规则在 Framework 配置。

## 组织与权限

- 主库 Frame 保存账号、组织目录、会话、刷新令牌、登录日志。组织库保存角色、菜单、用户角色、角色菜单、岗位、操作审计、接口统计；新业务实体默认进入组织库。
- 组织编码转小写，须为 2–32 位字母、数字、下划线且字母开头。编码 demo 创建 Frame-demo。已占用编码或已有同名数据库返回冲突，包括已软删除组织。
- 注册账号属于新组织，获得组织内管理角色，IsAdministrator 为 false。普通账号只能登录所属组织；全局管理员可在登录时选择任一启用组织，登录后不能实时切换。
- IsAdministrator 仅由全局管理员设置。管理员免动作权限检查，主库账号与组织列表可查看全部；业务数据读取选定组织库。处理其他组织的角色授权前，先退出并登录目标组织。
- 普通账号按角色关联的菜单和按钮授权。菜单 permissionCode 即动作编码，例如 users:reset-password。无独立权限表和权限管理页面。
- 删除均为软删除。删除组织记录不会删除数据库。组织创建涉及建库，只支持逐个创建，不支持 Excel 批量导入。

## 通用 CRUD 与查询

模块：users / roles / menus / organizations / positions。

| 接口 | 作用 / 动作权限后缀 |
| --- | --- |
| GET /api/{模块}?page=1&pageSize=20&filters=... | 分页 / read |
| GET /api/{模块}/fields | 中文字段名称、类型、查询及导入能力 / read |
| GET /api/{模块}/{id} | 详情 / read |
| POST /api/{模块} | 新增 / create |
| PUT /api/{模块}/{id} | 更新 / update |
| DELETE /api/{模块}/{id} | 软删除 / delete |
| GET /api/{模块}/export?filters=... | 导出当前查询及组织范围 / export |
| GET /api/{模块}/import-template | 中文模板 / import |
| POST /api/{模块}/import-preview | multipart file，解析来源列 / import |
| POST /api/{模块}/import | multipart file, mapping / import，另检查 create 或 update |

权限格式为“模块:动作”。filters 是 URL 编码后的 JSON 数组，各条件取交集，仅接受 fields 白名单：

```json
[{"field":"name","operator":"contains","values":["技术"]}]
```

字符串支持 contains 模糊、eq 准确、notContains 不包含、in 多选。日期使用 range，两个 ISO 时间构成左闭右开区间；前端统一提供本年、本季度、本月、本周、近三天、当天。数字和布尔值支持 eq，可空字段支持 isNull。前端按本地日期计算后转 UTC，列表与导出共用查询条件。

公共字段：id, organizationId, createdAt, updatedAt, updateByUserId。雪花 ID 在 JSON 中为字符串，时间及审计用户由服务端维护。分页返回 data.items / total / page / pageSize；统一响应 code / message / data / traceId。

## 授权与日志接口

| 路径 | 方法 / 权限 |
| --- | --- |
| /api/users/{id}/roles | GET / PUT，users:assign-roles |
| /api/users/{id}/roles/options | GET，同组织角色选项 |
| /api/roles/{id}/menus | GET / PUT，roles:assign-menus |
| /api/roles/{id}/menus/options | GET，同组织菜单树选项 |
| /api/users/{id}/password | PUT，password，新密码；users:reset-password |
| /api/login-logs | GET，login-logs:read |
| /api/operation-logs | GET，operation-logs:read |
| /api/dashboard | GET，当前组织统计，登录即可 |

关联 PUT 使用 `{"ids":["雪花ID"]}` 完整替换，空数组解除关联。授权树回显已选项，目录与按钮独立勾选；菜单负责导航，按钮负责对应动作。服务端每次请求重新检查权限与会话。

## Excel

导入弹窗内下载模板，选文件后自动解析表头，手动一对一匹配字段。未匹配来源列忽略，重复映射、公式和超限文件拒绝。导入导出不含 ID 列；按业务 code 匹配更新，未找到时新增，更新仅覆盖匹配字段，其余保留。用户以 UserName 匹配，没有 code 的生成表仅支持导入新增。任意行失败整批回滚。

默认导入 / 导出上限 100000 行，上传 50 MiB，均由 Framework 配置。列头使用中文字段描述；密码不导出，时间、修改用户和组织归属不允许导入。

## 代码位置与扩展

| 路径 | 职责 |
| --- | --- |
| API/Common/Contracts.cs | 分页入参、分页响应、业务异常、统一限制配置 |
| API/Common/FieldCatalog.cs | 字段白名单、中文名称、查询表达式 |
| API/Controllers/Common/BaseController.cs | 通用 HTTP CRUD 与文件接口 |
| API/Services/Common/BaseService*.cs | CRUD、Mapster 映射、Excel、验证及业务钩子 |
| API/Repositories/Common/BaseRepository.cs | 持久化、组织过滤、软删除、事务 |
| API/Services/Organization/OrganizationProvisioningService.cs | 注册与组织创建校验 |
| API/Repositories/Organization/OrganizationRepository.cs | 防重建库、初始化、失败补偿 |
| API/Infrastructure/Database.cs | 主库与组织库连接、实体同步 |
| API/Controllers、Services、Repositories 的模块子目录 | Authentication 认证、SystemManagement 系统、Organization 组织、Logs 日志、Dashboard 统计、Common 公共 |
| API/Dtos、API/Entities | 请求响应契约、数据库实体 |
| API/Infrastructure | 依赖注册、认证授权接入、异常与审计管道 |

新模块按 Controller → Service → Repository 开发。继承 BaseEntity / BaseDto / BaseService / BaseController，添加验证器、容器注册、菜单及按钮编码。专用接口用 Permission 属性；只需登录用 AuthenticatedOnly。未声明权限的受保护接口默认拒绝。

同一请求内数据库调用顺序 await。DatabaseUnitOfWork 最外层提交，内层失败整批回滚；主库与组织库不可共用事务。跨库生命周期由组织仓储显式补偿。

前端：FieldQuery.vue 全局查询；ImportDialog.vue 导入映射；AssignmentDialog.vue 树授权；ResourceView.vue 复用列表与菜单左右层级；OverviewView.vue 用 ECharts 显示真实统计。详见 [前端 README](../web/README.md)。

## 代码生成

`GeneratorInput.createMenu` 默认 true；关闭时不校验上级菜单、不写页面或按钮菜单，前后端源码仍正常生成。开启时 parentMenuId 必填。表名、中文描述、至少一个字段为必填，主子表对明细表同样要求；英文名称、备注可选。

`GET /api/code-generator/history` 使用公共 page / pageSize 分页读取本组织操作概要，`GET /api/code-generator/history/{id}` 读取当时的输入及全部源码。预览与生成分别记录，成功与失败均保留，生成操作不会额外创建重复预览记录。历史表 `sys_code_generation_history` 在组织库，实体 `Entities/CodeGenerationHistory.cs`；生成成功状态与可选菜单在同一事务内提交，提交失败补偿新文件并记录失败。更新前已有操作不补录。

系统管理下的代码生成器仅允许开发环境全局管理员使用。`POST /api/code-generator/preview` 返回相对路径及源码，`POST /api/code-generator/generate` 写入前后端文件并按 createMenu 开关创建当前组织菜单，`GET /api/code-generator/status?tableName=表名` 用于开发页面自动刷新后恢复生成结果。输入包含 tableName、description、englishName、remark、parentMenuId、fields；主子表增加 detailTableName、detailDescription、detailFields。字段提供 name、type、description、englishName、nullable、query、queryType、create、edit。

NAME / DATE / INT / DECIMAL / BOOL 分别生成文本、带时区日期、整数、小数、布尔。queryType 使用 text / date / number / boolean，与存储类型保持一致。表字段小写下划线，中文描述不含标点；ID、组织、审计、软删除及主表关联自动补齐。新增编辑写入标记同时由服务端校验。

代码位置：Controllers、Services、Repositories 的 `Generated/模块类名`；实体与契约分别在 Entities/Generated、Dtos/Generated。`Services/SystemManagement/CodeGeneratorService.cs` 构建模板；`Repositories/SystemManagement/CodeGeneratorRepository.cs` 写入文件和失败补偿；`Common/GeneratedContracts.cs` 定义生成参数；`Services/Common/MasterDetailService.cs` 处理完整明细集合与共同事务。前端生成页面配置，复用公共 CRUD 页面。源码根目录由服务端配置，不接受请求指定输出路径或执行任意语句。

已有文件、类型和表拒绝覆盖，菜单提交失败撤销本次新建文件。生成后重新构建并重启，结构同步创建组织库表；不在请求中重编译或自动重启服务。仅当前组织创建菜单，其他组织按需要配置同资源菜单和角色授权。主子表不支持公共 Excel 导入，详情包含 details，更新完整替换明细集合，缺失的旧明细软删除；跨主表明细标识拒绝，保存失败全部回滚。


## 统一下拉接口

`GET /api/dorp/{resource}?keyword=名称或编码&page=1`，可选 pageSize；`?code=已选编码` 精确回显。统一返回分页 items，每项仅 id、code、name；用户 code 取 UserName，name 取 DisplayName，无新增用户字段。默认注册 users、roles、menus、positions、organizations，均只查询未删除且启用的数据，范围为当前登录组织（组织选项为本组织）。权限需要来源资源 read 或 dorp，管理员直接通过。

代码位置：`Controllers/Common/DorpController.cs` → `Services/Common/DorpService.cs` → `Repositories/Common/DorpRepository.cs`。新表在 DorpService 的资源分支添加 `ReadAsync<实体>(resource, input, page, nameof(实体.Code), nameof(实体.Name))`；字段必须是字符串，由开发者注册，客户端不能传表名或列名。复用公共仓储分页、组织及删除过滤，查询使用参数表达式，结果不包含密码或其他实体信息。

生成历史接口的 filters 支持 tableName、description、action、status、createMenu、createdAt，与公共查询语法一致，拒绝查询结构及源码快照字段。

新增业务记录（含用户、导入新增）统一绑定登录时选择的组织，客户端不能通过 OrganizationId 指定其他组织。角色、菜单、岗位使用组织内 Code 唯一，组织编码全局唯一；用户以 UserName 作为账号编码。生成器默认提供 code/name，生成的 code 不可为空、最多 100 字符且在组织内唯一（包含已删除记录）。实体关联及主子表归属由业务层检查，不创建数据库外键；已有生成源码不会自动覆盖。

主库 Frame 已承担跨组织共享目录：sys_user、org_organization、auth_session、auth_refresh_token、log_login_log。`POST /api/auth/organizations` 校验账号密码后从主库读取可选组织；普通账号仅所属组织，管理员可选全部启用且初始化完成的组织，登录后按会话组织连接业务库。无需额外建立共享库；普通账号多组织成员关系属于未来扩展，当前未实现。

生成器仅支持手工字段表格，不提供 SQL 解析接口。模板为 `web/public/templates/code-generator.md`，五列含默认值，留空为未设置；主键固定 id，不支持自增。`GeneratorInput.IndexFields` / `DetailIndexFields` 为按顺序排列的真实字段名，生成普通联合索引（最多 32 个字段），预览及生成历史均保存索引定义和源码。表归属、索引与默认值随新源码生效，以前生成的文件不自动修改。

已添加 demo 组织，业务库 Frame-demo，default/Frame-default 保留。Bootstrap:DefaultOrganizationCode/DefaultOrganizationName 控制默认组织补齐，已有账号密码不变。组织查询实时返回 DatabaseSizeBytes 和 TableCount，统计不落库。

新生成模块 IsBusinessTable=true 时进入组织库；false 时实体标记 SharedConfiguration，主子表都在 Frame 主库、跨组织共享，权限仍按当前组织菜单动作检查。共享配置表 Code 全局唯一，业务表 Code 组织内唯一。生成历史继续保存在当前组织库；已有表不自动搬迁。

导入导出移除所有 ID 列，导入按 Code（用户按 UserName）匹配更新，否则新增；整批事务回滚，重复编码拒绝，没有 Code 的生成表仅导入新增。DTO 字段加 [CodeReference("资源编码")] 并向 BaseService 注入 DorpService，可在导出时批量转换来源名称；生成器“编码来源”自动生成这些配置。来源 read/dorp 权限及组织范围必须通过后端校验，不存在或已删除的来源名称留空。模板输入 code，导出展示 name。
