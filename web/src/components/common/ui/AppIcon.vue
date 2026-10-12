<!-- 统一 SVG 图标及尺寸。 -->
<script setup lang="ts">
withDefaults(
  defineProps<{ name: string; size?: number; active?: boolean; strokeWidth?: number }>(),
  { size: 20, strokeWidth: 1.7 },
)
const paths: Record<string, string> = {
  home: 'M3 10.5 12 3l9 7.5M5 9v12h5v-7h4v7h5V9',
  disk: 'M5 3h14l3 14v4H2v-4L5 3zM2 17h20M16 19h2',
  activity: 'M2 12h5l3-8 4 16 3-8h5',
  users:
    'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8m7-7a4 4 0 0 1 0 8m6 9v-2a4 4 0 0 0-3-3.87',
  roles: 'M12 3 3 7v6c0 5 9 9 9 9s9-4 9-9V7L12 3Zm-4 9 3 3 5-6',
  permissions: 'M8 11V7a4 4 0 0 1 8 0v4M5 11h14v10H5zM12 15v2',
  menus: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  organizations: 'M9 3h6v5H9zM2 16h6v5H2zM16 16h6v5h-6zM12 8v4M5 16v-4h14v4',
  departments: 'M9 3h6v5H9zM2 16h6v5H2zM16 16h6v5h-6zM12 8v4M5 16v-4h14v4',
  positions: 'M9 6V3h6v3M3 6h18v15H3zM3 11l9 3 9-3M12 11v5',
  logs: 'M6 3h12v18H6zM9 7h6M9 11h6M9 15h4',
  search: 'M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16m6-2 5 5',
  filter: 'M3 4h18l-7 8v7l-4 2v-9z',
  edit: 'm15 4 5 5M4 16 16 4l4 4L8 20H4z',
  delete: 'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7',
  code: 'm8 6-6 6 6 6m8-12 6 6-6 6M14 3l-4 18',
  equals: 'M5 9h14M5 15h14',
  excludes: 'M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16m6-2 5 5M3 3l18 18',
  multiple: 'M9 6h12M9 12h12M9 18h12M3 6l1 1 2-2M3 12l1 1 2-2M3 18l1 1 2-2',
  calendar: 'M4 5h16v16H4zM8 3v4M16 3v4M4 10h16M8 14h2M14 14h2M8 17h2',
  plus: 'M12 5v14M5 12h14',
  refresh: 'M20 7v5h-5M4 17v-5h5M5.6 8a7 7 0 0 1 11.5-3L20 8M4 16l2.9 3A7 7 0 0 0 18.4 16',
  download: 'M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5',
  upload: 'M12 16V4m-5 5 5-5 5 5M4 16v5h16v-5',
  menu: 'M3 6h18M3 12h18M3 18h18',
  'sidebar-collapse': 'M3 3h18v18H3zM8 3v18m8-13-4 4 4 4',
  'sidebar-expand': 'M3 3h18v18H3zM8 3v18m5-13 4 4-4 4',
  arrow: 'm9 5 7 7-7 7',
  chevron: 'm6 9 6 6 6-6',
  logout: 'M9 4H4v16h5M9 12h12m-5-5 5 5-5 5',
  key: 'M8 14a5 5 0 1 0 0-10 5 5 0 0 0 0 10m4-1 8 8 3-3-3-3-3 3',
  check: 'm5 12 4 4L19 6',
  close: 'm6 6 12 12M18 6 6 18',
  settings:
    'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8M12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10 2 2M19 5l-2 2M7 17l-2 2',
}
</script>
<template>
  <svg
    :width="size"
    :height="size"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    :stroke-width="strokeWidth"
    :style="{ color: active ? 'var(--el-color-primary)' : undefined }"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
  >
    <path :d="paths[name] || paths.logs" />
  </svg>
</template>
