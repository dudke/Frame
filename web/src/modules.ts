// 每个业务模块独立维护字段 查询 列表及授权配置
import type { Module } from './module-common'
export type { Choice, Field, Column, Assignment, Module } from './module-common'
const builtin = Object.values(
  import.meta.glob<{ default: Module }>('./modules/*.ts', { eager: true }),
).map((item) => item.default)
const generated = Object.values(
  import.meta.glob<{ default: Module }>('./generated/*.ts', { eager: true }),
).map((item) => ({ ...item.default, generated: true }))
export const modules: Module[] = [...builtin, ...generated]
export const moduleByResource = (resource: string) =>
  modules.find((item) => item.resource === resource)
