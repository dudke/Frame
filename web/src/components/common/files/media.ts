// 附件只按明确的文件类型预览 不执行 HTML 或 SVG 中的脚本
export function previewKind(name: string): 'image' | 'pdf' | 'text' | 'audio' | 'video' | 'download' {
  const extension = name.split('.').pop()?.toLowerCase() || ''
  if (['png','jpg','jpeg','gif','webp','avif','bmp'].includes(extension)) return 'image'
  if (extension === 'pdf') return 'pdf'
  if (['md','markdown','txt','csv','tsv','json','xml','log','yaml','yml','js','ts','cs','css','sql','ini'].includes(extension)) return 'text'
  if (['mp3','wav','ogg','m4a','flac'].includes(extension)) return 'audio'
  if (['mp4','webm','ogv','mov'].includes(extension)) return 'video'
  return 'download'
}
// 取得预览文件使用的内容类型
export function previewMime(name: string) {
  const extension = name.split('.').pop()?.toLowerCase() || ''
  return ({ png:'image/png', jpg:'image/jpeg', jpeg:'image/jpeg', gif:'image/gif', webp:'image/webp', avif:'image/avif', bmp:'image/bmp', pdf:'application/pdf', mp3:'audio/mpeg', wav:'audio/wav', ogg:'audio/ogg', m4a:'audio/mp4', flac:'audio/flac', mp4:'video/mp4', webm:'video/webm', ogv:'video/ogg', mov:'video/quicktime' } as Record<string,string>)[extension] || 'application/octet-stream'
}
// 将文件字节数转换为易读的容量文本
export function fileSize(length: string | number) {
  const value = Number(length)
  return value >= 1048576 ? (value / 1048576).toFixed(1) + ' MB' : value >= 1024 ? (value / 1024).toFixed(1) + ' KB' : value + ' B'
}
