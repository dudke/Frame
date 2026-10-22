// 共享空间菜单与页面使用同一份功能定义
export const coupleSections = [
  { section: 'home', resource: 'couple', title: '空间概览' },
  { section: 'calendar', resource: 'couple-calendar', title: '月历总览' },
  { section: 'anniversary', resource: 'couple-anniversary', title: '纪念日' },
  { section: 'birthday', resource: 'couple-birthday', title: '生日' },
  { section: 'event', resource: 'couple-event', title: '日程安排' },
  { section: 'period', resource: 'couple-period', title: '生理周期' },
  { section: 'wish', resource: 'couple-wish', title: '共同心愿' },
  { section: 'gift', resource: 'couple-gift', title: '惊喜与礼物计划' },
  { section: 'capsule', resource: 'couple-capsule', title: '时间胶囊' },
  { section: 'question', resource: 'couple-question', title: '情侣问答' },
  { section: 'checklist', resource: 'couple-checklist', title: '共同清单' },
  { section: 'album', resource: 'couple-album', title: '回忆册' },
  { section: 'profile', resource: 'couple-profile', title: '本人共享档案' },
  { section: 'reminders', resource: 'couple-reminders', title: '提醒中心' },
] as const

// 合并只改变展示入口 子功能编码与按钮授权保持独立
export const coupleGroups = [
  { section: 'calendar', title: '共同日历', sections: ['calendar','anniversary','birthday','event'] },
  { section: 'plans', title: '共同计划', sections: ['wish','checklist','gift'] },
  { section: 'profile', title: '共享档案', sections: ['profile'] },
] as const
export function coupleGroup(section:string) {
  return coupleGroups.find(group => (group.sections as readonly string[]).includes(section))
}
export function couplePath(section:string) {
  const group=coupleGroup(section)
  return '/personal/couple/'+(group?.section||section)+(group?'?tab='+section:'')
}
