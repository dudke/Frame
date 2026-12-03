<!-- 统一 SVG 图标及尺寸。 -->
<script setup lang="ts">
withDefaults(
  defineProps<{ name: string; size?: number; active?: boolean; strokeWidth?: number }>(),
  { size: 20, strokeWidth: 1.7 },
)
const paths: Record<string, string> = {
"personal":"M12 3a4 4 0 1 0 0 8 4 4 0 0 0 0-8M4 21v-2a8 8 0 0 1 16 0v2",
"notes-group":"M3 5h7l2 3h9v13H3zM8 12h8M8 16h5",
"accounting-group":"M4 4h16v16H4zM4 10h16M10 4v16M14 14h3M14 17h3",
"shared-space":"M8 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6M16 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6M2 18v-4c0-4 8-4 8 0v4M14 18v-4c0-4 8-4 8 0v4M7 21h10",
"games":"M7 8h10a5 5 0 0 1 5 5l-1 5c-.4 2-2 2-4-1H7c-2 3-4 3-4 1l-1-5a5 5 0 0 1 5-5M7 11v5M4.5 13.5h5M16 12h.01M19 15h.01",
"games-lobby":"M3 10 12 3l9 7M5 9v12h14V9M9 21v-7h6v7M10 7h4",
"games-twenty-forty-eight":"M3 3h8v8H3zM14 3h7v8h-7zM3 14h8v7H3zM14 14h7v7h-7zM6 6h2v2H6M17 6h1v2M6 17h2M17 17h1",
"games-gomoku":"M4 2v20M12 2v20M20 2v20M2 4h20M2 12h20M2 20h20M4 4h.01M12 12a3 3 0 1 0 0 .01M20 20h.01",
"games-records":"M4 3h12l4 4v14H4zM16 3v5h4M8 11l2 2 5-4M8 17h8",
"chat-group":"M3 3h18v13h-9l-6 5v-5H3zM7 8h10M7 12h6",
"chat-messages":"M3 5h15v11H8l-5 4V5zM18 9h3v12l-5-3h-4",
"chat-contacts":"M4 3h15v18H4zM2 7h4M2 12h4M2 17h4M12 6a3 3 0 1 0 0 6 3 3 0 0 0 0-6M8 18c0-5 8-5 8 0",
"todos-group":"M6 4h12v17H3V4h3M8 2h8v4H8zM7 11l2 2 5-5M7 17h8",
"todos-tasks":"M8 5h13M8 12h13M8 19h13M2 5l1 1 3-3M2 12l1 1 3-3M2 19l1 1 3-3",
"todos-lists":"M3 4h18v16H3zM3 9h18M8 9v11M12 13h5M12 17h5",
"todos-archive":"M3 4h18v5H3zM5 9v11h14V9M10 13h4",
"todos-sharing":"M8 12h8M6 14a4 4 0 1 0 0 8M18 14a4 4 0 1 1 0 8M6 10a4 4 0 1 0 0-8M18 10a4 4 0 1 1 0-8",
"todos-history":"M3 11a9 9 0 1 1 2 7M3 4v7h7M9 13l2 2 5-6",
"couple":"M12 21 3 12C-3 4 8-1 12 7c4-8 15-3 9 5l-9 9z",
"couple-calendar":"M3 5h18v16H3zM7 2v6M17 2v6M3 10h18M8 14l2 2 4-3M16 17h2",
"couple-anniversary":"M4 6h16v15H4zM8 3v5M16 3v5M4 10h16M12 18l-4-4c-2-3 3-4 4-1 1-3 6-2 4 1z",
"couple-birthday":"M3 12h18v9H3zM3 15c3 4 6-4 9 0s6-4 9 0M7 12V8M12 12V7M17 12V8M7 5v1M12 3v2M17 5v1",
"couple-event":"M4 5h16v16H4zM8 2v6M16 2v6M4 10h16M8 14h8M8 18h5",
"couple-pregnancy":"M12 21 3 12C-3 4 8-1 12 7c4-8 15-3 9 5l-9 9zM9 12h6M12 9v6",
"couple-period":"M12 2C9 7 5 10 5 15a7 7 0 0 0 14 0c0-5-4-8-7-13M9 16c0 2 2 3 4 3",
"couple-wish":"m12 2 3 6 7 1-5 5 1 8-6-4-6 4 1-8-5-5 7-1 3-6z",
"couple-gift":"M3 9h18v4H3zM5 13v8h14v-8M12 9v12M12 9C3 9 4 1 8 3l4 6c9 0 8-8 4-6l-4 6",
"couple-capsule":"M3 16 16 3a5 5 0 0 1 7 7L10 23a5 5 0 0 1-7-7M8 11l7 7M12 7l5 5",
"couple-question":"M4 4h16v13h-8l-6 4v-4H4zM9 8a3 3 0 1 1 4 3v1M12 14h.01",
"couple-checklist":"M4 3h16v18H4zM7 8l1 1 2-2M13 8h4M7 14l1 1 2-2M13 14h4M7 18h10",
"couple-album":"M3 4h18v16H3zM6 17l5-6 3 4 2-2 3 4M7 8h.01M5 23h14",
"couple-profile":"M3 4h18v16H3zM8 8a2 2 0 1 0 0 4 2 2 0 0 0 0-4M5 17c0-4 6-4 6 0M14 9h4M14 13h4M14 17h3",
"couple-reminders":"M6 9a6 6 0 0 1 12 0v6l3 3H3l3-3V9M9 21h6M3 4 1 8M21 4l2 4",
"organization-applications":"M4 3h11l5 5v13H4zM15 3v5h5M8 11h8M8 16h5M12 13v6",
"language-resources":"M3 4h12M8 2v4M5 8l8 9M13 6c0 7-5 11-10 12M14 22l4-11 4 11M16 18h4",
"accounting":"M5 2h14v20l-3-2-4 2-4-2-3 2V2M8 6h8M8 10h5M8 14h8M8 17h4",

  reset:'M3 15 13 4l8 8-9 9H7l-4-4v-2zM8 10l8 8M12 21h9',
  back:'M10 5 3 12l7 7M3 12h12a6 6 0 0 1 6 6',
  restart:'M4 4v7h7M4 11a8 8 0 1 1 2 8',
  'folder-up':'M3 7h18v14H3zM3 7V3h7l3 4M12 18V10M8 14l4-4 4 4',
  play:'M7 3l14 9-14 9V3z',pause:'M6 4h4v16H6zM14 4h4v16h-4z',trophy:'M7 3h10v6a5 5 0 0 1-10 0V3zM7 5H3v3a4 4 0 0 0 4 4M17 5h4v3a4 4 0 0 1-4 4M12 14v5M7 21h10',
  'service-files':'M3 7h18v14H3zM3 7V3h7l3 4',
  folder:'M3 7h18v14H3zM3 7V3h7l3 4',
  notebooks:'M4 3h15v18H4zM7 3v18M11 7h5M11 11h5',
  'note-history':'M3 10a9 9 0 1 1 1 8M3 4v6h6M12 7v5l3 2',

  'accounting-overview':'M3 3h8v8H3zM15 3h6v5h-6zM3 15h8v6H3zM15 12h6v9h-6z',
  'accounting-accounts':'M3 6h18v14H3zM3 6l14-3v3M15 11h6v5h-6zM17 13h1',
  'accounting-categories':'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 17h6M17 14v6',
  'accounting-currencies':'M12 3v18M16 7h-6a3 3 0 0 0 0 6h4a3 3 0 0 1 0 6H7',
  'accounting-templates':'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z',
  'arrow-down':'M12 4v16M6 14l6 6 6-6',
  'arrow-up':'M12 20V4M6 10l6-6 6 6',
  transfer:'M3 7h17M15 2l5 5-5 5M21 17H4M9 12l-5 5 5 5',
  camera:'M3 6h4l2-3h6l2 3h4v15H3zM8 13a4 4 0 1 0 8 0 4 4 0 0 0-8 0',
  microphone:'M9 5a3 3 0 0 1 6 0v7a3 3 0 0 1-6 0zM5 11v1a7 7 0 0 0 14 0v-1M12 19v3M8 22h8',
  image:'M3 4h18v16H3zM3 17l5-5 4 4 3-3 6 6M15 8h.01',
  phone:'M5 3h4l2 5-3 2a13 13 0 0 0 6 6l2-3 5 2v4a2 2 0 0 1-2 2C10 21 3 14 3 5a2 2 0 0 1 2-2z',
  'video-call':'M3 6h13v12H3zM16 10l5-3v10l-5-3',
  attachment:'M8 12l7-7a4 4 0 0 1 6 6L10 22a6 6 0 0 1-8-8L13 3M6 16l10-10',

  'greater-equal':'M6 4l12 6-12 6M6 21h12',
  'less-equal':'M18 4L6 10l12 6M6 21h12',
  rabbitmq: 'M3 3h5v5H3zM16 3h5v5h-5zM9 16h6v5H9zM5.5 8v4H18.5V8M12 12v4',
  language: 'M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20M2 12h20M12 2c-5 5-5 15 0 20M12 2c5 5 5 15 0 20',
  'system-config': 'M4 4h16v16H4zM8 8h8M8 12h8M8 16h4',
  dictionary: 'M3 4h7a3 3 0 0 1 3 3v14a4 4 0 0 0-4-2H3zM13 7a3 3 0 0 1 3-3h5v15h-5a4 4 0 0 0-3 2',
  platform: 'M3 5h18v13H3zM8 22h8M12 18v4M3 9h18M6 7h.01M9 7h.01',
  system: 'M4 7h16M4 17h16M8 4v6M16 14v6',
  organization: 'M4 21V5l8-3v19M12 8h8v13M2 21h20M7 7h2M7 11h2M7 15h2M15 12h2M15 16h2',
  audit: 'M9 4H5v17h14V4h-4M9 2h6v4H9zM8 11l2 2 5-5M8 17h8',
  tools: 'M14 6a5 5 0 0 0-6 6L3 17a3 3 0 0 0 4 4l5-5a5 5 0 0 0 6-6l-3 3-4-4 3-3z',
  mail: 'M3 5h18v14H3zM3 6l9 7 9-7',
  redis: 'M3 6c0-4 18-4 18 0s-18 4-18 0zM3 6v6c0 4 18 4 18 0V6M3 12v6c0 4 18 4 18 0v-6',
  sessions: 'M3 3h18v13H3zM8 21h8M12 16v5M9 8a3 3 0 1 0 6 0 3 3 0 0 0-6 0M7 14c0-4 10-4 10 0',
  'scheduled-jobs': 'M4 5h16v5M4 5v15h6M8 2v6M16 2v6M4 10h8M14 13l7 4-7 4v-8z',
  'job-logs': 'M4 3h12v5M4 3v18h7M8 7h4M8 11h3M16 11a5 5 0 1 0 0 10 5 5 0 0 0 0-10M16 13v3l2 1',
  'login-logs': 'M10 4H4v16h6M13 8l4 4-4 4M8 12h9M20 4v16',
  'operation-logs': 'M4 3h12l4 4v14H4zM16 3v5h4M8 11h3l2 4 2-6 2 4',
  'audit-logs': 'M12 2 3 6v6c0 6 9 10 9 10s9-4 9-10V6l-9-4zM8 12l3 3 5-6',
  'exception-logs': 'M12 3 2 21h20L12 3zM12 9v5M12 18h.01',
  'code-generator': 'M3 4h18v16H3zM3 8h18M9 11l-3 3 3 3M15 11l3 3-3 3M13 10l-2 8',
  home: 'M3 10.5 12 3l9 7.5M5 9v12h5v-7h4v7h5V9',
  notes: 'M4 3h16v18H4zM8 7h8M8 11h8M8 15h5',

  disk: 'M5 3h14l3 14v4H2v-4L5 3zM2 17h20M16 19h2',
  activity: 'M2 12h5l3-8 4 16 3-8h5',
  users:
    'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8m7-7a4 4 0 0 1 0 8m6 9v-2a4 4 0 0 0-3-3.87',
  roles: 'M12 3 3 7v6c0 5 9 9 9 9s9-4 9-9V7L12 3Zm-4 9 3 3 5-6',
  flag: 'M5 22V3h12l-2 5 2 5H5',
  archive: 'M3 4h18v5H3zM5 9v11h14V9M10 13h4',
  warning: 'M12 3 2 20h20L12 3zM12 9v5M12 17h.01',
  permissions: 'M8 11V7a4 4 0 0 1 8 0v4M5 11h14v10H5zM12 15v2',
  menus: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 15h7M14 20h7',
  organizations: 'M9 3h6v5H9zM2 16h6v5H2zM16 16h6v5h-6zM12 8v4M5 16v-4h14v4',
  departments: 'M3 3h7v6H3zM14 15h7v6h-7zM14 3h7v6h-7zM6 9v9h8M10 6h4',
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
