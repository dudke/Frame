<script setup lang="ts">
import {computed,onBeforeUnmount,ref,watch} from 'vue'
import type {GameBoard} from '@/api/Games/Shared'
import {t} from '@/i18n'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import {saveBlob} from '@/components/Common/Files/download'
const props=defineProps<{board:GameBoard;result:string;startedAt:string}>()
const step=ref(0),speed=ref(1),playing=ref(false)
const steps=computed(()=>props.board.steps||[])
const cells=computed(()=>{const result=Array<number>(225).fill(0);for(let i=0;i<step.value;i++){const move=steps.value[i]!;result[move.index]=i%2+1}return result})
const moveNumbers=computed(()=>{const numbers=Array<number>(225).fill(0);steps.value.forEach((move,index)=>{numbers[move.index]=Math.floor(index/2)+1});return numbers})
const last=computed(()=>steps.value[step.value-1]?.index)
let timer:ReturnType<typeof setInterval>|undefined,position=0,previous=0
function pause(){playing.value=false;clearInterval(timer);timer=undefined}
function seek(value:number){pause();step.value=value;position=steps.value[value-1]?.seconds||0}
function play(){
  if(playing.value){pause();return}
  if(!steps.value.length)return
  if(step.value===steps.value.length)seek(0)
  playing.value=true;previous=performance.now()
  timer=setInterval(()=>{const now=performance.now();position+=(now-previous)/1000*speed.value;previous=now
    while(step.value<steps.value.length&&steps.value[step.value]!.seconds<=position)step.value++
    if(step.value===steps.value.length)pause()
  },50)
}
function save(){saveBlob(new Blob([JSON.stringify({format:'frame-gomoku',version:1,startedAt:props.startedAt,result:props.result,board:props.board},null,2)],{type:'application/json'}),'五子棋棋谱-'+props.startedAt.replace(/[:.]/g,'-')+'.json')}
watch(()=>props.board,()=>seek(0))
onBeforeUnmount(pause)
</script>
<template>
  <el-alert v-if="!steps.length" :title="t('此历史对局未记录落子顺序，无法逐步回放；新对局会自动保存棋谱。')" type="info" :closable="false"/>
  <template v-else><div class="replay-controls"><el-button type="primary" @click="play" ><AppIcon :name="playing?'pause':'play'" :size="16"/>{{t(playing?'暂停':'播放')}}</el-button><el-button class="action-restart" type="warning" @click="seek(0)"><AppIcon name="restart" :size="16"/>{{t('从头回放')}}</el-button><el-select v-model="speed" :aria-label="t('播放倍速')" style="width:125px"><el-option v-for="value in [1,1.25,1.5,2,3,5]" :key="value" :value="value" :label="value+'×'"/></el-select><el-button class="action-save" type="success" @click="save"><AppIcon name="check" :size="16"/>{{t('保存棋谱')}}</el-button></div>
  <div class="replay-progress"><span>{{t('步数')}} {{step}} / {{steps.length}}</span><el-slider :model-value="step" :max="steps.length" :aria-label="t('回放进度')" @update:model-value="seek(Number($event))"/></div>
  <div class="replay-layout"><div class="replay-board" :aria-label="t('五子棋棋盘')"><div v-for="(cell,index) in cells" :key="index" class="point"><span v-if="cell" :class="[cell===1?'black':'white',{last:index===last}]">{{moveNumbers[index]}}</span></div></div>
  <ol class="move-list" :aria-label="t('落子记录')"><li v-for="(move,index) in steps" :key="index"><button :class="{selected:index===step-1}" @click="seek(index+1)"><i :class="index%2===0?'black':'white'"/><span>{{Math.floor(index/2)+1}}. {{String.fromCharCode(65+move.index%15)}}{{Math.floor(move.index/15)+1}}</span><small>{{move.seconds}}s</small></button></li></ol></div></template>
</template>
<style scoped>
.replay-controls{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.replay-progress{display:flex;align-items:center;gap:24px;margin:20px 0}.replay-progress>span{white-space:nowrap}.replay-layout{display:grid;grid-template-columns:minmax(0,1fr) 155px;gap:20px}.replay-board{display:grid;grid-template-columns:repeat(15,1fr);padding:16px;background:#dfbb83;border:8px solid #c69a59;border-radius:12px;box-shadow:0 8px 24px #4a321922}.point{aspect-ratio:1;display:grid;place-items:center;background:linear-gradient(transparent 48%,#97703d 49%,#97703d 51%,transparent 52%),linear-gradient(90deg,transparent 48%,#97703d 49%,#97703d 51%,transparent 52%)}.point span{width:90%;height:90%;border-radius:50%;display:grid;place-items:center;font-size:clamp(8px,1.5vw,13px);box-shadow:1px 3px 4px #0004}.black{background:radial-gradient(at 30% 25%,#626262,#111);color:#fff}.white{background:radial-gradient(at 30% 25%,#fff,#ddd);color:#222}.point .last{outline:2px solid #d36b26;outline-offset:1px}.move-list{list-style:none;margin:0;padding:0;max-height:540px;overflow:auto}.move-list button{width:100%;display:flex;align-items:center;gap:8px;padding:10px;border:0;border-radius:6px;background:transparent;color:var(--el-text-color-primary);cursor:pointer}.move-list .selected{background:var(--el-color-primary-light-9)}.move-list i{height:14px;width:14px;border-radius:50%;border:1px solid #888}.move-list small{margin-left:auto;color:var(--el-text-color-secondary)}@media(max-width:650px){.replay-layout{grid-template-columns:1fr}.move-list{max-height:150px}}
</style>
