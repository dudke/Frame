// 集成模块集中声明查询字段 与服务端实体字段白名单对应 复用统一查询交互
import type { FieldDefinition } from '@/api/admin'
const field = (key: string, label: string, type: FieldDefinition['type'] = 'text', choices?: FieldDefinition['choices']): FieldDefinition =>
  ({ key, label, type, searchable: true, importable: false, ...(choices ? { choices } : {}) })
const created = field('createdAt', '创建时间', 'date')
export const mailDraftFields = [field('subject', '主题'), field('to', '收件人'), field('status', '状态', 'text', [{label:'草稿',value:'Draft'},{label:'发送失败',value:'Failed'}]), created, field('error', '错误说明')]
export const mailHistoryFields = [field('subject', '主题'), field('to', '收件人'), field('isSuccess', '发送结果', 'boolean'), field('createdAt', '发送时间', 'date'), field('result', '结果说明'), field('elapsedMilliseconds', '耗时', 'number')]
export const jobFields = [field('name', '任务名称'), field('code', '任务编码'), field('taskGroup', '任务组'), field('enabled', '启用状态', 'boolean'), field('cron', 'Cron'), field('timeZone', '时区'), created, field('task', '处理器', 'text', [{label:'心跳事件',value:'heartbeat'},{label:'发送邮件',value:'email'},{label:'Webhook',value:'webhook'}])]
export const jobLogFields = [field('jobName', '任务名称'), field('status', '运行结果', 'text', [{label:'运行中',value:'Running'},{label:'成功',value:'Success'},{label:'失败',value:'Failed'}]), field('createdAt', '开始时间', 'date'), field('completedAt', '结束时间', 'date'), field('trigger', '触发方式', 'text', [{label:'手动执行',value:'Manual'},{label:'定时执行',value:'Cron'}]), field('result', '运行日志'), field('elapsedMilliseconds', '耗时', 'number')]

export const redisHistoryFields = [field('host', '主机'), field('isSuccess', '连接结果', 'boolean'), field('createdAt', '测试时间', 'date'), field('actorName', '操作人'), field('port', '端口', 'number'), field('database', '数据库编号', 'number'), field('elapsedMilliseconds', '耗时', 'number')]
