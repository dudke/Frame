# Frame 微信小程序

原生微信小程序工程，微信开发者工具导入本目录即可。页面与 API 沿用 Web 端业务权限；个人数据归账号，共享内容由服务端校验关系与分享范围。

## 配置与发布

- `config.js` 的 `apiBaseUrl` 是正式版 HTTPS 接口地址，包含 `/api`。开发版在它为空时使用 `developmentApiBaseUrl`；体验版优先使用显式配置的 `trialApiBaseUrl`，未配置时使用 `apiBaseUrl`。当前开发与体验地址为 `http://8.134.213.31/api`，通过公网 Nginx 的 80 端口代理后端，无需公开后端容器的 8080 端口。本地开发可将 `developmentApiBaseUrl` 改为 `http://127.0.0.1:6661/api`。
- 体验版通过 HTTP/IP 联调需同时设置 `allowTrialHttp: true` 并在手机端开启调试模式、重新进入小程序；代码开关不能代替微信的域名校验设置。未开启手机调试的正常体验和正式发布仍使用微信后台允许的 HTTPS 域名。正式版不会读取开发/体验地址，也不会允许 HTTP。
- 登录页会区分接口不可达/HTTP 错误与服务端未启用微信登录，连接失败时可点击“重新连接”。公网接口返回 502 时，应检查后端部署和 Nginx 上游，不是修改微信 AppSecret 就能解决。
- 本地开发需要先启动后台 API，再用微信开发者工具导入本目录并编译。本机开发配置 `project.private.config.json` 关闭域名检查以连接本地 HTTP，这不改变正式发布的 HTTPS 和合法域名要求。真机调试时 `127.0.0.1` 指手机自身，需将开发地址改为电脑的局域网地址并允许后端监听该地址。
- 微信公众平台配置对应 HTTPS request、uploadFile 与 WSS socket 合法域名，反向代理允许 `/hubs/notifications` 的 WebSocket 升级。本工程附件通过 request 读取，不使用公开文件地址。
- 服务端配置环境变量 `Wechat__AppId`、`Wechat__AppSecret`；在微信后台具备手机号能力并完成隐私指引配置后，设置 `Wechat__PhoneLoginEnabled=true` 开启手机号授权登录。AppId 与 `project.config.json` 一致。AppSecret 只保存在服务端配置或密钥管理中。
- 微信绑定主库表 `auth_wechat_binding` 新增 `VerifiedPhoneHash` 和 `PhoneVerifiedAt`，已纳入现有 CodeFirst 实体发现与主库分类。部署前按项目既有数据库同步流程更新字段及手机号摘要索引；本次没有执行数据库同步。
- 未配置微信凭据时仍支持后台账号登录，微信入口隐藏。不自动创建后台账号或分配组织和菜单权限。
- 基础库使用支持 `chooseAvatar` 和昵称输入能力的版本，建议 3.0 以上。

## 工程 JSON 配置字段

微信工程 JSON 保持标准格式，不插入 `//` 注释；字段说明集中在此处。接口地址逐项注释见 `config.js`。修改项目配置后需让微信开发者工具重新读取，接口配置则随小程序代码重新上传后生效。

