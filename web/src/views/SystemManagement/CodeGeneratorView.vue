<script setup lang="ts">
// 默认展示可查询的历史列表 添加时打开完整生成表单
import { ref } from 'vue'
import { t } from '@/i18n'
import CodeGenerationHistory from '@/components/CodeGenerationHistory.vue'
import CodeGeneratorForm from '@/components/CodeGeneratorForm.vue'
const history = ref<InstanceType<typeof CodeGenerationHistory>>()
const form = ref<InstanceType<typeof CodeGeneratorForm>>()
const adding = ref(false)
</script>
<template>
  <section class="resource-page">
    <CodeGenerationHistory ref="history" @add="adding = true" />
    <el-dialog
      v-model="adding"
      :title="t('添加代码生成')"
      width="95%"
      top="3vh"
      destroy-on-close
      :close-on-click-modal="false"
      :close-on-press-escape="!form?.busy"
      :show-close="!form?.busy"
    >
      <CodeGeneratorForm ref="form" @changed="history?.reload()" />
    </el-dialog>
  </section>
</template>
