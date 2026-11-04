<script setup lang="ts">
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
import { coupleApi, type CoupleRecord } from '@/api/Personal/Couple/couple'
const props=withDefaults(defineProps<{from:string;until:string;albumId?:string;selectedIds?:string[];readonly?:boolean}>(),{selectedIds:()=>[],readonly:false})
const emit=defineEmits<{'update:selectedIds':[value:string[]]}>(),auth=useAuthStore(),rows=ref<CoupleRecord[]>([]),pictures=ref<Record<string,string[]>>({}),busy=ref(false),error=ref(''),printing=ref(false)
let generation=0
const included=computed(()=>props.readonly?rows.value:props.selectedIds.map(id=>rows.value.find(row=>row.id===id)).filter((row):row is CoupleRecord=>!!row))
// 选择和顺序只保存记录标识 每次预览都由服务器重新授权
function select(id:string,checked:boolean){emit('update:selectedIds',checked?[...props.selectedIds,id]:props.selectedIds.filter(value=>value!==id))}
function move(id:string,offset:number){const values=[...props.selectedIds],index=values.indexOf(id),next=index+offset;if(index<0||next<0||next>=values.length)return;[values[index],values[next]]=[values[next]!,values[index]!];emit('update:selectedIds',values)}
function clear(){Object.values(pictures.value).flat().forEach(URL.revokeObjectURL);pictures.value={}}
// 图片逐一通过业务下载接口获取 旧请求不写入新预览
async function images(records:CoupleRecord[],version:number){for(const row of records){const urls:string[]=[];try{for(const file of row.files){const blob=await coupleApi.file(file.id);if(version!==generation){urls.forEach(URL.revokeObjectURL);return}urls.push(URL.createObjectURL(blob))}pictures.value[row.id]=urls}catch(e){urls.forEach(URL.revokeObjectURL);throw e}}}
async function load(){const version=++generation;clear();rows.value=[];if(!props.from||!props.until){busy.value=false;return}busy.value=true;error.value='';try{const result=await coupleApi.memories(props.from,props.until,props.albumId);if(version!==generation)return;rows.value=result;await images(result,version)}catch(e){if(version===generation)error.value=String(e)}finally{if(version===generation)busy.value=false}}
// 打印前重新检查导出权限与来源权限 打印区域只包含用户选择的安全内容
async function print(){if(busy.value)return;busy.value=true;error.value='';try{const result=await coupleApi.memories(props.from,props.until,props.albumId,true);rows.value=result;clear();await images(result,++generation);printing.value=true;await nextTick();await Promise.all(Array.from(document.querySelectorAll<HTMLImageElement>('.shared-memory-print.is-current-print img')).map(image=>image.decode()));document.body.classList.add('printing-shared-memories');window.print()}catch(e){error.value=String(e)}finally{document.body.classList.remove('printing-shared-memories');printing.value=false;busy.value=false}}
watch(()=>[props.from,props.until,props.albumId],()=>void load(),{immediate:true})
onBeforeUnmount(()=>{generation++;clear();document.body.classList.remove('printing-shared-memories')})
</script>
<template><section v-loading="busy" class="memories"><el-alert v-if="error" :title="error" type="error" :closable="false"/>
  <el-alert :title="t('回忆册不收录生理周期 惊喜或胶囊 分享撤销后项目会自动移除')" :closable="false"/>
  <div v-if="!readonly" class="selection"><div v-for="row in rows" :key="row.id"><el-checkbox :model-value="selectedIds.includes(row.id)" @update:model-value="(value: unknown)=>select(row.id,!!value)">{{row.memoryDate||row.content.date}} · {{row.content.title}}</el-checkbox></div><div v-for="(id,index) in selectedIds" :key="id">{{index+1}} · {{rows.find(row=>row.id===id)?.content.title||t('项目已不可访问')}} <el-button class="action-edit" link @click="move(id,-1)"><AppIcon name="arrow" :size="16" />{{t('上移')}}</el-button><el-button class="action-edit" link @click="move(id,1)"><AppIcon name="arrow" :size="16" />{{t('下移')}}</el-button></div></div>
  <el-button v-if="auth.can('couple:export')" class="action-export" :disabled="!included.length" :loading="busy" @click="print"><AppIcon name="arrow" :size="16" />{{t('打印或另存为PDF')}}</el-button>
  <div class="shared-memory-print" :class="{'is-current-print':printing}"><h2>{{t('回忆册')}} · {{from}} — {{until}}</h2><el-empty v-if="!included.length&&!printing" :description="t('请选择收录项目')"/><article v-for="row in included" :key="row.id"><h3>{{row.content.title}}</h3><p>{{row.memoryDate||row.content.date}} {{row.content.location}}</p><p class="memory-notes">{{row.content.notes}}</p><img v-for="url in pictures[row.id]||[]" :key="url" :src="url" :alt="t('照片')"/></article></div>
</section></template>
<style scoped>.selection{max-height:300px;overflow:auto;margin:16px 0}.shared-memory-print article{margin:24px 0;break-inside:avoid}.shared-memory-print img{max-width:100%;max-height:420px;margin:6px}.memory-notes{white-space:pre-wrap;overflow-wrap:anywhere}</style>
<style>@media print{body.printing-shared-memories *{visibility:hidden!important}body.printing-shared-memories .el-overlay,body.printing-shared-memories .el-overlay-dialog,body.printing-shared-memories .el-dialog,body.printing-shared-memories .el-dialog__body{position:static!important;overflow:visible!important;height:auto!important;max-height:none!important}body.printing-shared-memories .shared-memory-print.is-current-print,body.printing-shared-memories .shared-memory-print.is-current-print *{visibility:visible!important}body.printing-shared-memories .shared-memory-print.is-current-print{position:absolute;inset:0 auto auto 0;width:100%;background:white;color:black}body.printing-shared-memories .shared-memory-print.is-current-print img{max-width:100%;max-height:240mm}}</style>
