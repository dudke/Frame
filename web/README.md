# Frame 前端通用架构

Vue、TypeScript、Vite 管理框架，暂不新增具体业务。开发要求见 [开发规范](../开发规范README.md)，发布和验证结果见 [根目录说明](../文件与发布说明.md)，数据边界见 [后端说明](../api/README.md)。

## web 根目录

| 文件或目录 | 用途 |
| --- | --- |
| package.json | npm 命令、依赖与 Node 版本要求 |
| package-lock.json | 锁定依赖，供 npm ci 重现安装 |
| vite.config.ts | 开发端口、接口和 WebSocket 代理、插件、别名、图表资源拆分 |
| tsconfig.json | TypeScript 项目引用入口 |
| tsconfig.app.json | 页面源码类型配置 |
| tsconfig.node.json | Vite 等工具脚本的类型配置 |
| env.d.ts | Vite 环境类型声明 |
| .env.example、可选 .env | 前端环境示例与本机覆盖，不得写后端密码或密钥 |
| .oxfmtrc.json | 代码格式规则 |
| index.html | HTML 入口 |
| src/ | 页面、组件、路由、请求、状态和翻译 |
| public/ | 原样发布的静态资源及生成器 Markdown 模板 |
| scripts/verify-infrastructure.mjs | 通知、字典、配置、权限及组织隔离回归 |
| scripts/verify-framework.mjs | 并发提交、安全策略、Excel、文件存储、在线生命周期回归 |
| node_modules/ | 安装生成的依赖，不提交 |
| dist/ | 可重建发布产物，不提交 |
| README.md、前端配置说明.png | 使用说明与目录概览图 |

| src 内位置 | 用途 |
| --- | --- |
| main.ts、App.vue | 应用挂载与根组件 |
| router/、modules/navigation.ts | 路由、导航分组和页面入口 |
| modules/ | 模块字段、查询和动作权限 |
| views/ | 登录、工作台及各管理域页面 |
| components/common/ | 通用列表、表单、条件、Excel、下拉、授权及 UI |
| views/dashboard/shared/ | 在线、服务器、基础服务及告警组件 |
| api/ | HTTP、令牌刷新、错误、组织上下文和领域接口 |
| stores/ | 身份、权限和界面状态 |
| layouts/ | 导航与后台布局 |
| i18n.ts、locales/ | 中英文界面；业务数据不翻译 |
| styles.css | 通用布局与样式 |

页面优先复用 ResourceList、useResourceList、useResourceColumns、FieldQuery。公共组件只放通用能力；不为假设业务建立空页面、额外备份或兼容代码。

## 开发

```powershell
npm ci
npm run dev
```

在 web 目录执行，默认 http://localhost:6660，开发代理 http://localhost:6661。端口被占用时直接报错。临时改端口可执行 `npm run dev -- --port 7000`；后端端口变化时同步修改 API_PROXY_TARGET，可放在 web/.env。VITE_API_BASE_URL 是浏览器可见参数，不能填写秘密。

## 构建与发布

| 命令 | 作用 |
| --- | --- |
| npm run dev | 启动开发服务，进程结束即停止 |
| npm run build | 类型检查并构建 dist，不启动网站服务 |
| npm run preview | 临时预览已有 dist，以终端显示地址为准 |
| npm run deploy | 构建并发布到当前 Docker 上下文的现有 nginx 容器 |
| npm run format | 格式化 src |

npm run deploy 内部调用 docker/publish.ps1，需要现有 PowerShell 7 和 Docker。部署文件全部集中在根目录 docker/；前端命令不重建后端，也不创建原有基础服务容器。

发布默认同源 /api，/api 和 /hubs 经 Nginx 转发到 backend:8080。网页默认宿主机入口 http://127.0.0.1:8080；实际查看 `docker port nginx 80`。开发 Vite 端口与 Nginx 端口互不影响。

手动发布时，将 dist **内部内容**复制到 `/usr/share/nginx/html/`，先资源、后 index.html。静态文件更新通常无需重启，Nginx 配置修改后需校验和重载。当前直接复制容器文件，删除重建容器后需要重新发布。

## 工作台与性能

工作台保留运行概况、服务器监控、实时在线人数及趋势、请求和登录趋势、基础服务、异常与慢接口。大项始终展开，仅账号名单、慢接口和最近异常明细可折叠；在线趋势图与趋势表可切换。

卡片使用统一圆角、配色、间距和窄屏布局。图表模块按需加载，ECharts、渲染器和 tslib 辅助代码拆为可缓存资源，避免页面与渲染器形成循环依赖。后台连接正常时复用15秒心跳校验会话；断线时恢复 HTTP 会话检查，避免重复轮询。

回归脚本只可连接独立数据库的测试服务，会创建组织和账号。具体命令和本次实测结果见根目录说明。
