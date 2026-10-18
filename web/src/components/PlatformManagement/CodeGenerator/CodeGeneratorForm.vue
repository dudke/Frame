<!-- 代码生成结构表单；业务状态和请求由页面提供。 -->
<script setup lang="ts">
import { reactive, toRefs } from 'vue'
import { t } from '@/i18n'
import AppIcon from '@/components/common/ui/AppIcon.vue'
import ReferenceSelect from '@/components/common/resource/ReferenceSelect.vue'
import SchemaFields from '@/components/PlatformManagement/CodeGenerator/SchemaFields.vue'
import CodePreview from '@/components/PlatformManagement/CodeGenerator/CodePreview.vue'
import type { Ref, ComputedRef } from 'vue'
import { useAuthStore } from '@/stores/auth'
import type { GeneratedFile } from '@/components/PlatformManagement/CodeGenerator/CodePreview.vue'
import type { SchemaField } from '@/components/PlatformManagement/CodeGenerator/SchemaFields.vue'
interface GeneratorFormState {
  auth: ReturnType<typeof useAuthStore>
  mode: Ref<string>
  form: {
    tableName: string
    isBusinessTable: boolean
    description: string
    englishName: string
    remark: string
    parentMenuId: string | null
    createMenu: boolean
    fields: SchemaField[]
    indexFields: string[]
    detailTableName: string
    detailDescription: string
    detailFields: SchemaField[]
    detailIndexFields: string[]
  }
  files: Ref<GeneratedFile[]>
  previewReady: Ref<boolean>
  generated: Ref<string[]>
  busy: Ref<boolean>
  parsing: Ref<boolean>
  error: Ref<string>
  indexesEnabled: ComputedRef<boolean>
  mainIndexFields: ComputedRef<{ name: string; description: string }[]>
  detailIndexFields: ComputedRef<{ name: string; description: string }[]>
  preview: () => Promise<void>
  generate: () => Promise<void>
}
const props = defineProps<{ state: GeneratorFormState; hidePreview?: boolean }>()
const emit=defineEmits<{previewed:[]}>()
/**
 * 完成有效预览后通知页面切换页签
 * @returns 预览完成任务
 */
