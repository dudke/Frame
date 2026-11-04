import { fileURLToPath, URL } from 'node:url'
import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'
import vueDevTools from 'vite-plugin-vue-devtools'

/**
 * 创建当前环境的前端开发与构建配置
 * @param context Vite 当前运行模式
 * @returns 插件 开发代理与源码别名配置
 */
export default defineConfig((context) => {
  const { mode } = context
  // 代理配置只用于开发服务器 不通过 VITE 前缀暴露给浏览器
  const env = loadEnv(mode, process.cwd(), 'API_')
  return {
    // Vue 单文件组件支持与开发调试工具。
    plugins: [vue(), vueDevTools()],
    server: {
      // 本地网页开发端口；与后端默认 6661 区分，部署后的公网端口由 Nginx 决定。
      port: 6660,
      // 端口占用时直接报错，避免自动换端口后与后端 CORS 白名单不一致。
      strictPort: true,
      proxy: {
        // 实时通知与聊天 Hub；ws 开启 WebSocket 升级转发。
        '/hubs': {
          // 优先读取进程环境变量，其次读取 .env，最后使用本机默认地址。
          target: process.env.API_PROXY_TARGET || env.API_PROXY_TARGET || 'http://localhost:6661',
          // 将代理请求的 Host 改为后端目标主机。
          changeOrigin: true,
          ws: true,
          // 转发来源地址与协议；后端仍只信任其已配置的反向代理。
          xfwd: true,
        },
        // 普通 API 请求代理，保留 /api 路径前缀。
        '/api': {
          target: process.env.API_PROXY_TARGET || env.API_PROXY_TARGET || 'http://localhost:6661',
          changeOrigin: true,
          xfwd: true,
        },
      },
    },
    resolve: {
      // @ 指向 web/src，与 tsconfig.app.json 的路径别名保持一致。
      alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
    },
    build: {
      // 构建时将图表引擎与渲染器分块；影响静态资源拆分，不改变接口地址。
      rolldownOptions: {
        output: {
          codeSplitting: {
            groups: [
              { name: 'chart-engine', test: /node_modules[\\/]echarts[\\/]/, includeDependenciesRecursively: false },
              // tslib 与渲染器放在一起 避免其继承辅助函数落入页面块形成循环依赖
              { name: 'chart-renderer', test: /node_modules[\\/](zrender|tslib)[\\/]/, includeDependenciesRecursively: false },
            ],
          },
        },
      },
    },
  }
})
