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
const draft=reactive({id:'',kind:'expense',currency:'CNY',categoryId:null as string|null,amount:undefined as number|undefined,occurredAt:new Date(),tags:'',remark:'',content:'',clientRequestId:'',version:undefined as string|undefined,source:'web',accountId:0 as string|number,toAccountId:null as string|null})
const categoryPickerOpen = ref(false), categoryQuery = ref('')
// 金额精度读取当前币种配置
function formatAmount(value: string) {
  const [integer = '', ...fraction] = value.replace(/,/g, '').split('.')
  return [integer.replace(/\B(?=(\d{3})+(?!\d))/g, ','), ...fraction].join('.')
}
const parseAmount = (value: string) => value.replace(/,/g, '')
const currencyDecimals=computed(()=>context.value.currencies?.find(c=>c.code===draft.currency)?.decimals??2)
const availableCategories = computed(() => {
  const owner = context.value.accounts.find(account => account.id === draft.accountId)?.createdByUserId
  const original = props.initial && props.initial.accountId === draft.accountId ? props.initial.categoryId : null
  const choices = context.value.categories.filter(category => category.kind === draft.kind
    && (category.isOwn || (owner != null && category.createdByUserId === owner) || category.id === original))
  choices.sort((a, b) => Number(b.id === draft.categoryId) - Number(a.id === draft.categoryId)
    || Number(b.createdByUserId === owner) - Number(a.createdByUserId === owner))
  const byId = new Map(choices.map(category => [category.id, category]))
  const key = (category: EntryContext['categories'][number]) => JSON.stringify([
    category.parentId ? byId.get(category.parentId)?.name ?? category.parentId : null, category.name,
  ])
  const byPath = new Map<string, EntryContext['categories'][number]>()
  for (const category of choices) if (!byPath.has(key(category))) byPath.set(key(category), category)
  const aliases = new Map(choices.map(category => [category.id, byPath.get(key(category))!.id]))
  return [...byPath.values()].map(category => ({ ...category, parentId: aliases.get(category.parentId ?? '') ?? category.parentId }))
})
const parents=computed(()=>availableCategories.value.filter(c=>c.kind===draft.kind&&!c.parentId))
const ownParents=computed(()=>context.value.categories.filter(c=>c.isOwn&&c.kind===draft.kind&&!c.parentId))
const children=computed(()=>availableCategories.value.filter(c=>c.parentId===group.value&&c.kind===draft.kind))
const parentIds = computed(() => new Set(availableCategories.value.map(category => category.parentId).filter(Boolean)))
function categoryPath(id: string | null) {
  const item = availableCategories.value.find(category => category.id === id)
  const parent = availableCategories.value.find(category => category.id === item?.parentId)
  return item ? (parent ? parent.name + ' / ' : '') + item.name : ''
}
const categoryMatches = computed(() => {
  const query = categoryQuery.value.trim().toLowerCase()
  return query ? availableCategories.value.filter(category => !parentIds.value.has(category.id)
    && categoryPath(category.id).toLowerCase().includes(query)) : []
})
const transferTargets = computed(() => {
  const source = context.value.accounts.find(account => account.id === draft.accountId)
  if (!source) return []
  return context.value.accounts.filter(account => account.id !== source.id
    && (account.sharedSpaceId || null) === (source.sharedSpaceId || null))
})
const photos=computed(()=>retained.value.filter(f=>previewKind(f.fileName)==='image'))
const dirty=computed(()=>files.value.length>0||JSON.stringify({draft,retained:retained.value.map(f=>f.id)})!==baseline.value)
const addVisible=ref(false),adding=ref(false),newGroup=ref(false),newCategory=reactive({parentId:null as string|null,name:'',groupName:''})
let revision=0
const photoReference = /!\[([^\]]*)\]\(attachment:\/\/(\d+)\)/g
const uploadReference = /!\[([^\]]*)\]\(attachment-upload:\/\/(\d+)\)/g
// 释放本次待上传照片的临时地址
function clearFiles(){files.value.forEach(item=>URL.revokeObjectURL(item.url));files.value=[]}
// 初始化简化表单 已有账户和历史内容不在此处重写
async function initialize(){const version=++revision;clearFiles();error.value='';categoryPickerOpen.value=false;categoryQuery.value='';const row=props.initial;Object.assign(draft,{id:row&&!props.duplicate?row.id:'',kind:row?.kind||'expense',currency:row?.currency||rememberedCurrency(props.organizationId,auth.profile?.user.id||''),categoryId:row?.categoryId||null,amount:props.duplicate?undefined:row?.amount,occurredAt:row&&!props.duplicate?new Date(row.occurredAt):new Date(),tags:row?.tags||'',remark:row?.remark||'',content:props.duplicate?(row?.content||'').replace(photoReference,''):row?.content||'',clientRequestId:row&&!props.duplicate?row.clientRequestId:createUuid(),version:row&&!props.duplicate?row.updatedAt:undefined,source:row&&!props.duplicate?row.source:'web',accountId:row?.accountId||0,toAccountId:row?.toAccountId||null});retained.value=row&&!props.duplicate?[...row.attachments]:[];baseline.value=JSON.stringify({draft,retained:retained.value.map(f=>f.id)});loading.value=true;try{const result=await accountingApi.captureContext(draft.id||undefined);if(version!==revision||!visible.value)return;context.value=result;if(!row)draft.currency=rememberedCurrency(props.organizationId,auth.profile?.user.id||'',result.selectedCurrency||'CNY',result.currencies?.map(c=>c.code));if(!row||props.duplicate||!result.accounts.some(a=>a.id===draft.accountId))draft.accountId=accountChoice(result,props.organizationId,auth.profile?.user.id||'');baseline.value=JSON.stringify({draft,retained:retained.value.map(f=>f.id)});const selected=availableCategories.value.find(c=>c.id===draft.categoryId);group.value=selected?.parentId||null}catch(cause){error.value=cause instanceof Error?cause.message:t('读取失败')}finally{if(version===revision)loading.value=false}}
watch(visible,value=>{if(value)void initialize();else{revision++;clearFiles();preview.value=null;addVisible.value=false;cameraVisible.value=false}},{immediate:true})
// 无账户时由记账动作创建 必须由用户输入名称
async function createAccount(){try{const answer=await ElMessageBox.prompt(t('账户名称'),t('新建账户'),{inputValidator:value=>!!value?.trim()&&value.trim().length<=80,confirmButtonText:t('保存'),cancelButtonText:t('取消')});const account=await accountingApi.createAccount(answer.value.trim(),draft.id||undefined);context.value={...context.value,accounts:[...context.value.accounts,account]};draft.accountId=account.id;switchAccount()}catch(cause){if(cause instanceof Error)ElMessage.error(cause.message)}}
// 将当前录入配置保存为下次可点击的模板
async function saveTemplate(){if(!draft.categoryId||!draft.amount){ElMessage.warning(t('请选择具体分类并填写金额'));return}try{const answer=await ElMessageBox.prompt(t('模板名称'),t('保存为模板'),{inputValidator:value=>!!value?.trim()&&value.trim().length<=80});await accountingApi.saveTemplate({name:answer.value.trim(),kind:draft.kind,categoryId:draft.categoryId,amount:draft.amount,currency:draft.currency,tags:draft.tags});context.value=await accountingApi.captureContext(draft.id||undefined);ElMessage.success(t('已保存'))}catch(cause){if(cause instanceof Error)ElMessage.error(cause.message)}}
// 收支切换后重新选择具体分类
function changeKind() {
  draft.categoryId = null
  draft.toAccountId = null
  group.value = null
  categoryPickerOpen.value = false
  categoryQuery.value = ''
}
function chooseCategory(id: string) {
  if (parentIds.value.has(id)) return
  draft.categoryId = id
  categoryPickerOpen.value = false
  categoryQuery.value = ''
}
function switchAccount() {
  rememberAccount(String(draft.accountId), props.organizationId, auth.profile?.user.id || '')
  if (!availableCategories.value.some(category => category.id === draft.categoryId)) draft.categoryId = null
  if (!transferTargets.value.some(account => account.id === draft.toAccountId)) draft.toAccountId = null
  if (!parents.value.some(category => category.id === group.value)) group.value = null
}
function addTag(tag: string) {
  const values = draft.tags.split(/[,，;；\s]+/).filter(Boolean)
  if (values.includes(tag)) return
  const next = [...values, tag].join(', ')
  if (next.length > 200) ElMessage.warning(t('标签总长度不能超过 200 字'))
  else draft.tags = next
}
// 选择大类 只有没有子分类的大类才可直接记账
function chooseGroup(id: string) {
  if (!parentIds.value.has(id)) return chooseCategory(id)
  group.value = group.value === id ? null : id
}
// 打开就地新增分类窗口
function openAdd(){Object.assign(newCategory,{parentId:ownParents.value.find(c=>c.id===group.value)?.id||ownParents.value[0]?.id||null,name:'',groupName:''});newGroup.value=!ownParents.value.length;addVisible.value=true}
// 内部分类新增由已获权的录入动作校验 不要求分类维护授权
async function addCategory(){if(adding.value)return;if(!newCategory.name.trim()||(newGroup.value&&!newCategory.groupName.trim())){ElMessage.warning(t('请填写分类名称'));return}adding.value=true;const version=revision;try{const category=await accountingApi.createCategory({name:newCategory.name.trim(),kind:draft.kind,parentId:newGroup.value?null:newCategory.parentId,groupName:newGroup.value?newCategory.groupName.trim():null},draft.id||undefined);const result=await accountingApi.captureContext(draft.id||undefined);if(version!==revision)return;context.value=result;draft.categoryId=category.id;const selected=availableCategories.value.find(c=>c.id===category.id);group.value=selected?.parentId||category.id;addVisible.value=false;ElMessage.success(t('分类已新增'))}catch(cause){ElMessage.error(cause instanceof Error?cause.message:t('保存失败'))}finally{adding.value=false}}
// 只接收图片并同时限制数量与总上传大小
function append(incoming: File[]) {
  if (busy.value || loading.value) return
  for (const file of incoming) {
    if (!/\.(jpe?g|png|webp|gif|bmp)$/i.test(file.name)) {
      ElMessage.warning(t('只能上传 JPG PNG WebP GIF 或 BMP 图片'))
      continue
    }
    if (photos.value.length + files.value.length >= 5) {
      ElMessage.warning(t('最多添加五张图片'))
      break
    }
    if (!file.size || files.value.reduce((sum, item) => sum + item.file.size, 0) + file.size > context.value.maxUploadMB * 1048576) {
      ElMessage.warning(t('图片为空或超过上传限制'))
      continue
    }
    const index = files.value.length
    files.value.push({ file, url: URL.createObjectURL(file) })
    draft.content += (draft.content ? '\n\n' : '') + `![${t('图片')}](attachment-upload://${index})`
  }
}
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
function removePending(index: number) {
  const item = files.value[index]
  if (!item) return
  URL.revokeObjectURL(item.url)
  files.value.splice(index, 1)
  draft.content = draft.content.replace(uploadReference, (match, alt: string, value: string) => {
    const position = Number(value)
    return position === index ? '' : position > index ? `![${alt}](attachment-upload://${position - 1})` : match
  })
}
function removePhoto(id: string) {
  retained.value = retained.value.filter(file => file.id !== id)
  draft.content = draft.content.replace(photoReference, (match, _alt, reference) => reference === id ? '' : match)
}
// 离开前保护尚未提交的金额与照片
async function canClose(){if(busy.value||adding.value)return false;if(!dirty.value)return true;try{await ElMessageBox.confirm(t('尚有未保存的内容，确定放弃本次编辑吗？'),t('离开编辑'),{type:'warning'});return true}catch{return false}}
// 关闭录入窗口
async function close(done?:()=>void){if(await canClose()){visible.value=false;done?.()}}
// 一次保存类型 分类 金额 时间 标签和可选照片
async function save(){if(busy.value||loading.value)return;if(!draft.accountId){ElMessage.warning(t('请先新建账户'));return}if(draft.kind==='transfer'&&!transferTargets.value.some(account=>account.id===draft.toAccountId)){ElMessage.warning(t('请选择不同的转入账户'));return}if(!draft.amount||!draft.occurredAt||draft.kind!=='transfer'&&!draft.categoryId){ElMessage.warning(t('请选择具体分类并填写金额'));return}busy.value=true;error.value='';const version=revision;try{await accountingApi.capture({...draft,occurredAt:draft.occurredAt.toISOString()},files.value.map(item=>item.file),retained.value.map(item=>item.id),draft.id||undefined);if(version!==revision)return;visible.value=false;emit('saved');ElMessage.success(t('已保存'))}catch(cause){error.value=cause instanceof Error?cause.message:t('保存失败')}finally{busy.value=false}}
// 浏览器或路由离开时确认未保存内容
function unload(event:BeforeUnloadEvent){if(visible.value&&dirty.value){event.preventDefault();event.returnValue=''}}
window.addEventListener('beforeunload',unload)
onBeforeRouteLeave(async()=>!visible.value||await canClose())
onBeforeRouteUpdate(async()=>!visible.value||await canClose())
onBeforeUnmount(()=>{revision++;clearFiles();stopCamera();window.removeEventListener('beforeunload',unload)})
</script>
<template>
  <el-dialog v-model="visible" :title="t(draft.id?'编辑记账':'记一笔')" width="min(620px, calc(100vw - 24px))" class="simple-accounting-dialog" :before-close="close" :close-on-click-modal="false" append-to-body destroy-on-close>
    <AccountingQuickEntry inline v-if="!draft.id&&context.templates?.length" :organization-id="organizationId" :context="context" :account-id="draft.accountId" @account-change="draft.accountId=$event;switchAccount()" @saved="visible=false;emit('saved')"/>
    <fieldset v-loading="loading" :disabled="busy" :inert="busy" class="simple-capture" @paste.capture="paste">
      <div class="capture-account">
        <label for="accounting-entry-account">{{t('账本')}}</label>
        <AccountPicker v-if="context.accounts.length" id="accounting-entry-account" v-model="draft.accountId" :accounts="context.accounts" :disabled="busy" @change="switchAccount"/>
        <span v-else>{{t('请先新建账户')}}</span>
        <el-button class="action-create" link @click="createAccount"><AppIcon name="plus" :size="16" />{{t('新建账户')}}</el-button>
      </div>
      <el-radio-group v-model="draft.kind" class="capture-kind" :aria-label="t('收支类型')" @change="changeKind">
        <el-radio-button value="expense">{{t('支出')}}</el-radio-button>
        <el-radio-button value="income">{{t('收入')}}</el-radio-button>
        <el-radio-button value="transfer">{{t('转账')}}</el-radio-button>
      </el-radio-group>
      <div class="simple-amount">
        <label>{{t('金额')}}</label>
        <div><el-select v-model="draft.currency" class="currency-select" :aria-label="t('币种')" @change="rememberCurrency(draft.currency,organizationId,auth.profile?.user.id||'')"><el-option v-for="currency in context.currencies||[]" :key="currency.code" :value="currency.code" :label="currency.name"/></el-select><el-input-number v-model="draft.amount" :formatter="formatAmount" :parser="parseAmount" :aria-label="t('金额')" :controls="false" :precision="currencyDecimals" :min="10**(-currencyDecimals)" :max="999999999999.99" placeholder="0.00"/></div>
        <button type="button" class="capture-camera" @click="openCamera"><AppIcon name="camera" :size="23"/><span>{{t('拍照')}}</span><small v-if="photos.length+files.length">{{photos.length+files.length}} / 5</small></button>
      </div>
      <div v-if="draft.kind==='transfer'" class="capture-transfer">
        <label>{{t('转入账户')}}</label>
        <el-select v-model="draft.toAccountId" :aria-label="t('转入账户')" :placeholder="t('请选择不同的转入账户')">
          <el-option v-for="account in transferTargets" :key="account.id" :value="account.id" :label="account.name"/>
        </el-select>
      </div>
      <section v-else class="capture-categories">
        <div class="capture-label">
          <span>{{t('分类')}}</span>
          <button type="button" class="category-picker-button" :aria-expanded="categoryPickerOpen" @click="categoryPickerOpen=!categoryPickerOpen;categoryQuery=''">
            {{categoryPath(draft.categoryId)||t('选择分类')}}<AppIcon name="chevron" :size="16"/>
          </button>
          <el-button class="action-create" link type="success" @click="openAdd"><AppIcon name="plus" :size="16" />{{t('新增分类')}}</el-button>
        </div>
        <div v-if="categoryPickerOpen" class="category-picker-panel">
          <el-input v-model="categoryQuery" clearable :aria-label="t('搜索分类名称或路径')" :placeholder="t('搜索分类名称或路径')"/>
          <div class="category-picker-results">
            <template v-if="categoryQuery.trim()">
              <button v-for="item in categoryMatches" :key="item.id" type="button" class="category-root" @click="chooseCategory(item.id)">{{categoryPath(item.id)}}</button>
              <p v-if="!categoryMatches.length" class="category-empty">{{t('没有匹配的分类')}}</p>
            </template>
            <template v-else>
              <div v-for="parent in parents" :key="parent.id" class="category-group">
                <button type="button" class="category-root" :class="{active:group===parent.id}" :aria-expanded="parentIds.has(parent.id) ? group===parent.id : undefined" @click="chooseGroup(parent.id)">
                  <AppIcon v-if="parentIds.has(parent.id)" name="chevron" :class="{'category-chevron-closed':group!==parent.id}" :size="15"/>
                  <span>{{parent.name}}</span><span v-if="draft.categoryId===parent.id" class="category-check" aria-hidden="true">✓</span>
                </button>
                <div v-if="group===parent.id&&children.length" class="category-children">
                  <button v-for="child in children" :key="child.id" type="button" :class="{selected:draft.categoryId===child.id}" @click="chooseCategory(child.id)">{{child.name}}<span v-if="draft.categoryId===child.id" aria-hidden="true">✓</span></button>
                </div>
              </div>
              <p v-if="!parents.length" class="category-empty">{{t('还没有分类 点击新增分类')}}</p>
            </template>
          </div>
        </div>
      </section>
      <div class="simple-fields">
        <label><span>{{t('发生时间')}}</span><el-date-picker v-model="draft.occurredAt" type="datetime" :clearable="false"/></label>
        <label><span>{{t('标签')}}</span><el-input v-model="draft.tags" maxlength="200"/></label>
      </div>
      <div v-if="context.historyTags?.length" class="capture-history-tags" :aria-label="t('历史标签')">
        <button v-for="tag in context.historyTags" :key="tag" type="button" @click="addTag(tag)">{{tag}}</button>
      </div>
      <label class="capture-note"><span>{{t('备注')}}</span><el-input v-model="draft.remark" maxlength="500"/></label>
      <label class="capture-note"><span>{{t('正文')}}</span><el-input v-model="draft.content" type="textarea" :rows="3"/></label>
      <section class="simple-photos"><div v-if="photos.length||files.length" class="photo-strip"><div v-for="photo in photos" :key="photo.id"><button class="photo-open" @click="preview=photo"><AccountingPhoto :file="photo"/></button><button class="photo-remove" :aria-label="t('删除图片')" @click="removePhoto(photo.id)">×</button></div><div v-for="(item,index) in files" :key="index"><img :src="item.url" :alt="item.file.name"/><button class="photo-remove" :aria-label="t('删除图片')" @click="removePending(index)">×</button></div></div></section>
      <input ref="picker" hidden type="file" accept="image/jpeg,image/png,image/webp,image/gif,image/bmp" multiple @change="pick"/>
    </fieldset><el-alert v-if="error" :title="error" type="error" :closable="false"/>
    <template #footer><el-button class="action-close" :disabled="busy" @click="close()"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button v-if="auth.can('accounting-templates:create')&&draft.kind!=='transfer'" class="template-save action-save" :disabled="busy" @click="saveTemplate"><AppIcon name="check" :size="16" />{{t('保存为模板')}}</el-button><el-button class="action-save" type="primary" :loading="busy" :disabled="loading" @click="save"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template>
  </el-dialog>
  <el-dialog v-model="addVisible" :title="t('新增分类')" width="400px" append-to-body :close-on-click-modal="false" :show-close="!adding"><el-form label-position="top"><el-form-item :label="t('所属大类')"><el-select v-if="!newGroup" v-model="newCategory.parentId"><el-option v-for="parent in ownParents" :key="parent.id" :label="parent.name" :value="parent.id"/></el-select><el-input v-else v-model="newCategory.groupName" :placeholder="t('输入新的大类名称')" maxlength="80"/><el-button link class="action-create" type="primary" @click="newGroup=!newGroup"><AppIcon name="plus" :size="16" />{{t(newGroup?'选择已有大类':'新建大类')}}</el-button></el-form-item><el-form-item :label="t('具体分类')" required><el-input v-model="newCategory.name" :placeholder="t('输入分类名称')" maxlength="80" @keyup.enter="addCategory"/></el-form-item></el-form><template #footer><el-button class="action-close" :disabled="adding" @click="addVisible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-save" type="primary" :loading="adding" @click="addCategory"><AppIcon name="check" :size="16" />{{t('保存')}}</el-button></template></el-dialog>
  <el-dialog v-model="cameraVisible" :title="t('拍照')" width="560px" append-to-body :close-on-click-modal="false"><div v-loading="cameraLoading" class="camera-view"><video v-if="!cameraError" ref="video" autoplay playsinline muted/><el-alert v-else :title="cameraError" type="warning" :closable="false"/></div><template #footer><el-button class="action-close" @click="cameraVisible=false"><AppIcon name="close" :size="16" />{{t('取消')}}</el-button><el-button class="action-import" @click="picker?.click();cameraVisible=false"><AppIcon name="upload" :size="16" />{{t('上传图片')}}</el-button><el-button v-if="!cameraError" type="primary" :disabled="cameraLoading||!cameraStream" @click="takePhoto"><AppIcon name="arrow" :size="16" />{{t('拍照')}}</el-button></template></el-dialog>
  <AttachmentPreview :model-value="preview" :load="accountingApi.file" @update:model-value="!$event&&(preview=null)"/>
