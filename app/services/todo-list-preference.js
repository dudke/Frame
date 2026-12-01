function storageKey() {
  const id = getApp().globalData.profile?.user?.id
  return id ? "frame.todos.defaultList." + id : ""
}

function getDefault() {
  const key = storageKey()
  const id = key ? wx.getStorageSync(key) : ""
  return /^\d+$/.test(id) ? String(id) : ""
}

function setDefault(id) {
  const key = storageKey()
  if (!key) return
  if (id) wx.setStorageSync(key, String(id))
  else wx.removeStorageSync(key)
}

module.exports = { getDefault, setDefault }
