// 与后端联系方式规则一致 手机号接受大陆号码和可选国际区号
export const phonePattern = /^(?:\+86)?1[3-9]\d{9}$/
// 邮箱必须包含完整域名 且不允许空格或重复分隔符
export const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