| 文件 / 字段 | 含义 |
| --- | --- |
| `project.config.json → appid` | 小程序 AppID，需与微信后台及服务端 `Wechat:AppId` 对应；不是 AppSecret。 |
| `compileType` | 工程类型，miniprogram 表示微信小程序。 |
| `setting.es6` | 开发者工具对 ES6 语法的转译开关。 |
| `setting.enhance` | 增强编译开关，交由开发者工具处理源码兼容。 |
| `setting.postcss` | 样式编译时启用 PostCSS 处理。 |
| `setting.minified` | 上传代码时启用压缩。 |
| `setting.uglifyFileName` | 是否混淆文件名。 |
| `setting.packNpmRelationList` | 手动打包 npm 的关联配置，空数组表示未配置关联。 |
| `setting.babelSetting.ignore` | Babel 编译忽略规则，空数组表示未额外忽略。 |
| `setting.babelSetting.disablePlugins` | 被禁用的 Babel 插件清单，空数组表示未额外禁用。 |
| `setting.babelSetting.outputPath` | Babel 编译输出位置配置，空字符串使用工具默认行为。 |
| `setting.useCompilerPlugins` | 是否使用开发者工具编译插件。 |
| `simulatorPluginLibVersion` | 模拟器插件版本记录，当前为空对象。 |
| `packOptions.ignore / include` | 上传打包时忽略或额外包含的文件规则，当前均为空数组。 |
| `editorSetting` | 开发者工具编辑器偏好，当前为空对象。 |
| `project.private.config.json → projectname` | 本机开发者工具中的工程名称，不是微信发布后的展示名称。 |
| `libVersion` | 本机模拟器使用的微信基础库版本，不是后端或小程序发布版本号。 |
| `setting.urlCheck` | 本机开发者工具是否检查合法域名；false 不代表能绕过体验版/正式版的平台限制。 |
| `setting.coverView` | 开发工具中的 cover-view 调试支持开关。 |
| `setting.lazyloadPlaceholderEnable` | 组件懒加载占位相关的开发工具开关。 |
| `setting.skylineRenderEnable` | 开发工具中的 Skyline 渲染开关。 |
| `setting.preloadBackgroundData` | 后台数据预拉取相关的开发工具开关。 |
| `setting.autoAudits` | 开发工具自动运行体验评分的开关。 |
| `setting.showShadowRootInWxmlPanel` | WXML 调试面板是否展示 Shadow Root。 |
| `setting.compileHotReLoad` | 修改源码后的编译热重载开关。 |
| `app.json → pages` | 注册的页面路由；每项对应页面的 index.js / index.wxml 等文件，首项是默认入口。 |
| `window.navigationBarTitleText` | 页面没有单独覆盖时采用的导航栏标题。 |
| `window.navigationBarBackgroundColor / navigationBarTextStyle` | 导航栏背景色与标题文字风格。 |
| `window.backgroundColor` | 页面窗口默认背景色。 |
| `tabBar.color / selectedColor / backgroundColor / borderStyle` | 底部标签栏文字、选中态、背景和边框样式。 |
| `tabBar.list[].pagePath / text` | 底部导航对应的已注册页面路由及标签文字。 |
| `tabBar.custom` | true 表示使用工程的 custom-tab-bar 实现。 |
| `style` | 小程序组件样式版本，当前为 v2。 |
| `sitemapLocation` | 小程序页面搜索收录规则文件的位置。 |
| `lazyCodeLoading` | 代码懒加载策略；requiredComponents 按页面需要加载组件。 |
| `pages/**/index.json → navigationBarTitleText` | 单个页面导航栏标题，覆盖 app.json 的默认值。 |
| `sitemap.json → desc` | 搜索收录配置的文字说明。 |
| `sitemap.json → rules[].action / page` | 搜索收录动作及页面范围；allow 与 * 表示允许所有页面被索引，不代表授予数据访问权限。 |

## 登录与进入流程

账号密码登录显式传 `clientType: mini-program`，微信登录固定归入小程序端。Web 与小程序各自保留会话，默认同账号每个端一个会话；启用“允许同端多处登录”后，同端可保留多个会话。修改密码、停用、撤权等安全操作仍按现有规则撤销会话。

本次新增 `auth_session.client_type`、`log_login_log.client_type`、操作日志客户端及正文流量字段，以及组织库 `log_request_daily` 的分端请求与流量累计字段。部署时需执行项目既有结构同步流程，本次没有操作数据库。升级前的会话按 Web 兼容处理，建议 Web 和小程序各重新登录一次。历史日志及请求总数没有推测分端归属。

Web 工作台在同一图中展示在线人数及 Web、小程序两端的登录与流量趋势，实时在线人数按端分别去重。小程序在前台连接现有认证 Hub 并每十五秒续期在线租约，进入后台关闭连接，断线沿用后端租约和重连宽限；有效登录令牌本身不计为在线。流量从新采集启用后累计，统计应用实际读取和写出的接口正文，不包含 HTTP 头、TLS 或压缩传输差异，也不将有效会话等同于实时在线。统计仍沿用工作台权限，客户端标识不授予任何业务权限。

