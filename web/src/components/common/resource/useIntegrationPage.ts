import { ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { language, t } from '@/i18n'
// 复用业务页面的加载状态和操作提示
export function useIntegrationPage() {
  const busy = ref(false)
  const error = ref('')
  // 统一控制操作状态和错误提示
  async function run(action: () => Promise<unknown>, success?: string) {
    if (busy.value) return
    busy.value = true; error.value = ''
    try { await action(); if (success) ElMessage.success(t(success)) }
    catch (cause) { if (cause !== 'cancel' && cause !== 'close') error.value = cause instanceof Error ? cause.message : t('操作失败') }
    finally { busy.value = false }
  }
  const confirm = (text: string) => ElMessageBox.confirm(t(text), t('确认操作'), { type:'warning', draggable:true, confirmButtonText:t('确定'), cancelButtonText:t('取消') })
  const date = (value: string | null) => value ? new Date(value).toLocaleString(language.value, {hour12:false}) : '—'
  return {busy,error,run,confirm,date}
}