async function previewAndOpen(){await props.state.preview();if(props.state.previewReady.value)emit('previewed')}
const {
  auth,
  mode,
  form,
  files,
  previewReady,
  generated,
  busy,
  parsing,
  error,
  indexesEnabled,
  mainIndexFields,
  detailIndexFields,
  preview,
  generate,
} = toRefs(reactive(props.state))
</script>
<template>
  <section class="generator-page">
    <p class="generator-introduction">
      {{
        t(
          '手工定义表结构，生成实体、契约、验证器、仓储、业务服务、接口及前端页面配置。已有文件和表不会覆盖。',
        )
      }}
    </p>
    <fieldset :disabled="busy || parsing" class="generator-fieldset">
      <div class="generator-section">
      <h3>{{t('基本信息')}}</h3>
      <el-form label-position="right" label-width="110px" class="generator-form">
        <el-form-item :label="t('生成类型')" required
          ><el-select v-model="mode"
            ><el-option :label="t('单表')" value="single" /><el-option
              :label="t('主子表')"
              value="master" /></el-select
        ></el-form-item>
        <el-form-item :label="t('表名称')" required
          ><el-input v-model="form.tableName"
        /></el-form-item>
        <el-form-item :label="t('中文名称')" required
          ><el-input v-model="form.description"
        /></el-form-item>
        <el-form-item :label="t('英文名称')"
          ><el-input v-model="form.englishName"
        /></el-form-item>
        <el-form-item :label="t('是否业务表')"
          ><el-switch
            v-model="form.isBusinessTable"
            :active-text="t('组织业务表')"
            :inactive-text="t('主库配置表')"
        /></el-form-item>
        <el-form-item :label="t('生成菜单')"><el-switch v-model="form.createMenu" /></el-form-item>
        <el-form-item v-if="form.createMenu" :label="t('上级菜单')" required
          ><ReferenceSelect v-model="form.parentMenuId" resource="menus" :directories-only="true"
        /></el-form-item>
        <el-form-item :label="t('备注')" class="form-wide"
          ><el-input v-model="form.remark" type="textarea" :autosize="{ minRows: 3, maxRows: 6 }"
        /></el-form-item>
      </el-form>
      </div>
      <div class="generator-section">
      <h3><span class="required-mark">*</span> {{ t('主表字段') }}</h3>
      <SchemaFields v-model="form.fields" @parsing="parsing = $event" />
      <el-form label-position="right" label-width="110px" class="generator-form">
        <el-form-item :label="t('主表索引')" class="form-wide">
          <el-select
            v-model="form.indexFields"
            multiple
            filterable
            :disabled="!indexesEnabled || busy || parsing"
            :placeholder="t('先预览代码，再选择索引字段')"
          >
            <el-option
              v-for="field in mainIndexFields"
              :key="field.name"
              :label="t(field.description) + ' (' + field.name + ')'"
              :value="field.name"
            />
          </el-select>
          <span v-if="form.indexFields.length">{{ form.indexFields.join(', ') }}</span>
        </el-form-item>
      </el-form>
      </div>
      <template v-if="mode === 'master'">
        <div class="generator-section">
        <h3>{{ t('子表') }}</h3>
        <el-form label-position="right" label-width="110px" class="generator-form"
          ><el-form-item :label="t('子表名称')" required
            ><el-input
              v-model="form.detailTableName" /></el-form-item
          ><el-form-item :label="t('子表中文名称')" required
            ><el-input
              v-model="form.detailDescription" /></el-form-item
        ></el-form>
        <SchemaFields v-model="form.detailFields" @parsing="parsing = $event" />
        <el-form label-position="right" label-width="110px" class="generator-form">
          <el-form-item :label="t('子表索引')" class="form-wide">
            <el-select
              v-model="form.detailIndexFields"
              multiple
              filterable
              :disabled="!indexesEnabled || busy || parsing"
              :placeholder="t('先预览代码，再选择索引字段')"
            >
              <el-option
                v-for="field in detailIndexFields"
                :key="field.name"
                :label="t(field.description) + ' (' + field.name + ')'"
                :value="field.name"
              />
            </el-select>
            <span v-if="form.detailIndexFields.length">{{
              form.detailIndexFields.join(', ')
            }}</span>
          </el-form-item>
        </el-form>
        <p>
          {{
            t('主子表通过主表弹窗保存明细，保存失败不会保留本次修改。主子表暂不支持 Excel 导入。')
          }}
        </p>
        </div>
      </template>
      <p>{{ t('所选字段按顺序组成一个普通联合索引，最多三十二个；调整后需重新预览代码。') }}</p>
    </fieldset>
    <el-alert v-if="error" :title="t(error)" type="error" :closable="false" show-icon />
    <div class="generator-actions">
      <el-button type="info" :loading="busy || parsing" @click="previewAndOpen"
        ><AppIcon name="search" :size="16" />{{ t('预览代码') }}</el-button
      ><el-button type="primary" :disabled="busy || parsing || !previewReady" @click="generate"
        ><AppIcon name="code" :size="16" />{{ t('一键生成前后端') }}</el-button
      >
    </div>
    <CodePreview v-if="files.length && !hidePreview" :files="files" />
    <template v-if="generated.length"
      ><el-alert
        :title="
          t('生成成功，请重新构建并重启后端，前端构建工具会发现新页面。新建表由后端结构同步创建。')
        "
        type="success"
        :closable="false"
      />
      <ul>
        <li v-for="file in generated" :key="file">{{ t(file) }}</li>
      </ul></template
    >
  </section>
</template>
<style scoped>
.generator-page{padding:0}.generator-introduction{margin:0 0 16px;font-size:13px;line-height:1.8;color:var(--text-muted)}.generator-fieldset{display:flex;flex-direction:column;gap:18px;margin:0}.generator-section{padding:22px 24px 10px;border:1px solid var(--el-border-color-light);border-radius:12px;background:var(--el-bg-color);min-width:0}.generator-section h3{font-size:15px;margin:0 0 20px;padding-bottom:12px;border-bottom:1px solid var(--el-border-color-lighter);font-weight:600}.generator-section p,.generator-fieldset > p{font-size:12px;line-height:1.8;color:var(--text-muted);margin:8px 0 14px}.generator-section :deep(.generator-form){gap:0 28px}.generator-section :deep(.el-form-item){margin-bottom:20px}.generator-section :deep(.el-form-item__content){min-width:0}.generator-section :deep(.schema-editor){margin-bottom:20px}.generator-section :deep(.schema-scroll){border:1px solid var(--el-border-color-light);border-radius:8px}.generator-section :deep(.schema-table){margin:0}.generator-page > .generator-actions{position:sticky;bottom:0;z-index:2;justify-content:flex-end;margin:20px 0 0;padding:16px 20px;border:1px solid var(--el-border-color-light);border-radius:10px;background:var(--el-bg-color);box-shadow:0 -4px 16px rgba(30,50,80,.04)}@media(max-width:760px){.generator-section{padding:18px 14px 6px}.generator-section :deep(.generator-form){grid-template-columns:1fr}.generator-page > .generator-actions{padding:12px}}
</style>