1. 选择所属组织，使用后台账号密码或微信登录。
2. 手机号按钮使用微信授权代码，服务端交换手机号并验证 AppId 水印。已验证手机号唯一匹配有效账号时快捷登录；普通手填联系号码不能直接取得账号会话，首次需账号密码确认绑定。首次证明五分钟有效且绑定目标组织，拒绝重复账号或微信身份冲突。不新建账号、不增加组织权限。已绑定微信仍可通过 wx.login 登录，有效登录会话在冷启动时自动恢复。
3. 登录后第一次选择功能，可同时选择个人记账、每日便签、个人待办、在线聊天、共享空间和小游戏；可用入口按账号权限展示。
4. 默认自动加载上一次功能。关闭后，每次冷启动登录恢复完成后显示功能选择，可多选，空间顶部切换已选模块。
5. 开关及模块长期设置只位于“我的 → 设置 → 功能模块启用”。偏好按账号与组织隔离，切换功能记录最后使用项。
6. “我的 → 个人资料”中，用户主动选择微信头像及昵称后保存到后台资料；手机号按钮可将经微信验证的号码绑定到当前账号。微信身份登录不等于静默读取头像昵称。
7. “我的 → 设置”支持绑定当前微信、解除当前微信绑定、修改密码和退出登录。解绑软删除记录并撤销账号所有会话；修改密码沿用后台会话撤销逻辑。

## 业务入口

- 每日便签：列表与搜索、置顶筛选、新增编辑、Markdown 文本、便签本、移动便签、权限内的标签选择、多附件与历史快照。
- 个人记账：收入支出转账、UTC 日期时间、多币种、账户和分类选择、录入时新增账户分类、备注标签与 Markdown 文本、多附件、流水搜索筛选。
- 独立记账入口：月度概览、账户维护、分类与子分类、月预算、预算模板、预算历史、快捷记账模板与汇率维护。汇率展示明确报价方向。
- 删除调用现有软删除业务；编辑、移动与删除携带服务端版本。记账来源为 app，首次提交生成 UUID，失败重试复用相同请求内容和 clientRequestId。
- 功能与动作以后台 permissions 控制，服务端仍逐请求执行授权、归属与组织验证。只拥有某一独立子菜单时，不主动请求其他菜单的数据。
- 列表及预算历史按需分页。正文暂按 Markdown 源文本编辑和展示。文件预览取决于微信支持的格式，小程序不提供工作簿导入、导出和导入模板，网页端保持原有功能。私有附件预览缓存会在退出、会话失效及下次启动时清理。

- 个人待办：空间首页与列表新增入口、弹窗编辑任务和子任务、清单/状态/优先级与未来七天筛选、截止与提醒时间、到期提示及逾期红色背景、完成/重开、归档、软删除、完整详情与历史快照。待办和完成记录触底加载，支持下拉更新；完成记录支持标题搜索和完成/重开筛选，不再提供独立待办提醒中心。
- 在线聊天：消息列表展示头像、备注优先的名称、最近消息和未读角标，自动更新，长按会话置顶或隐藏。联系人支持按昵称/备注/账号筛选、完整账号查找与申请添加、处理申请、详情弹窗、私有备注、删除和屏蔽。前台每五秒增量读取消息，页面隐藏时停止轮询。
- 联系人备注与 Web 共用接口；平台库 `personal_chat_contact` 新增 `LowRemark`、`HighRemark` 字段，实体已纳入既有结构同步。发布前按原流程同步结构和菜单，并为需要编辑备注的角色分配 `chat-contacts:remark` 权限；本次未执行数据库或权限变更。
- 共享空间：邀请与解除关系、在一起日期、共同日历、纪念日、农历生日、日程确认、生理周期、心愿和礼物、胶囊封存/撤回、问答、共同清单、回忆册选取与内容查看、档案与提醒。分享级别、修订号、正文解锁及照片访问沿用现有接口校验。照片上传沿用后端限制，只用于心愿与胶囊。
- 小游戏：大厅、2048 滑动与合并动画、五子棋高/中/低三档人机、双人同屏和好友联机、记录分页筛选及软删除。新局默认人机中档，玩家执黑；已有存档保留原模式。棋盘即时响应，账号存档在后台串行同步并合并尚未发送的快照；失败暂停走棋，保留原幂等命令及最新进度供重试。离开页面时尝试排空保存，本次小程序进程内可接回失败的进度；退出小程序前应确认保存完成。规则版本及成绩接口与 Web 一致，五子棋新局保存棋谱。人机搜索分片并限制时长，离开页面取消；联机前台每三秒读取状态，落子即时预览后由服务器确认。
- 适配边界：共享日历采用日期范围事件列表，回忆册在日期范围内选取已有记录；聊天采用前台轮询。未搬入桌面端工作簿导入导出、打印及浏览器专属交互。

