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
    plugins: [vue(), vueDevTools()],
    server: {
      port: 6660,
      strictPort: true,
      proxy: {
        '/hubs': {
          target: process.env.API_PROXY_TARGET || env.API_PROXY_TARGET || 'http://localhost:6661',
          changeOrigin: true,
          ws: true,
          xfwd: true,
        },
        '/api': {
          target: process.env.API_PROXY_TARGET || env.API_PROXY_TARGET || 'http://localhost:6661',
          changeOrigin: true,
          xfwd: true,
        },
      },
    },
    resolve: {
      alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
    },
    build: {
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
