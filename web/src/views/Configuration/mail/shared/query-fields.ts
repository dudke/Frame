// 当前功能的查询字段与服务端允许查询的字段保持一致
import { queryField as field } from '@/components/common/resource/resource'
const created = field('createdAt', '创建时间', 'date')
export const mailDraftFields = [field('subject', '主题'), field('to', '收件人'), field('status', '状态', 'text', [{label:'草稿',value:'Draft'},{label:'发送失败',value:'Failed'}]), created, field('error', '错误说明')]
export const mailHistoryFields = [field('subject', '主题'), field('to', '收件人'), field('isSuccess', '发送结果', 'boolean'), field('createdAt', '发送时间', 'date'), field('result', '结果说明'), field('elapsedMilliseconds', '耗时', 'number')]
