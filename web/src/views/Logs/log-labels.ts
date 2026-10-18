import { t } from '@/i18n'
import type { Column } from '@/components/common/resource/resource'
import { modules } from '@/modules/navigation'
export const auditModuleLabels: Record<string, string> = {
  config:'系统配置', dictionary:'字典', mail:'邮件维护', redis:'Redis维护', 'scheduled-jobs':'定时任务维护',
}
export const auditActionLabels: Record<string, string> = {
  'config:save':'维护系统配置','dictionary:save':'维护字典','dictionary:delete':'删除字典',
  'mail:configure':'配置邮件','redis:configure':'配置Redis','scheduled-jobs:create':'新增定时任务',
  'scheduled-jobs:update':'修改定时任务','scheduled-jobs:trigger':'立即执行','scheduled-jobs:delete':'删除定时任务',
}
export const moduleLabels: Record<string, string> = {
  Auth: '登录认证', Sessions: '登录会话管理', Users: '用户维护', Roles: '角色维护', Menus: '菜单维护',
  Organizations: '组织维护', Positions: '岗位维护', Departments: '部门维护', OrganizationMembers: '组织成员维护',
  CodeGenerator: '代码生成', Files: '文件存储', Notifications: '站内通知', InfrastructureMessaging: '邮件与Webhook',
  SystemInfrastructure: '系统配置与字典', ScheduledJobs: '定时任务维护', OperationLogs: '操作审计', LoginLogs: '上线记录',
  MailAdmin: '邮件维护', RedisAdmin: 'Redis维护', JobAdmin: '定时任务维护', Dashboard: '工作台',
}
for (const module of modules) {
  const controller = module.resource.split('-').map(word => word[0]!.toUpperCase()+word.slice(1)).join('')
  moduleLabels[controller] ||= module.title
}
export const operationLabels: Record<string, string> = {
  Create: '新增', CreateAsync: '新增', Update: '修改', UpdateAsync: '修改', Delete: '删除', DeleteAsync: '删除',
  Import: '导入', ImportAsync: '导入', Export: '导出', ExportAsync: '导出', Login: '登录', LoginAsync: '登录',
  Logout: '退出登录', LogoutAsync: '退出登录', Refresh: '延长登录有效期', RefreshAsync: '延长登录有效期',
  ResetPassword: '重置密码', ResetPasswordAsync: '重置密码', ChangePassword: '修改密码', ChangePasswordAsync: '修改密码',
  AssignRoles: '分配角色', AssignRolesAsync: '分配角色', AssignMenus: '分配菜单', AssignMenusAsync: '分配菜单',
  SaveConfig: '保存配置', SaveDictionary: '保存字典', DeleteDictionary: '删除字典', Next: '生成流水号',
  Send: '发送', Read: '标记已读', Email: '发送邮件', Webhook: '发送Webhook', Upload: '上传文件',
  Generate: '生成代码', GenerateAsync: '生成代码', Preview: '预览代码', PreviewAsync: '预览代码',
  Save: '保存', SaveDraft: '保存草稿', SendDraft: '发送邮件', Test: '测试连接', Write: '写入测试',
  Trigger: '立即执行', Pause: '停用任务',
  Page: '分页查询', PageAsync: '分页查询', Get: '查询详情', GetAsync: '查询详情', Fields: '查询字段',
  List: '查询列表', Tree: '查询层级', TreeAsync: '查询层级', Config: '读取配置', Drafts: '查询草稿',
  Profile: '读取本人资料', ProfileAsync: '读取本人资料', Register: '注册', RegisterAsync: '注册',
  SelectOrganization: '选择组织', SelectOrganizationAsync: '选择组织', Revoke: '退出登录', RevokeAsync: '退出登录',
  SaveConfigAsync: '保存配置', TestAsync: '测试连接', GenerateCode: '生成代码',
  GetRoles: '查询角色', GetRolesAsync: '查询角色', SetRoles: '分配角色', SetRolesAsync: '分配角色',
  GetMenus: '查询菜单', GetMenusAsync: '查询菜单', SetMenus: '分配菜单', SetMenusAsync: '分配菜单',
  History: '查询历史', HistoryAsync: '查询历史', HistoryDetail: '查询历史详情', HistoryDetailAsync: '查询历史详情',
  Options: '读取选项', OptionsAsync: '读取选项', Me: '读取本人资料', MeAsync: '读取本人资料',
  Template: '下载模板', TemplateAsync: '下载模板', Download: '下载文件', Configs: '查询系统配置', Dictionary: '查询字典',
  Organizations: '查询可用组织', OrganizationsAsync: '查询可用组织', ManagedOrganizations: '查询维护组织', ManagedOrganizationsAsync: '查询维护组织',
  RegistrationSettings: '读取注册设置', Settings: '读取设置', Overview: '查询工作台', OverviewAsync: '查询工作台',
  Roles: '查询角色', RolesAsync: '查询角色', Status: '查询状态', StatusAsync: '查询状态', System: '查询系统状态', SystemAsync: '查询系统状态',
  Message: '查询邮件详情', Logs: '查询任务日志', ReadValue: '读取测试值', WriteValue: '写入测试值',
}
export const statusLabels: Record<string, string> = {
  200: '成功', 201: '创建成功', 202: '已接受', 204: '成功（无正文）', 400: '参数错误', 401: '尚未登录或登录已过期',
  403: '无权限', 404: '不存在', 405: '不支持该操作', 409: '数据冲突', 413: '文件过大', 429: '请求过于频繁',
  500: '服务器异常', 502: '网关异常', 503: '服务不可用', 504: '网关超时',
}
export const logChoices = (values: Record<string, string>) => Object.entries(values).map(([value, label]) => ({ value, label }))

/**
 * 统一翻译日志模块 操作与状态 保留未知业务值
 * @param value 日志字段值
 * @param column 当前列定义
 * @returns 统一显示文本或交由公共列表处理
 */
export function formatLogValue(value:unknown,column:Column):string|undefined {
  const text=String(value)
  if(column.key==='module')return t(auditModuleLabels[text]||moduleLabels[text]||text)
  if(column.key==='action')return t(auditActionLabels[text]||operationLabels[text]||text)
  if(column.key==='statusCode')return text+'（'+t(statusLabels[text]||'其他状态')+'）'
}
