'use strict';
(() => {
 const fontStacks={
  default:'',
  segoe:"'Segoe UI',sans-serif",
  arial:"Arial,Helvetica,sans-serif",
  verdana:"Verdana,Geneva,sans-serif",
  trebuchet:"'Trebuchet MS',sans-serif",
  tahoma:"Tahoma,Verdana,sans-serif",
  georgia:"Georgia,serif",
  consolas:"Consolas,'Cascadia Mono',monospace"
 };
 const icons={
  lumni:'M12 0 15 9 24 12 15 15 12 24 9 15 0 12 9 9Z',
  tiktok:'M14 2h4a6 6 0 0 0 5 5v4a10 10 0 0 1-5-2v7a7 7 0 1 1-8-7v4a3 3 0 1 0 4 3Z',
  kick:'M3 2h6v7h3V6h3V2h6v6h-3v3h-3v2h3v3h3v6h-6v-4h-3v-3H9v7H3Z',
  youtube:'M23 7a3 3 0 0 0-2.1-2.1C19 4.4 12 4.4 12 4.4s-7 0-8.9.5A3 3 0 0 0 1 7a31 31 0 0 0-.5 5 31 31 0 0 0 .5 5 3 3 0 0 0 2.1 2.1c1.9.5 8.9.5 8.9.5s7 0 8.9-.5A3 3 0 0 0 23 17a31 31 0 0 0 .5-5 31 31 0 0 0-.5-5ZM9.7 15.4V8.6l6 3.4Z'
 };
 const clsMap={lumni:'lm',tiktok:'tt',kick:'kk',youtube:'yt'};
 const el=(tag,cls,txt)=>{const n=document.createElement(tag);n.className=cls;if(txt)n.textContent=txt;return n};
 const mentionRx=/(^|[\s(\["',:;])(@[a-zA-Z0-9_.\u00C0-\u024F\u0400-\u04FF-]+)/g;
 function appendTaggedText(container,str){
  let last=0,m;
  mentionRx.lastIndex=0;
  while((m=mentionRx.exec(str))!==null){
   const before=str.slice(last,m.index)+m[1];
   if(before)container.append(document.createTextNode(before));
   container.append(el('span','mention',m[2]));
   last=m.index+m[0].length;
  }
  const tail=str.slice(last);
  if(tail)container.append(document.createTextNode(tail));
 }
 const safeMedia=u=>typeof u==='string'&&u.length<1500&&(/^https:\/\//i.test(u)||/^\/media\/[a-zA-Z0-9_-]{1,64}$/.test(u))?u:'';
 function mediaNode(m,onLoad){
  const url=safeMedia(m.media);
  if(url){
    const wrap=el('div','media-wrap');
    const img=el('img','media-img');
    img.alt=m.mediaKind==='gif'?'GIF':'Resim';
    img.referrerPolicy='no-referrer';
    img.decoding='async';
    img.onload=()=>{if(img.naturalWidth>0&&onLoad)onLoad();};
    img.onerror=()=>wrap.remove();
    img.src=url;
    wrap.append(img);
    return wrap;
  }
  if(m.mediaPending){
    return el('div','media-loading',m.mediaKind==='gif'?'GIF yükleniyor…':'Resim yükleniyor…');
  }
  return null;
 }
 function row(m,c,fresh,onMediaLoad) {
  const a=el('article','row '+(clsMap[m.platform]||'lm')+(m.kind==='gift'?' gift':'')+(fresh&&c.motion?' fresh':''));
  if(c.avatar) {
    const ch=(Array.from(m.user||'?')[0]||'?').toLocaleUpperCase('tr');
    const portrait=el('span','avatar',ch);
    if(m.avatar && /^https:\/\//i.test(m.avatar)){
      const img=el('img',''); img.alt='';img.referrerPolicy='no-referrer';img.decoding='async';
      img.onload=()=>{if(img.naturalWidth>0&&img.naturalHeight>0)portrait.replaceChildren(img);};
      img.src=m.avatar;
    }
    a.append(portrait);
  }
  const body=el('div','copy'),by=el('header','by');
  const logo=document.createElementNS('http://www.w3.org/2000/svg','svg');
  logo.setAttribute('class','mark'); logo.setAttribute('viewBox','0 0 24 24');
  const mark=document.createElementNS(logo.namespaceURI,'path');
  mark.setAttribute('fill','currentColor');mark.setAttribute('fill-rule','evenodd');mark.setAttribute('d',icons[m.platform]||icons.lumni);logo.append(mark);
  by.append(logo,el('bdi','name',m.user));
  if(c.badges && Array.isArray(m.tags))for(const t of m.tags)if(t)by.append(el('span','tag',t));
  if(c.badges && m.level>0)by.append(el('span','label','★ '+m.level));
  if(c.badges && m.mod)by.append(el('span','label','MOD'));
  if(c.timestamps){
    const stamp=m.ts?new Date(m.ts).toLocaleTimeString('tr-TR',{hour:'2-digit',minute:'2-digit'}):'21:45';
    by.append(el('span','time',stamp));
  }
  body.append(by);
  if(m.text){
    const text=el('div','comment');text.dir='auto';appendTaggedText(text,m.text);body.append(text);
  }
  if(c.media!==false){
    const mn=mediaNode(m,onMediaLoad);
    if(mn)body.append(mn);
  }
  a.append(body);
  return a;
 }
 function makeStream(container) {
  let cfg, rows=[], expiration=0;
  const nodes=new Map();
  function fit(){
    const top=container.getBoundingClientRect().top;
    const last=container.lastElementChild;
    for(const node of nodes.values()){
      const clipped=node!==last && node.getBoundingClientRect().top<top;
      node.style.visibility=clipped?'hidden':'visible';
    }
  }
  new ResizeObserver(fit).observe(container);
  function draw(newRows) {
    clearTimeout(expiration);
    if(!cfg)return;
    const now=Date.now();
    const life=m=>m.demo?Infinity:m.ts+(m.kind==='test'?8000:cfg.duration?cfg.duration*1000:Infinity);
    const visible=rows.filter(m=>{
      if(cfg.source!=='all'&&cfg.source!==m.platform)return false;
      if(!cfg.gifts&&m.kind==='gift')return false;
      if(cfg.media===false&&!m.text)return false;
      return life(m)>now;
    }).slice(-cfg.limit);
    for(const [m,n] of nodes) if(!visible.includes(m)){n.remove();nodes.delete(m);}
    let next=Infinity;
    for(const m of visible) {
      next=Math.min(next,life(m));
      if(!nodes.has(m)){
        const n=row(m,cfg,newRows?.includes(m),fit);
        nodes.set(m,n);container.append(n);
      }
    }
    fit();
    if(isFinite(next)) expiration=setTimeout(()=>draw(),Math.max(12,next-now+5));
  }
  return {
    set(c){
      cfg=c;container.dataset.theme=c.theme;
      container.style.setProperty('--size',c.size+'px');
      container.style.setProperty('--alpha',c.opacity/100);
      const stack=fontStacks[c.font||'default']||'';
      if(stack)container.style.setProperty('--font',stack);
      else container.style.removeProperty('--font');
      container.classList.toggle('bold-text',!!c.bold);
      nodes.clear();container.replaceChildren();draw();
    },
    replace(list){rows=list.slice(-50);draw();},
    add(list){rows=rows.concat(list).slice(-50);draw(list);},
    patchMedia(id,media,mediaKind){
      if(!id)return;
      for(const m of rows){
        if(m.id!==id)continue;
        m.media=media;m.mediaKind=mediaKind;m.mediaPending=false;
        const elNode=nodes.get(m);
        if(elNode&&cfg&&cfg.media!==false){
          const copy=elNode.querySelector('.copy');
          if(copy){
            const prev=copy.querySelector('.media-wrap,.media-loading');
            if(prev)prev.remove();
            const mn=mediaNode(m,fit);
            if(mn)copy.append(mn);
          }
        }
      }
      fit();
    },
    patchAvatar(id,avatar){
      if(!id||!avatar||!/^https:\/\//i.test(avatar))return;
      for(const m of rows){
        if(m.id!==id)continue;
        m.avatar=avatar;
        const elNode=nodes.get(m);
        if(elNode&&cfg&&cfg.avatar){
          const portrait=elNode.querySelector('.avatar');
          if(portrait&&!portrait.querySelector('img')){
            const img=el('img','');img.alt='';img.referrerPolicy='no-referrer';img.decoding='async';
            img.onload=()=>{if(img.naturalWidth>0&&img.naturalHeight>0)portrait.replaceChildren(img);};
            img.src=avatar;
          }
        }
      }
    }
  };
 }
 window.makeStream=makeStream;
 if(!document.body.classList.contains('obs'))return;
 const stream=makeStream(document.getElementById('stream'));
 const query=new URLSearchParams(location.search);
 function style(c){
   if(['lumni','tiktok','kick','youtube','all'].includes(query.get('source')))c.source=query.get('source');
   if(['gece','neon','kagit','terminal','seker','sade','kor','buz','retro','altin','orman','gunduz'].includes(query.get('theme')))c.theme=query.get('theme');
   if(Object.hasOwn(fontStacks,query.get('font')))c.font=query.get('font');
   const box=document.getElementById('stream');
   for(const [key,min,max] of [['width',160,3840],['height',80,2160]]){
    const value=query.has(key)?Number(query.get(key)):c[key];
    const pixels=Number.isFinite(value)?Math.min(max,Math.max(min,Math.round(value))):c[key];
    box.style[key]='min(100%, '+pixels+'px)';
   }
   box.style.top='auto';box.style.right='auto';
   stream.set(c);
 }
 const events=new EventSource('/events');
 events.onmessage=({data})=>{
   const msg=JSON.parse(data);
   switch(msg.type){
    case 'init':style(msg.style);stream.replace(msg.rows);break;
    case 'style':style(msg.value);break;
    case 'rows':stream.add(msg.value);break;
    case 'media':stream.patchMedia(msg.id,msg.media,msg.mediaKind);break;
    case 'avatar':stream.patchAvatar(msg.id,msg.avatar);break;
    case 'reset':stream.replace(msg.value);break;
    case 'clear':stream.replace([]);break;
   }
 };
 events.onerror=()=>stream.replace([]);
})();
