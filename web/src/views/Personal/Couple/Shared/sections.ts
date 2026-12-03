// 共享空间菜单与页面使用同一份功能定义
export const coupleSections = [
  { section: 'home', resource: 'couple', title: '伴侣详情' },
  { section: 'calendar', resource: 'couple-calendar', title: '纪念与日程' },
  { section: 'anniversary', resource: 'couple-anniversary', title: '纪念日' },
  { section: 'birthday', resource: 'couple-birthday', title: '生日' },
  { section: 'event', resource: 'couple-event', title: '日程安排' },
  { section: 'pregnancy', resource: 'couple-pregnancy', title: '孕期记录' },
  { section: 'period', resource: 'couple-period', title: '生理周期' },
  { section: 'wish', resource: 'couple-wish', title: '共同心愿' },
  { section: 'gift', resource: 'couple-gift', title: '惊喜与礼物计划' },
  { section: 'capsule', resource: 'couple-capsule', title: '时间胶囊' },
  { section: 'question', resource: 'couple-question', title: '自由问答' },
  { section: 'checklist', resource: 'couple-checklist', title: '共同清单' },
  { section: 'album', resource: 'couple-album', title: '回忆册' },
  { section: 'profile', resource: 'couple-profile', title: '个人档案' },
  { section: 'reminders', resource: 'couple-reminders', title: '提醒中心' },
] as const

// 合并只改变展示入口 子功能编码与按钮授权保持独立
export const coupleGroups = [
  { section: 'calendar', title: '纪念与日程', sections: ['calendar','anniversary','birthday','event'] },
  { section: 'plans', title: '心愿与礼物', sections: ['wish','gift','checklist'] },
  { section: 'profile', title: '个人档案', sections: ['profile'] },
] as const
export function coupleGroup(section:string) {
  return coupleGroups.find(group => (group.sections as readonly string[]).includes(section))
}
export function couplePath(section:string) {
  const group=coupleGroup(section)
  return '/personal/couple/'+(group?.section||section)+(group?'?tab='+section:'')
}
