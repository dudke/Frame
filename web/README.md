# Frame 前端

Vue 3 + TypeScript + Vite + Pinia + Vue Router + Element Plus + ECharts。后端配置与接口见 [api/README](../api/README.md)，开发规范见 [根 README](../README.md)。

## 启动

先启动后端，再在 `web` 目录执行：

```powershell
npm ci
npm run dev
```

访问 `http://localhost:6660`，默认代理后端 `http://localhost:6661`。本地首次初始化账号为 `admin / admin`。

复制 `.env.example` 为 `.env`，按需设置 `VITE_API_BASE_URL`（默认 `/api`）和 `API_PROXY_TARGET`（开发代理目标）。`npm run build` 执行类型检查并构建，`npm run format` 格式化源码。

## 文件与扩展

| 位置 | 作用 |
| --- | --- |
| `package.json`、`package-lock.json` | 命令、依赖及锁定版本 |
| `vite.config.ts` | 开发端口、代理、构建配置 |
| `tsconfig*.json`、`env.d.ts` | 应用与工具脚本类型配置、环境声明 |
| `.oxfmtrc.json` | 格式化规则 |
| `src/main.ts`、`src/App.vue` | 应用入口 |
| `src/router`、`src/modules/navigation.ts` | 路由、模块及菜单入口 |
| `src/stores/auth.ts` | 身份、令牌、组织与权限 |
| `src/views`、`src/modules` | 模块页面、字段、查询及权限配置 |
| `src/components`、`src/components/common/resource` | 公共表格、查询、下拉及列表逻辑 |
| `src/i18n.ts`、`src/locales` | 中英文翻译；业务数据保留原文 |
| `src/styles.css` | 通用布局与样式 |

新增页面优先复用 ResourceList、useResourceList、useResourceColumns 和 FieldQuery。字段及权限留在模块内，公共文件只放通用能力；中文通过 t 转换，公共与模块英文词典分别维护。

## 页面与操作

登录先验证账号密码，再选择组织。登录组织固定，右上角语言左侧的组织多选统一控制查询，默认当前组织；多选合并可管理组织数据，新增、配置及导出等需要单组织的操作先选择一个组织。后端始终重新校验目标组织权限。

| 页面 | 用法 |
| --- | --- |
| 工作台 | 查看运行、服务器、邮件、Redis、任务状态及趋势 |
| 用户、角色、菜单维护 | 创建账号，分配角色、菜单和按钮权限；组织成员维护部门及岗位 |
| 组织维护 | 查看组织及数据库容量，组织只可停用 |
| 邮件维护 | 保存 SMTP 配置并测试；选择附件写草稿、发送，查询发送历史 |
| Redis 维护 | 配置与连接测试页签切换；保存配置后测试 PING 及带过期时间的键读写 |
| 定时任务维护 | 新建 Cron 任务，时区默认 +8，任务组可重复；立即执行及查看日志 |
| 日志审计 | 查询登录、操作、业务审计、异常及任务运行日志 |
| 代码生成 | 启用配置后平台管理员使用，新增表定义、预览源码、生成并查看历史 |

邮件、Redis、任务在「配置与功能」菜单，凭据留空保留原值；密码不回显。普通角色需先分配页面及动作权限。接口和实现限制见后端 README。

## 统一交互

- 查询默认常用字段，可切换且不重复；文本支持包含、等于、不包含、集合，日期支持区间和快捷选择，布尔及数值使用等于。只保存字段偏好，不保存查询值；列表、列筛选与导出共用条件。
- 列表居中、列间边框、宽度填满；弹窗可拖动，表单标签与输入同行，双列对齐，备注独占一行。单页面名称使用「维护」。
- DorpSelect 显示名称、绑定编码，支持搜索及精确回显；reference 关联绑定 ID。来源资源需 read 或 dorp 权限。
- 导入先下载模板、预览并匹配列；按编码更新或新增，无编码表仅新增，整批失败回滚，不导入 ID。

## 代码生成

支持单表和主子表。填写表名、中文名称和字段，或导入 [Markdown 模板](public/templates/code-generator.md)；字段类型为 NAME、DATE、INT、DECIMAL、BOOL。非空且无默认值的字段必须填写，支持默认值和索引。

生成菜单时通过级联选择上级菜单；关闭后只生成代码。结果包括后端模块及前端页面、路由和词典，保留历史快照，不覆盖已有文件或修改已有表。重新加载后端源码后，给角色分配新权限。

配置概览见 [前端配置说明](../前端配置说明.png)，上线核对见 [第一版发布检查](../第一版发布检查.md)。多组织查询由浏览器合并，深分页成本较高。

Redis 维护包含配置 连接测试和连接历史三个页签 手动连接测试记录保存在组织库 log_redis_connection 包含测试时间 操作人 目标 结果及耗时 历史支持统一字段查询和分页 接口 GET /api/redis/history 使用 redis:test 权限 新表需通过现有结构同步流程创建

## 前后端对应

前端 views 按页面模块组织 后端 Models/Entities 按数据职责分模块 二者通过接口连接 不要求页面与实体一一对应 后端模型目录见 api README

Redis 维护统一为配置 连接测试 连接历史三个页签 连接历史使用统一字段查询和分页 邮件采用草稿箱 发送历史 邮件配置页签 后端统一配置位于 api/appsettings.json 基础设施位于 api/Tools

后端 Models/Entities 和 Models/Dtos 均按业务模块分目录 前端新增模块沿用 views 模块目录及共享查询组件 目录与配置概览见根目录两张配置说明图

主页面列表统一保留底部分页区域 距视口底部约百分之五 空列表与长列表位置一致 数据仅在表格内滚动 任务运行日志排在日志审计菜单最后
