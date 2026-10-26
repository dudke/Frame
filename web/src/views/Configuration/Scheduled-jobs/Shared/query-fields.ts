// 当前功能的查询字段与服务端允许查询的字段保持一致
import { queryField as field } from '@/components/Common/Resource/resource'
const created = field('createdAt', '创建时间', 'date')
export const jobFields = [field('name', '任务名称'), field('code', '任务编码'), field('taskGroup', '任务组'), field('enabled', '启用状态', 'boolean'), field('cron', 'Cron'), field('timeZone', '时区'), created, field('task', '处理器', 'text', [{label:'心跳事件',value:'heartbeat'},{label:'发送邮件',value:'email'},{label:'Webhook',value:'webhook'}])]
export const jobLogFields = [field('jobName', '任务名称'), field('status', '运行结果', 'text', [{label:'运行中',value:'Running'},{label:'成功',value:'Success'},{label:'失败',value:'Failed'}]), field('createdAt', '开始时间', 'date'), field('completedAt', '结束时间', 'date'), field('trigger', '触发方式', 'text', [{label:'手动执行',value:'Manual'},{label:'定时执行',value:'Cron'}]), field('result', '运行日志'), field('elapsedMilliseconds', '耗时', 'number')]