## 目录

业务目录直接沿用完整网页路由：小程序为 `app/pages/{完整路由}/index.*`，网页为 `web/src/views/{完整路由}/index.vue`，后端为 `api/Domains/{完整路由}/`。例如 `personal/notes/entries` 在三端使用相同目录后缀。便签和记账的列表、新增、编辑共用各自 entries 路由，使用 `mode=editor`、`id` 等参数进入编辑，不建立独立 editor 页面目录；编辑实现与维护页复用代码放在所属功能 shared 中，不保留旧路由。

登录入口为 `pages/login/index`，与网页 `/login` 同名，接口继续使用现有认证模块。资料入口为 `pages/personal/profile/index`。功能选择、我的和客户端设置属于小程序专属入口，不为其创建空的网页或后端目录。

- `pages/personal/notes/`：entries、notebooks、history 与所属功能 shared。
- `pages/personal/accounting/`：entries、overview、accounts、categories、currencies、templates 与所属功能 shared。
- `pages/personal/todos/`、`pages/personal/chat/`、`pages/personal/couple/`：与 Web 同路由的个人业务入口。
- `pages/games/`：lobby、twenty-forty-eight、gomoku、records。
- `services/`：会话、权限、请求、multipart、附件预览、待办/共享空间复用页面逻辑、游戏规则和联机交互。
- `pages/settings/modules/`：模块偏好与自动进入设置。

视觉参考腾讯 [WeUI WXSS](https://github.com/Tencent/weui-wxss) 的微信触控习惯，采用低饱和绿、暖色便签、卡片、胶囊与统一按钮样式；未引入外部组件依赖或复制库源码。

## 一对一实时通话

小程序和网页聊天共用 HTTPS 通话页 `/chat-call/index.html`。生产环境设置 `ChatCalls__PublicPageUrl` 为该页面的完整 HTTPS 地址，通过同域 `/api` 访问 Frame 后端。留空时隐藏通话入口。小程序需要在微信后台添加通话页的业务域名，真机验证内嵌页的麦克风、摄像头和播放权限。

媒体使用 WebRTC。跨网络联调时部署可公网访问的 TURN 服务，服务端设置 `ChatCalls__TurnUrl` 和 coturn 的 `ChatCalls__TurnSecret`（对应 `static-auth-secret`），可配 `ChatCalls__StunUrl`。TURN 密钥仅保存在服务端，由通话接口签发短期中继凭据。邀请只在在线的聊天页面提示，接受前不会建立媒体连接。通话信令留在单个 API 进程内，重启会结束现有通话，多实例需共享信令状态后再启用。

## 验证边界

本次仅做源码、路径、接口契约与权限的静态核对。没有编译、运行测试、启动服务、操作数据库或控制浏览器与微信开发者工具。上线前需要实际验证微信绑定登录、微信隐私授权配置、令牌刷新、组织权限、金额精度、附件与网络失败重试，以及真机布局。请勿将当前代码视为已经完成真机联调。
