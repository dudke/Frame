// 权限资源编码保持稳定 生成接口按完整业务路由定位
const routes = Object.values(import.meta.glob<{ default: { resource: string; path: string } }>(
  '../../views/**/*.route.json', { eager: true },
)).map(item => item.default)
export function resourceApiPath(resource: string) {
  return routes.find(item => item.resource === resource)?.path.replace(/^\//, '') || resource
}
