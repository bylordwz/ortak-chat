'use strict';
(() => {
 const icons={
  lumni:'M12 0 15 9 24 12 15 15 12 24 9 15 0 12 9 9Z',
  tiktok:'M14 2h4a6 6 0 0 0 5 5v4a10 10 0 0 1-5-2v7a7 7 0 1 1-8-7v4a3 3 0 1 0 4 3Z'
 };
 const el=(tag,cls,txt)=>{const n=document.createElement(tag);n.className=cls;if(txt)n.textContent=txt;return n};
 function row(m,c,fresh) {
  const a=el('article','row '+(m.platform==='tiktok'?'tt':'lm')+(m.kind==='gift'?' gift':'')+(fresh&&c.motion?' fresh':''));
  if(c.avatar) {
    const portrait=el('span','avatar',Array.from(m.user)[0].toLocaleUpperCase('tr'));
    if(m.avatar && /^https:\/\//i.test(m.avatar)){
      const img=el('img',''); img.alt='';img.referrerPolicy='no-referrer';img.decoding='async';
      img.onload=()=>portrait.replaceChildren(img); img.src=m.avatar;
    }
    a.append(portrait);
  }
  const body=el('div','copy'),by=el('header','by');
  const logo=document.createElementNS('http://www.w3.org/2000/svg','svg');
  logo.setAttribute('class','mark'); logo.setAttribute('viewBox','0 0 24 24');
  const mark=document.createElementNS(logo.namespaceURI,'path');
  mark.setAttribute('fill','currentColor');mark.setAttribute('d',icons[m.platform]);logo.append(mark);
  by.append(logo,el('bdi','name',m.user));
  if(c.badges && m.level>0)by.append(el('span','label','★ '+m.level));
  if(c.badges && m.mod)by.append(el('span','label','MOD'));
  const text=el('div','comment',m.text);text.dir='auto';body.append(by,text);a.append(body);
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
    const visible=rows.filter(m=>(cfg.source==='all'||cfg.source===m.platform)&&(cfg.gifts||m.kind!=='gift')&&life(m)>now).slice(-cfg.limit);
    for(const [m,n] of nodes) if(!visible.includes(m)){n.remove();nodes.delete(m);}
    let next=Infinity;
    for(const m of visible) {
      next=Math.min(next,life(m));
      if(!nodes.has(m)){
        const n=row(m,cfg,newRows?.includes(m));
        nodes.set(m,n);container.append(n);
      }
    }
    fit();
    if(isFinite(next)) expiration=setTimeout(()=>draw(),Math.max(12,next-now+5));
  }
  return {
    set(c){cfg=c;container.dataset.theme=c.theme;container.style.setProperty('--size',c.size+'px');container.style.setProperty('--alpha',c.opacity/100);nodes.clear();container.replaceChildren();draw();},
    replace(list){rows=list.slice(-50);draw();},
    add(list){rows=rows.concat(list).slice(-50);draw(list);}
  };
 }
 window.makeStream=makeStream;
 if(!document.body.classList.contains('obs'))return;
 const stream=makeStream(document.getElementById('stream'));
 const query=new URLSearchParams(location.search);
 function style(c){
   if(['lumni','tiktok','all'].includes(query.get('source')))c.source=query.get('source');
   if(['gece','neon','kagit','terminal','seker','sade'].includes(query.get('theme')))c.theme=query.get('theme');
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
    case 'reset':stream.replace(msg.value);break;
    case 'clear':stream.replace([]);break;
   }
 };
 events.onerror=()=>stream.replace([]);
})();
