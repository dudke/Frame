// 当前功能的查询字段与服务端允许查询的字段保持一致
import { queryField as field } from '@/components/common/resource/resource'
export const redisHistoryFields = [field('host', '主机'), field('isSuccess', '连接结果', 'boolean'), field('createdAt', '测试时间', 'date'), field('actorName', '操作人'), field('port', '端口', 'number'), field('database', '数据库编号', 'number'), field('elapsedMilliseconds', '耗时', 'number')]
