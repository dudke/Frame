// 只复用当前页面的已加载数据 写入后按业务域失效 不缓存服务端授权
const versions = Object.create(null)
function scope(domain) {
  const profile = getApp().globalData.profile
  return profile ? profile.user.id + ':' + profile.organizationId + ':' + domain : ''
}
function changed(path) {
  const match = path.match(/^\/personal\/(notes|accounting)(?:\/|\?|$)/)
  if (match) { const key = scope(match[1]); versions[key] = (versions[key] || 0) + 1 }
}
async function show(page, domain, load) {
  const key = scope(domain), version = versions[key] || 0
  // 切换归属先等旧任务结束 再加载新数据
  if (page._visibleLoad) {
    if (page._visibleKey === key) return page._visibleLoad
    await page._visibleLoad
    return show(page, domain, load)
  }
  if (page.data.loading) return
  if (page._loadedKey === key && page._loadedVersion === version && Date.now() - page._loadedAt < 30000) return
  const pending = Promise.resolve().then(load).then(() => {
    if (key === scope(domain) && !page.data.error) { page._loadedKey = key; page._loadedVersion = version; page._loadedAt = Date.now() }
  }).finally(() => { if (page._visibleLoad === pending) page._visibleLoad = null })
  page._visibleLoad = pending
  page._visibleKey = key
  return pending
}
function rows(page, values, reset, extra) {
  const patch = Object.assign({}, extra)
  if (reset) patch.items = values
  else values.forEach((item, index) => { patch['items[' + (page.data.items.length + index) + ']'] = item })
  page.setData(patch)
}
module.exports = { changed, show, rows }
