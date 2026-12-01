import { Node } from '@tiptap/core'

export const noteImagePattern = /!\[([^\]]*)\]\((attachment(?:-upload)?:\/\/[\w-]+)\)/g

export function noteImage(resolveSource:(ref:string)=>Promise<string|undefined>) {
  return Node.create({
    name:'noteImage',
    group:'inline',
    inline:true,
    atom:true,
    draggable:true,
    addAttributes(){return {reference:{default:''},alt:{default:''}}},
    markdownTokenName:'image',
    parseMarkdown(token,helpers){
      return helpers.createNode('noteImage',{reference:token.href||'',alt:token.text||''})
    },
    renderMarkdown(node){
      const alt=String(node.attrs?.alt||'').replace(/[\[\]\r\n]/g,' ')
      return '!['+alt+']('+String(node.attrs?.reference||'')+')'
    },
    parseHTML(){
      return [{tag:'span[data-note-image]',getAttrs:element=>({
        reference:element.getAttribute('data-note-image')||'',alt:element.textContent||'',
      })}]
    },
    renderHTML({node}){return ['span',{'data-note-image':node.attrs.reference},node.attrs.alt||'图片']},
    addNodeView(){
      return ({node})=>{
        const dom=document.createElement('span')
        dom.className='inline-note-image'
        dom.contentEditable='false'
        dom.textContent=node.attrs.alt||'图片'
        let disposed=false
        void resolveSource(String(node.attrs.reference)).then(src=>{
          if(!src||disposed)return
          const img=document.createElement('img')
          img.src=src
          img.alt=node.attrs.alt||'图片'
          dom.replaceChildren(img)
        }).catch(()=>{})
        return {dom,destroy(){disposed=true}}
      }
    },
  })
}
