<script setup lang="ts">
import type { CoupleRecord, CoupleContent } from '@/api/Personal/Couple/couple'
import AppIcon from '@/components/Common/Ui/AppIcon.vue'
import { t } from '@/i18n'
defineProps<{record:CoupleRecord}>()
const groups:{title:string;icon:string;fields:{key:keyof CoupleContent;name:string}[]}[]=[
  {title:'饮食习惯',icon:'couple-wish',fields:[{key:'taste',name:'口味'},{key:'avoid',name:'忌口'},{key:'allergies',name:'过敏信息'}]},
  {title:'穿戴尺码',icon:'couple-profile',fields:[{key:'clothing',name:'衣服尺码'},{key:'shoe',name:'鞋码'}]},
  {title:'喜好与心意',icon:'couple-gift',fields:[{key:'preferences',name:'喜好'},{key:'giftClues',name:'礼物线索'}]},
]
</script>
<template>
  <div class="profile-detail">
    <header><img v-if="record.content.avatarData" :src="record.content.avatarData" class="profile-avatar" :alt="record.creatorName"/><AppIcon v-else name="couple-profile" :size="38"/><div><small>{{t(record.mine?'我的档案':'对象档案')}}</small><h2>{{record.creatorName}}</h2></div></header>
    <div class="profile-grid"><section v-for="group in groups" :key="group.title"><h3><AppIcon :name="group.icon" :size="18"/>{{t(group.title)}}</h3><dl><div v-for="field in group.fields" :key="field.key"><dt>{{t(field.name)}}</dt><dd>{{record.content[field.key]||''}}</dd></div></dl></section>
    <section><h3>{{t('左右眼检查记录')}} <small>D</small></h3><p v-if="!record.content.eyeRecords?.length">{{t('暂无检查记录')}}</p><div v-for="(eye,index) in record.content.eyeRecords" :key="index" class="eye"><strong>{{eye.date}}</strong><div class="eye-grid"><span>{{t('项目')}}</span><span>{{t('左眼')}}</span><span>{{t('右眼')}}</span><span>{{t('视力')}}</span><span>{{eye.leftVision||''}}</span><span>{{eye.rightVision||''}}</span><span>{{t('散光')}}</span><span>{{eye.leftAstigmatism??''}}</span><span>{{eye.rightAstigmatism??''}}</span></div></div></section></div>
    <section v-if="record.content.notes"><h3>{{t('备注')}}</h3><p>{{record.content.notes}}</p></section>
  </div>
</template>
<style scoped>
.profile-avatar{width:64px;height:64px;border-radius:50%;object-fit:cover}
header{display:flex;gap:18px;align-items:center;background:linear-gradient(120deg,#e8f2ec,#f6f8ef);padding:24px;border-radius:18px;color:#41664c;margin-bottom:18px}header h2{margin:6px 0 0}.profile-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px}section{border:1px solid #e5ece6;border-radius:16px;padding:18px;margin-bottom:12px}h3{display:flex;align-items:center;gap:8px;font-size:15px;margin:0 0 12px}dl{margin:0}dl>div{display:flex;gap:18px;padding:12px 0;border-bottom:1px solid #eff3ef}dt{color:#819084;flex:none}dd{margin:0;text-align:right;flex:1;white-space:pre-wrap;overflow-wrap:anywhere}p{white-space:pre-wrap;line-height:1.8}.eye{padding:12px;background:#f6f9f6;border-radius:12px;margin-top:10px}.eye-grid{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;text-align:center;margin-top:12px}@media(max-width:700px){.profile-grid{grid-template-columns:1fr}}
</style>
