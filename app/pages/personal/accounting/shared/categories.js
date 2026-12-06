function groups(items, expanded) {
  return ['expense', 'income'].map(kind => ({ kind, name: kind === 'expense' ? '支出分类' : '收入分类', roots: items.filter(item => item.kind === kind && !item.parentId).map(root => Object.assign({}, root, { expanded: !!expanded[root.id], children: items.filter(item => item.parentId === root.id) })) }))
}
module.exports = { groups }
