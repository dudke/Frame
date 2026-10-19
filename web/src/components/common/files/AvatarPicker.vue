<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { t } from '@/i18n'
const value = defineModel<string | null>({default:''})
const props = defineProps<{disabled?: boolean; name?:string}>()
const emit = defineEmits<{busy:[value:boolean]}>()
const input = ref<HTMLInputElement>()
const processing = ref(false)
const broken = ref(false)
let version = 0
watch(value,()=>{broken.value=false})
onBeforeUnmount(()=>{version++;emit('busy',false)})
// 本地解码并压缩头像 两个编辑入口使用相同格式和限制
async function choose(event:Event) {
  const element = event.target as HTMLInputElement
  const file = element.files?.[0]
  element.value = ''
  if (!file || props.disabled || processing.value) return
  if (!/\.(png|jpe?g)$/i.test(file.name) || (file.type && !['image/png','image/jpeg'].includes(file.type)) || file.size > 5 * 1048576) {
    ElMessage.error(t('请选择不超过 5 MB 的 PNG 或 JPEG 图片'));return
  }
  const current = ++version
  processing.value = true;emit('busy',true)
  const url = URL.createObjectURL(file)
  let timer:ReturnType<typeof setTimeout> | undefined
  try {
    const image = await new Promise<HTMLImageElement>((resolve,reject)=>{
      const item = new Image()
      item.onload = ()=>resolve(item)
      item.onerror = ()=>reject(new Error(t('头像处理失败')))
      timer = setTimeout(()=>reject(new Error(t('头像处理失败'))),15000)
      item.src = url
    })
    if (!image.naturalWidth || !image.naturalHeight || image.naturalWidth*image.naturalHeight>40000000) throw new Error(t('图片像素过大 请选择较小的图片'))
    const canvas = document.createElement('canvas')
    canvas.width = canvas.height = 128
    const context = canvas.getContext('2d')
    if (!context) throw new Error(t('头像处理失败'))
    const side = Math.min(image.naturalWidth,image.naturalHeight)
    context.beginPath();context.arc(64,64,64,0,Math.PI*2);context.clip()
    context.drawImage(image,(image.naturalWidth-side)/2,(image.naturalHeight-side)/2,side,side,0,0,128,128)
    const data = canvas.toDataURL('image/png')
    if (!data.startsWith('data:image/png;base64,') || atob(data.split(',')[1] || '').length>65536) throw new Error(t('头像不能超过 64 KB'))
    if (current === version) value.value = data
  } catch(cause) {if(current === version) ElMessage.error(cause instanceof Error?cause.message:t('头像处理失败'))}
  finally {clearTimeout(timer);URL.revokeObjectURL(url);if(current===version){processing.value=false;emit('busy',false)}}
}
</script>
<template>
  <div class="avatar-picker">
    <div class="avatar-preview"><img v-if="value && !broken" :key="value" :src="value" :alt="t('头像')" @error="broken=true"/><span v-else>{{name?.slice(0,1) || '?'}}</span></div>
    <div><el-button class="action-edit" :disabled="disabled || processing" :loading="processing" @click="input?.click()">{{t('更换头像')}}</el-button><el-button v-if="value" class="action-delete" text :disabled="disabled || processing" @click="value=''">{{t('移除头像')}}</el-button><p v-if="broken" role="alert">{{t('头像无法显示 请重新选择图片')}}</p></div>
    <input ref="input" type="file" accept=".png,.jpg,.jpeg,image/png,image/jpeg" :disabled="disabled || processing" hidden @change="choose" />
  </div>
</template>
<style scoped>
.avatar-picker{display:flex;align-items:center;gap:18px;padding:14px;width:100%;box-sizing:border-box;background:var(--el-fill-color-light);border-radius:12px}.avatar-preview{width:72px;height:72px;flex:none;border-radius:50%;overflow:hidden;background:var(--el-color-primary-light-9);display:grid;place-items:center;font-size:26px;color:var(--el-color-primary)}.avatar-preview img{display:block;width:100%;height:100%;object-fit:cover}.avatar-picker p{margin:7px 0 0;font-size:12px;line-height:1.5;color:var(--el-text-color-secondary)}
</style>
