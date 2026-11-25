// 仅隐藏小程序的宠物入口；历史数据和已有流水不作删除。
function visible(items) {
  const hidden = items.filter(item => !item.parentId && /宠物/.test(item.name)).map(item => item.id)
  return items.filter(item => hidden.indexOf(item.id) < 0 && hidden.indexOf(item.parentId) < 0 && !/宠物/.test(item.name))
}
function groups(items, expanded) {
  return ['expense', 'income'].map(kind => ({ kind, name: kind === 'expense' ? '支出分类' : '收入分类', roots: items.filter(item => item.kind === kind && !item.parentId).map(root => Object.assign({}, root, { expanded: !!expanded[root.id], children: items.filter(item => item.parentId === root.id) })) }))
}
module.exports = { visible, groups }
