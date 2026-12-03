<script setup lang="ts">
import {ref,watch} from 'vue'
import {t} from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
const props=defineProps<{title:string;moves:number;winner:number;seconds?:number;message?:string}>()
const visible=ref(true)
watch(()=>[props.title,props.moves],()=>{visible.value=true})
</script>
<template>
  <el-dialog v-model="visible" :title="t('对局结束')" width="min(540px,92vw)" align-center append-to-body :close-on-click-modal="false">
    <div class="game-result" role="status" aria-live="polite">
      <div class="result-medal"><AppIcon name="trophy" :size="34"/></div>
      <div>
        <span class="result-eyebrow">{{t('对局结束')}}</span><h2>{{t(title)}}</h2>
        <p>{{t('步数')}} {{moves}}<template v-if="seconds !== undefined"> · {{seconds}} {{t('秒')}}</template></p>
        <p v-if="message">{{t(message)}}</p>
        <p>{{t(moves === 0 ? '本局未落子，不计入我的记录。' : '在历史记录中查看逐步棋谱')}}</p>
      </div>
      <div v-if="winner" class="result-stone" :class="winner===2?'white':'black'"></div>
    </div>
    <template #footer><el-button class="action-view" @click="visible=false"><AppIcon name="search" :size="16"/>{{t('继续查看棋盘')}}</el-button></template>
  </el-dialog>
</template>
<style scoped>.game-result{display:flex;align-items:center;gap:20px;padding:24px 28px;margin:20px 0;border:1px solid #dcba6b;border-radius:20px;background:linear-gradient(120deg,#fff8df,#f1e5c8);color:#664a1c;box-shadow:0 8px 24px #9b753818}.result-medal{display:grid;place-items:center;background:#f0d796;width:64px;height:64px;border-radius:50%;flex-shrink:0}.result-eyebrow{font-size:11px;letter-spacing:3px}.game-result h2{margin:6px 0;font-size:28px}.game-result p{font-size:13px;margin:0;line-height:1.8}.result-stone{margin-left:auto;width:48px;height:48px;border-radius:50%;box-shadow:0 6px 10px #0003;flex-shrink:0}.black{background:radial-gradient(at 30% 25%,#777,#111)}.white{background:radial-gradient(at 30% 25%,#fff,#ddd)}@media(max-width:550px){.game-result{gap:12px;padding:20px}.result-stone{display:none}.game-result h2{font-size:23px}}</style>
