<!--
页面路由 /personal/accounting/entries
页面路由 /personal/accounting/overview
-->
<script setup lang="ts">
import { createUuid } from '@/api/Common/uuid'
import { computed, reactive, ref, watch, onBeforeUnmount, nextTick } from 'vue'
import { onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'
import { ElMessage, ElMessageBox, ElRadioGroup, ElRadioButton } from 'element-plus'
import { accountingApi, type Entry, type EntryContext, type AccountingFile } from '@/api/Personal/Accounting/accounting'
import { previewKind } from '@/components/Common/Files/media'
import AttachmentPreview from '@/components/Common/Files/AttachmentPreview.vue'
import AccountingPhoto from './AccountingPhoto.vue'
import { rememberedCurrency, rememberCurrency } from './currency'
import AccountingQuickEntry from './AccountingQuickEntry.vue'
import AccountPicker from './AccountPicker.vue'
import { accountChoice, rememberAccount } from './accountChoice'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { useAuthStore } from '@/stores/auth'
import { t } from '@/i18n'
const visible=defineModel<boolean>({required:true})
const props=defineProps<{initial:Entry|null;organizationId:string;duplicate?:boolean}>()
const emit=defineEmits<{saved:[]}>(),auth=useAuthStore()
const busy=ref(false),loading=ref(false),error=ref(''),baseline=ref(''),picker=ref<HTMLInputElement>()
const cameraVisible=ref(false),cameraLoading=ref(false),cameraError=ref(''),video=ref<HTMLVideoElement>(),cameraStream=ref<MediaStream|null>(null)
const context=ref<EntryContext>({accounts:[],categories:[],maxUploadMB:0}),group=ref<string|null>(null)
const files=ref<{file:File;url:string}[]>([]),retained=ref<AccountingFile[]>([]),preview=ref<AccountingFile|null>(null)
const draft=reactive({id:'',kind:'expense',currency:'CNY',categoryId:null as string|null,amount:undefined as number|undefined,occurredAt:new Date(),tags:'',clientRequestId:'',version:undefined as string|undefined,source:'web',accountId:0 as string|number,toAccountId:null as string|null})
// 金额精度读取当前币种配置
const currencyDecimals=computed(()=>context.value.currencies?.find(c=>c.code===draft.currency)?.decimals??2)
const availableCategories = computed(() => {
  const owner = context.value.accounts.find(account => account.id === draft.accountId)?.createdByUserId
  const original = props.initial?.categoryId
  const choices = context.value.categories.filter(category => category.kind === draft.kind
    && (category.isOwn || (owner != null && category.createdByUserId === owner) || category.id === original))
  choices.sort((a, b) => Number(b.id === draft.categoryId) - Number(a.id === draft.categoryId)
    || Number(b.createdByUserId === owner) - Number(a.createdByUserId === owner))
  const byName = new Map<string, EntryContext['categories'][number]>()
  for (const category of choices) if (!byName.has(category.name)) byName.set(category.name, category)
  const aliases = new Map(choices.map(category => [category.id, byName.get(category.name)!.id]))
  return [...byName.values()].map(category => ({ ...category, parentId: aliases.get(category.parentId ?? '') ?? category.parentId }))
})
const parents=computed(()=>availableCategories.value.filter(c=>c.kind===draft.kind&&!c.parentId))
const ownParents=computed(()=>context.value.categories.filter(c=>c.isOwn&&c.kind===draft.kind&&!c.parentId))
const children=computed(()=>availableCategories.value.filter(c=>c.parentId===group.value&&c.kind===draft.kind))
const photos=computed(()=>retained.value.filter(f=>previewKind(f.fileName)==='image'))
const dirty=computed(()=>files.value.length>0||JSON.stringify({draft,retained:retained.value.map(f=>f.id)})!==baseline.value)
const addVisible=ref(false),adding=ref(false),newGroup=ref(false),newCategory=reactive({parentId:null as string|null,name:'',groupName:''})
let revision=0
// 释放本次待上传照片的临时地址
function clearFiles(){files.value.forEach(item=>URL.revokeObjectURL(item.url));files.value=[]}
// 初始化简化表单 已有账户和历史内容不在此处重写
async function initialize(){const version=++revision;clearFiles();error.value='';const row=props.initial;Object.assign(draft,{id:row&&!props.duplicate?row.id:'',kind:row?.kind||'expense',currency:row?.currency||rememberedCurrency(props.organizationId,auth.profile?.user.id||''),categoryId:row?.categoryId||null,amount:props.duplicate?undefined:row?.amount,occurredAt:row&&!props.duplicate?new Date(row.occurredAt):new Date(),tags:row?.tags||'',clientRequestId:row&&!props.duplicate?row.clientRequestId:createUuid(),version:row&&!props.duplicate?row.updatedAt:undefined,source:row&&!props.duplicate?row.source:'web',accountId:row?.accountId||0,toAccountId:row?.toAccountId||null});retained.value=row&&!props.duplicate?[...row.attachments]:[];baseline.value=JSON.stringify({draft,retained:retained.value.map(f=>f.id)});loading.value=true;try{const result=await accountingApi.captureContext(draft.id||undefined);if(version!==revision||!visible.value)return;context.value=result;if(!row)draft.currency=rememberedCurrency(props.organizationId,auth.profile?.user.id||'',result.selectedCurrency||'CNY',result.currencies?.map(c=>c.code));if(!row||props.duplicate||!result.accounts.some(a=>a.id===draft.accountId))draft.accountId=accountChoice(result,props.organizationId,auth.profile?.user.id||'');baseline.value=JSON.stringify({draft,retained:retained.value.map(f=>f.id)});const selected=result.categories.find(c=>c.id===draft.categoryId);group.value=selected?.parentId||selected?.id||parents.value[0]?.id||null}catch(cause){error.value=cause instanceof Error?cause.message:t('读取失败')}finally{if(version===revision)loading.value=false}}
watch(visible,value=>{if(value)void initialize();else{revision++;clearFiles();preview.value=null;addVisible.value=false;cameraVisible.value=false}},{immediate:true})
// 无账户时由记账动作创建 必须由用户输入名称
async function createAccount(){try{const answer=await ElMessageBox.prompt(t('账户名称'),t('新建账户'),{inputValidator:value=>!!value?.trim()&&value.trim().length<=80,confirmButtonText:t('保存'),cancelButtonText:t('取消')});const account=await accountingApi.createAccount(answer.value.trim(),draft.id||undefined);context.value={...context.value,accounts:[...context.value.accounts,account]};draft.accountId=account.id;rememberAccount(account.id,props.organizationId,auth.profile?.user.id||'')}catch(cause){if(cause instanceof Error)ElMessage.error(cause.message)}}
// 将当前录入配置保存为下次可点击的模板
async function saveTemplate(){if(!draft.categoryId||!draft.amount){ElMessage.warning(t('请选择具体分类并填写金额'));return}try{const answer=await ElMessageBox.prompt(t('模板名称'),t('保存为模板'),{inputValidator:value=>!!value?.trim()&&value.trim().length<=80});await accountingApi.saveTemplate({name:answer.value.trim(),kind:draft.kind,categoryId:draft.categoryId,amount:draft.amount,currency:draft.currency,tags:draft.tags});context.value=await accountingApi.captureContext(draft.id||undefined);ElMessage.success(t('已保存'))}catch(cause){if(cause instanceof Error)ElMessage.error(cause.message)}}
// 收支切换后重新选择具体分类
function changeKind(){draft.categoryId=null;group.value=parents.value[0]?.id||null}
// 选择大类 只有没有子分类的大类才可直接记账
function chooseGroup(id: string) {
  const hasChildren = availableCategories.value.some(category => category.parentId === id)
  if (hasChildren && group.value === id) {
    group.value = null
    return
  }
  group.value = id
  draft.categoryId = hasChildren ? null : id
}
// 打开就地新增分类窗口
function openAdd(){Object.assign(newCategory,{parentId:ownParents.value.find(c=>c.id===group.value)?.id||ownParents.value[0]?.id||null,name:'',groupName:''});newGroup.value=!ownParents.value.length;addVisible.value=true}
// 内部分类新增由已获权的录入动作校验 不要求分类维护授权
async function addCategory(){if(adding.value)return;if(!newCategory.name.trim()||(newGroup.value&&!newCategory.groupName.trim())){ElMessage.warning(t('请填写分类名称'));return}adding.value=true;const version=revision;try{const category=await accountingApi.createCategory({name:newCategory.name.trim(),kind:draft.kind,parentId:newGroup.value?null:newCategory.parentId,groupName:newGroup.value?newCategory.groupName.trim():null},draft.id||undefined);const result=await accountingApi.captureContext(draft.id||undefined);if(version!==revision)return;context.value=result;draft.categoryId=category.id;const selected=availableCategories.value.find(c=>c.id===category.id);group.value=selected?.parentId||category.id;addVisible.value=false;ElMessage.success(t('分类已新增'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('保存失败'))}finally{adding.value=false}}
// 只接收图片并同时限制数量与总上传大小
function append(incoming:File[]){if(busy.value||loading.value)return;for(const file of incoming){if(!/\.(jpe?g|png|webp|gif|bmp)$/i.test(file.name)){ElMessage.warning(t('只能上传 JPG PNG WebP GIF 或 BMP 图片'));continue}if(photos.value.length+files.value.length>=5){ElMessage.warning(t('最多添加五张图片'));break}if(!file.size||files.value.reduce((sum,item)=>sum+item.file.size,0)+file.size>context.value.maxUploadMB*1048576){ElMessage.warning(t('图片为空或超过上传限制'));continue}files.value.push({file,url:URL.createObjectURL(file)})}}
// 选择或拍摄照片
function pick(event:Event){const input=event.target as HTMLInputElement;append(Array.from(input.files||[]));input.value=''}
// 摄像头只在用户点击拍照后请求 并在关闭时释放设备
function stopCamera(){cameraStream.value?.getTracks().forEach(track=>track.stop());cameraStream.value=null;if(video.value)video.value.srcObject=null}
// 在独立拍照窗口打开本机摄像头
async function openCamera(){if(busy.value||loading.value)return;stopCamera();cameraVisible.value=true;cameraError.value='';cameraLoading.value=true;const version=revision;try{if(!navigator.mediaDevices?.getUserMedia)throw new Error();const stream=await navigator.mediaDevices.getUserMedia({video:{width:{ideal:1280},height:{ideal:960}},audio:false});if(!cameraVisible.value||version!==revision){stream.getTracks().forEach(track=>track.stop());return}cameraStream.value=stream;await nextTick();if(video.value){video.value.srcObject=stream;await video.value.play()}}catch{if(cameraVisible.value)cameraError.value=t('无法访问摄像头 请检查权限或使用上传图片')}finally{cameraLoading.value=false}}
// 截取当前画面作为普通图片加入本次记账
function takePhoto(){const element=video.value;if(!element||!element.videoWidth){ElMessage.warning(t('摄像头尚未就绪'));return}const canvas=document.createElement('canvas');canvas.width=element.videoWidth;canvas.height=element.videoHeight;canvas.getContext('2d')?.drawImage(element,0,0);const version=revision;canvas.toBlob(blob=>{if(!blob||version!==revision||!cameraVisible.value)return;append([new File([blob],'拍照-'+Date.now()+'.jpg',{type:'image/jpeg'})]);cameraVisible.value=false},'image/jpeg',0.9)}
watch(cameraVisible,value=>{if(!value)stopCamera()})
// 粘贴截图仍使用相同的图片校验
function paste(event:ClipboardEvent){if(event.clipboardData?.files.length){event.preventDefault();append(Array.from(event.clipboardData.files))}}
// 移除待上传图片并释放预览地址
function removePending(index:number){const item=files.value[index];if(item)URL.revokeObjectURL(item.url);files.value.splice(index,1)}
// 离开前保护尚未提交的金额与照片
async function canClose(){if(busy.value||adding.value)return false;if(!dirty.value)return true;try{await ElMessageBox.confirm(t('尚有未保存的内容，确定放弃本次编辑吗？'),t('离开编辑'),{type:'warning'});return true}catch{return false}}
// 关闭录入窗口
async function close(done?:()=>void){if(await canClose()){visible.value=false;done?.()}}
// 一次保存类型 分类 金额 时间 标签和可选照片
async function save(){if(busy.value||loading.value)return;if(!draft.accountId){ElMessage.warning(t('请先新建账户'));return}if(!draft.amount||!draft.occurredAt||draft.kind!=='transfer'&&!draft.categoryId){ElMessage.warning(t('请选择具体分类并填写金额'));return}busy.value=true;error.value='';const version=revision;try{await accountingApi.capture({...draft,occurredAt:draft.occurredAt.toISOString()},files.value.map(item=>item.file),retained.value.map(item=>item.id),draft.id||undefined);if(version!==revision)return;visible.value=false;emit('saved');ElMessage.success(t('已保存'))}catch(cause){error.value=cause instanceof Error?cause.message:t('保存失败')}finally{busy.value=false}}
// 浏览器或路由离开时确认未保存内容
function unload(event:BeforeUnloadEvent){if(visible.value&&dirty.value){event.preventDefault();event.returnValue=''}}
window.addEventListener('beforeunload',unload)
onBeforeRouteLeave(async()=>!visible.value||await canClose())
onBeforeRouteUpdate(async()=>!visible.value||await canClose())
onBeforeUnmount(()=>{revision++;clearFiles();stopCamera();window.removeEventListener('beforeunload',unload)})
</script>
<template>
  <el-dialog v-model="visible" :title="t(draft.id?'编辑记账':'记一笔')" width="620px" class="simple-accounting-dialog" :before-close="close" :close-on-click-modal="false" append-to-body destroy-on-close>
    <AccountingQuickEntry inline v-if="!draft.id&&context.templates?.length" :organization-id="organizationId" :context="context" :account-id="draft.accountId" @account-change="draft.accountId=$event" @saved="visible=false;emit('saved')"/>
    <fieldset v-loading="loading" :disabled="busy" :inert="busy" class="simple-capture" @paste.capture="paste">
      <div class="capture-account"><label><i>*</i>{{t('账本')}}</label><AccountPicker v-if="context.accounts.length" v-model="draft.accountId" :accounts="context.accounts" :disabled="busy" @change="rememberAccount(String(draft.accountId),organizationId,auth.profile?.user.id||'')"/><span v-else>{{t('请先新建账户')}}</span><el-button class="action-create" link @click="createAccount"><AppIcon name="plus" :size="16" />+ {{t('新建账户')}}</el-button></div>
      <el-radio-group v-if="draft.kind!=='transfer'" v-model="draft.kind" class="capture-kind" @change="changeKind"><el-radio-button value="expense">{{t('支出')}}</el-radio-button><el-radio-button value="income">{{t('收入')}}</el-radio-button></el-radio-group><el-tag v-else>{{t('转账')}}</el-tag>
      <section v-if="draft.kind!=='transfer'" class="capture-categories"><div class="capture-label"><span><i>*</i>{{t('选择分类')}}</span><el-button class="action-create" link type="success" @click="openAdd"><AppIcon name="plus" :size="16" />+ {{t('新增分类')}}</el-button></div><div class="category-groups"><button v-for="parent in parents" :key="parent.id" :class="{active:group===parent.id}" @click="chooseGroup(parent.id)">{{parent.name}}</button></div><div class="category-children"><button v-for="child in children" :key="child.id" :aria-label="child.name" :class="{selected:draft.categoryId===child.id}" @click="draft.categoryId=child.id">{{child.name}}<span v-if="draft.categoryId===child.id" aria-hidden="true">✓</span></button><el-empty v-if="!parents.length" :description="t('还没有分类 点击新增分类')" :image-size="50"/></div></section>
      <div class="simple-amount"><label><i>*</i>{{t('金额')}}</label><div><el-select v-model="draft.currency" class="currency-select" @change="rememberCurrency(draft.currency,organizationId,auth.profile?.user.id||'')"><el-option v-for="currency in context.currencies||[]" :key="currency.code" :value="currency.code" :label="currency.name"/></el-select><el-input-number v-model="draft.amount" :controls="false" :precision="currencyDecimals" :min="10**(-currencyDecimals)" :max="999999999999.99" placeholder="0.00"/></div><button class="capture-camera" @click="openCamera"><AppIcon name="camera" :size="23"/><span>{{t('拍照')}}</span><small v-if="photos.length+files.length">{{photos.length+files.length}} / 5</small></button></div>
      <div class="simple-fields"><label><span><i>*</i>{{t('发生时间')}}</span><el-date-picker v-model="draft.occurredAt" type="datetime" :clearable="false"/></label><label><span>{{t('标签')}}</span><el-input v-model="draft.tags" maxlength="200"/></label></div>
      <section class="simple-photos"><div v-if="photos.length||files.length" class="photo-strip"><div v-for="photo in photos" :key="photo.id"><button class="photo-open" @click="preview=photo"><AccountingPhoto :file="photo"/></button><button class="photo-remove" :aria-label="t('删除图片')" @click="retained=retained.filter(f=>f.id!==photo.id)">×</button></div><div v-for="(item,index) in files" :key="index"><img :src="item.url" :alt="item.file.name"/><button class="photo-remove" :aria-label="t('删除图片')" @click="removePending(index)">×</button></div></div></section>
      <input ref="picker" hidden type="file" accept="image/jpeg,image/png,image/webp,image/gif,image/bmp" multiple @change="pick"/>
    </fieldset><el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <template #footer><el-button class="action-close" :disabled="busy" @click="close()"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button v-if="auth.can('accounting-templates:create')&&draft.kind!=='transfer'" class="template-save action-save" :disabled="busy" @click="saveTemplate"><AppIcon name="check" :size="16" />{{t('保存为模板')}}</el-button><el-button class="action-save" type="primary" :loading="busy" :disabled="loading" @click="save"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template>
  </el-dialog>
  <el-dialog v-model="addVisible" :title="t('新增分类')" width="400px" append-to-body :close-on-click-modal="false" :show-close="!adding"><el-form label-position="top"><el-form-item :label="t('所属大类')"><el-select v-if="!newGroup" v-model="newCategory.parentId"><el-option v-for="parent in ownParents" :key="parent.id" :label="parent.name" :value="parent.id"/></el-select><el-input v-else v-model="newCategory.groupName" :placeholder="t('输入新的大类名称')" maxlength="80"/><el-button link class="action-create" type="primary" @click="newGroup=!newGroup"><AppIcon name="plus" :size="16" />{{t(newGroup?'选择已有大类':'新建大类')}}</el-button></el-form-item><el-form-item :label="t('具体分类')" required><el-input v-model="newCategory.name" :placeholder="t('输入分类名称')" maxlength="80" @keyup.enter="addCategory"/></el-form-item></el-form><template #footer><el-button class="action-close" :disabled="adding" @click="addVisible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="adding" @click="addCategory"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template></el-dialog>
  <el-dialog v-model="cameraVisible" :title="t('拍照')" width="560px" append-to-body :close-on-click-modal="false"><div v-loading="cameraLoading" class="camera-view"><video v-if="!cameraError" ref="video" autoplay playsinline muted/><el-alert v-else :title="cameraError" type="warning" :closable="false"/></div><template #footer><el-button class="action-close" @click="cameraVisible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-import" @click="picker?.click();cameraVisible=false"><AppIcon name="upload" :size="16" />{{t('上传图片')}}</el-button><el-button v-if="!cameraError" type="primary" :disabled="cameraLoading||!cameraStream" @click="takePhoto"><AppIcon name="arrow" :size="16" />{{t('拍照')}}</el-button></template></el-dialog>
  <AttachmentPreview :model-value="preview" :load="accountingApi.file" @update:model-value="!$event&&(preview=null)"/>
</template>
<style scoped>
.currency-select{width:105px;flex-shrink:0}.capture-account{display:flex;align-items:center;gap:12px;margin:8px 0 20px;font-size:12px}.capture-account>.account-picker{flex:1}.capture-account>label,.capture-account>.el-button{flex-shrink:0}.capture-account>span{flex:1;color:var(--el-color-warning)}i{font-style:normal;color:var(--el-color-danger);margin-right:5px}.capture-camera{position:absolute;right:18px;top:18px;bottom:18px;width:74px;display:flex;flex-direction:column;justify-content:center;align-items:center;gap:7px;border:1px dashed var(--el-border-color);border-radius:9px;background:var(--el-bg-color);color:var(--el-text-color-secondary);cursor:pointer}.capture-camera small{font-size:10px}.template-save{margin-right:auto}.camera-view{min-height:220px}.camera-view video{display:block;width:100%;max-height:380px;object-fit:contain;border-radius:8px;background:#111}.simple-capture{border:0;margin:0;padding:12px 6px 0;min-width:0}.capture-kind{width:100%;display:flex;margin-bottom:24px}.capture-kind :deep(.el-radio-button){flex:1}.capture-kind :deep(.el-radio-button__inner){width:100%;padding:12px;font-size:14px}.capture-label{display:flex;align-items:center;justify-content:space-between;gap:12px;margin:0 0 12px;font-size:13px}.capture-label small{color:var(--el-text-color-placeholder);font-weight:400;font-size:11px;margin-left:6px}.category-groups{display:flex;flex-wrap:wrap;gap:7px;padding-bottom:14px;border-bottom:1px solid var(--el-border-color-lighter)}.category-groups button{padding:6px 12px;border:0;border-radius:6px;background:transparent;color:var(--el-text-color-secondary);cursor:pointer;font-size:12px}.category-groups button.active{background:var(--el-color-primary-light-9);color:var(--el-color-primary);font-weight:600}.category-children{display:flex;flex-wrap:wrap;gap:9px;padding:16px 0 10px;min-height:50px;align-content:flex-start}.category-children button{display:flex;gap:15px;align-items:center;padding:9px 16px;border:1px solid var(--el-border-color-light);border-radius:7px;background:var(--el-bg-color);color:var(--el-text-color-regular);font-size:13px;cursor:pointer}.category-children button.selected{border-color:var(--el-color-primary);background:var(--el-color-primary-light-9);color:var(--el-color-primary)}.simple-amount{position:relative;padding-right:110px!important;margin:18px 0 22px;padding:17px 18px;border-radius:10px;background:var(--el-fill-color-extra-light);border:1px solid var(--el-border-color-lighter)}.simple-amount>label{font-size:12px;color:var(--el-text-color-secondary)}.simple-amount>div{display:flex;gap:10px;align-items:center;font-size:27px;margin-top:8px}.simple-amount .el-input-number{flex:1}.simple-amount :deep(.el-input__wrapper){box-shadow:none!important;background:transparent;padding:0}.simple-amount :deep(input){text-align:left;font-size:32px;font-weight:550}.simple-fields{display:grid;grid-template-columns:1.2fr 1fr;gap:16px}.simple-fields>label>span{display:block;font-size:12px;color:var(--el-text-color-secondary);margin-bottom:9px}.simple-fields :deep(.el-date-editor){width:100%}.simple-photos{margin-top:12px}.photo-strip{display:flex;gap:10px;flex-wrap:wrap;margin-top:12px}.photo-strip>div{position:relative;width:80px;height:80px}.photo-strip :deep(img){width:80px;height:80px;object-fit:cover;border-radius:8px;display:block}.photo-open{padding:0;border:0;background:none;cursor:pointer}.photo-remove{position:absolute;right:-5px;top:-5px;background:#fff;border:1px solid var(--el-border-color);border-radius:50%;width:20px;height:20px;padding:0;cursor:pointer;color:var(--el-color-danger)}
</style>
<style>.simple-accounting-dialog{border-radius:14px!important;margin-top:5vh!important;max-height:90vh;display:flex;flex-direction:column}.simple-accounting-dialog .el-dialog__body{overflow:auto;min-height:0}.simple-accounting-dialog .el-dialog__header,.simple-accounting-dialog .el-dialog__footer{flex-shrink:0}.simple-accounting-dialog .el-dialog__header{padding-bottom:20px}.simple-accounting-dialog .el-dialog__footer{padding-top:24px}</style>