</template>
<style scoped>
.currency-select{width:105px;flex-shrink:0}.capture-account{display:flex;align-items:center;gap:12px;margin:8px 0 20px;font-size:12px}.capture-account>.account-picker{flex:1}.capture-account>label,.capture-account>.el-button{flex-shrink:0}.capture-account>span{flex:1;color:var(--el-color-warning)}i{font-style:normal;color:var(--el-color-danger);margin-right:5px}.capture-camera{position:absolute;right:18px;top:18px;bottom:18px;width:74px;display:flex;flex-direction:column;justify-content:center;align-items:center;gap:7px;border:1px dashed var(--el-border-color);border-radius:9px;background:var(--el-bg-color);color:var(--el-text-color-secondary);cursor:pointer}.capture-camera small{font-size:10px}.template-save{margin-right:auto}.camera-view{min-height:220px}.camera-view video{display:block;width:100%;max-height:380px;object-fit:contain;border-radius:8px;background:#111}.simple-capture{border:0;margin:0;padding:12px 6px 0;min-width:0}.capture-kind{width:100%;display:flex;margin-bottom:24px}.capture-kind :deep(.el-radio-button){flex:1}.capture-kind :deep(.el-radio-button__inner){width:100%;padding:12px;font-size:14px}.capture-label{display:flex;align-items:center;justify-content:space-between;gap:12px;margin:0 0 12px;font-size:13px}.capture-label small{color:var(--el-text-color-placeholder);font-weight:400;font-size:11px;margin-left:6px}.category-children{display:flex;flex-wrap:wrap;gap:9px;padding:16px 0 10px;min-height:50px;align-content:flex-start}.category-children button{display:flex;gap:15px;align-items:center;padding:9px 16px;border:1px solid var(--el-border-color-light);border-radius:7px;background:var(--el-bg-color);color:var(--el-text-color-regular);font-size:13px;cursor:pointer}.category-children button.selected{border-color:var(--el-color-primary);background:var(--el-color-primary-light-9);color:var(--el-color-primary)}.simple-amount{position:relative;padding-right:110px!important;margin:18px 0 22px;padding:17px 18px;border-radius:10px;background:var(--el-fill-color-extra-light);border:1px solid var(--el-border-color-lighter)}.simple-amount>label{font-size:12px;color:var(--el-text-color-secondary)}.simple-amount>div{display:flex;gap:10px;align-items:center;font-size:27px;margin-top:8px}.simple-amount .el-input-number{flex:1}.simple-amount :deep(.el-input__wrapper){box-shadow:none!important;background:transparent;padding:0}.simple-amount :deep(input){text-align:left;font-size:32px;font-weight:550}.simple-fields{display:grid;grid-template-columns:1.2fr 1fr;gap:16px}.simple-fields>label>span{display:block;font-size:12px;color:var(--el-text-color-secondary);margin-bottom:9px}.simple-fields :deep(.el-date-editor){width:100%}.simple-photos{margin-top:12px}.photo-strip{display:flex;gap:10px;flex-wrap:wrap;margin-top:12px}.photo-strip>div{position:relative;width:80px;height:80px}.photo-strip :deep(img){width:80px;height:80px;object-fit:cover;border-radius:8px;display:block}.photo-open{padding:0;border:0;background:none;cursor:pointer}.photo-remove{position:absolute;right:-5px;top:-5px;background:#fff;border:1px solid var(--el-border-color);border-radius:50%;width:20px;height:20px;padding:0;cursor:pointer;color:var(--el-color-danger)}
.capture-kind { margin-bottom: 12px; }
.capture-account { flex-wrap: wrap; }
.capture-account > .account-picker { min-width: 140px; }
.simple-amount { margin: 12px 0 18px; background: color-mix(in srgb, #54956e 9%, var(--el-bg-color)); }
.capture-camera { border-style: solid; background: color-mix(in srgb, #54956e 14%, var(--el-bg-color)); color: var(--el-text-color-primary); }
.capture-categories, .capture-transfer { margin-bottom: 16px; }
.capture-label, .capture-transfer { display: flex; align-items: center; gap: 10px; }
.capture-label > span, .capture-transfer > label { flex: 0 0 auto; font-size: 13px; }
.capture-transfer > .el-select, .category-picker-button { flex: 1; min-width: 0; }
.category-picker-button, .category-root { display: flex; align-items: center; gap: 8px; padding: 9px 12px; color: var(--el-text-color-primary); font: inherit; text-align: left; cursor: pointer; }
.category-picker-button { justify-content: space-between; min-height: 38px; border: 1px solid var(--el-border-color-lighter); border-radius: 10px; background: color-mix(in srgb, #54956e 9%, var(--el-bg-color)); }
.category-picker-button > svg { flex-shrink: 0; }
.category-picker-panel { padding: 9px; border: 1px solid var(--el-border-color-lighter); border-radius: 12px; }
.category-picker-results { max-height: min(42vh, 340px); overflow-y: auto; }
.category-root { width: 100%; min-height: 40px; border: 0; border-bottom: 1px solid var(--el-border-color-lighter); background: transparent; }
.category-root:hover, .category-root.active { background: color-mix(in srgb, #54956e 8%, var(--el-bg-color)); }
.category-chevron-closed { transform: rotate(-90deg); }
.category-check { margin-left: auto; color: #39805d; }
.category-children { min-height: 0; padding: 8px 10px; gap: 7px; }
.category-children button, .capture-history-tags button { padding: 7px 12px; border: 1px solid transparent; border-radius: 9px; background: color-mix(in srgb, #54956e 10%, var(--el-bg-color)); color: var(--el-text-color-primary); cursor: pointer; }
.category-children button.selected { border-color: #54956e; background: color-mix(in srgb, #54956e 21%, var(--el-bg-color)); color: var(--el-text-color-primary); }
.category-empty { margin: 12px 6px; color: var(--el-text-color-secondary); }
.capture-history-tags { display: flex; gap: 6px; margin-top: 9px; overflow-x: auto; }
.capture-history-tags button { flex: 0 0 auto; font-size: 12px; }
.capture-note { display: block; margin-top: 13px; }
.capture-note > span { display: block; margin-bottom: 6px; color: var(--el-text-color-secondary); }
@media (max-width: 540px) {
  .simple-fields { grid-template-columns: 1fr; gap: 10px; }
  .simple-amount { padding: 12px !important; padding-right: 76px !important; }
  .simple-amount > div { gap: 8px; }
  .simple-amount :deep(input) { font-size: 24px; }
  .capture-camera { right: 10px; top: 10px; bottom: 10px; width: 58px; }
}
</style>
<style>.simple-accounting-dialog{border-radius:14px!important;margin-top:5vh!important;max-height:90vh;display:flex;flex-direction:column}.simple-accounting-dialog .el-dialog__body{overflow:auto;min-height:0}.simple-accounting-dialog .el-dialog__header,.simple-accounting-dialog .el-dialog__footer{flex-shrink:0}.simple-accounting-dialog .el-dialog__header{padding-bottom:20px}.simple-accounting-dialog .el-dialog__footer{padding-top:24px}</style>
