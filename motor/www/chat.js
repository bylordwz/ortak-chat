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
  youtube:'M23 7a3 3 0 0 0-2.1-2.1C19 4.4 12 4.4 12 4.4s-7 0-8.9.5A3 3 0 0 0 1 7a31 31 0 0 0-.5 5 31 31 0 0 0 .5 5 3 3 0 0 0 2.1 2.1c1.9.5 8.9.5 8.9.5s7 0 8.9-.5A3 3 0 0 0 23 17a31 31 0 0 0 .5-5 31 31 0 0 0-.5-5ZM9.7 15.4V8.6l6 3.4Z',
  twitch:'M4 2 2 6v14h5v3h3l3-3h4l5-5V2H4Zm16 12-3 3h-5l-3 3v-3H5V4h15v10Zm-4-7h2v5h-2V7Zm-5 0h2v5h-2V7Z'
 };
 const clsMap={lumni:'lm',tiktok:'tt',kick:'kk',youtube:'yt',twitch:'tw'};
 const el=(tag,cls,txt)=>{const n=document.createElement(tag);n.className=cls;if(txt)n.textContent=txt;return n};
 const safeMedia=u=>typeof u==='string'&&u.length<1500&&(/^https:\/\//i.test(u)||/^\/media\/[a-zA-Z0-9_-]{1,64}$/.test(u))?u:'';
 const escRx=s=>s.replace(/[.*+?^${}()|[\]\\]/g,'\\$&');
 const mentionRx=/(^|[\s(\["',:;])(@[a-zA-Z0-9_.\u00C0-\u024F\u0400-\u04FF-]*[a-zA-Z0-9_\u00C0-\u024F\u0400-\u04FF])/g;
 function appendPlainWithMentions(container,str){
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
 function appendTaggedText(container,str,emotes,allowMedia,onLoad){
  const map=new Map();
  if(allowMedia && Array.isArray(emotes)){
   for(const e of emotes){
    const u=safeMedia(e?.url);
    if(e?.code && u)map.set(e.code,u);
   }
  }
  if(!map.size){appendPlainWithMentions(container,str);return;}
  const keys=[...map.keys()].sort((a,b)=>b.length-a.length).map(escRx);
  const rx=new RegExp('('+keys.join('|')+')','g');
  let last=0,m;
  while((m=rx.exec(str))!==null){
   if(m.index>last)appendPlainWithMentions(container,str.slice(last,m.index));
   const code=m[1],url=map.get(code);
   const img=el('img','inline-emote');
   img.alt=code;img.title=code;img.referrerPolicy='no-referrer';img.decoding='async';
   img.onload=()=>{if(onLoad)onLoad();};
   img.onerror=()=>img.replaceWith(document.createTextNode(code));
   img.src=url;
   container.append(img);
   last=m.index+code.length;
  }
  if(last<str.length)appendPlainWithMentions(container,str.slice(last));
 }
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
 function addAdmin(by){
  if(by.querySelector('.admin-mark'))return;
  const name=by.querySelector('.name'),group=el('span','admin-name'),icon=el('span','admin-mark');
  icon.setAttribute('role','img');
  icon.setAttribute('aria-label','Admin / Moderatör');
  icon.title='Admin / Moderatör';
  name.replaceWith(group);
  group.append(name,icon);
 }
 function row(m,c,fresh,onMediaLoad) {
  const a=el('article','row '+(clsMap[m.platform]||'lm')+(m.kind==='gift'?' gift':'')+(fresh&&c.motion?' fresh':''));
  a.dataset.enter=c.entrance||'rise';
  if(c.avatar) {
    const ch=(Array.from(m.user||'?')[0]||'?').toLocaleUpperCase('tr');
    const portrait=el('span','avatar',ch);
    if(m.avatar && /^https:\/\//i.test(m.avatar)){
      const img=el('img',''); img.alt='';img.referrerPolicy='no-referrer';img.decoding='async';
      img.onload=()=>{if(img.naturalWidth>0&&img.naturalHeight>0)portrait.replaceChildren(img);};
      img.src=m.avatar;
    }
    if(c.avatarSize){
      const px=Math.max(16,c.avatarSize);
      portrait.style.width=portrait.style.height=px+'px';
      portrait.style.fontSize=Math.round(px*.46)+'px';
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
  if(c.badges&&m.mod)addAdmin(by);
  if(c.timestamps){
    const stamp=m.ts?new Date(m.ts).toLocaleTimeString('tr-TR',{hour:'2-digit',minute:'2-digit'}):'21:45';
    by.append(el('span','time',stamp));
  }
  if(c.nameSize)by.querySelector('.name').style.fontSize=Math.max(10,c.nameSize)+'px';
  body.append(by);
  if(m.text){
    const text=el('div','comment');text.dir='auto';const count=m.kind==='gift'&&m.giftCount?'×'+m.giftCount:'';
    appendTaggedText(text,count?m.text.slice(0,-count.length):m.text,m.emotes,c.media!==false,onMediaLoad);
    if(count)text.append(el('strong','gift-total',count));
    body.append(text);
  }
  if(c.media!==false){
    const mn=mediaNode(m,onMediaLoad);
    if(mn)body.append(mn);
  }
  a.append(body);
  return a;
 }
  function makeStream(container,opts={}) {
  let cfg, rows=[], expiration=0, pin=null, pinNode=null, fitRaf=0;
  const nodes=new Map();
  function same(a,b){return a&&b&&a.id===b.id&&a.platform===b.platform;}
  function drawPin(){
    pinNode?.remove();pinNode=null;
    if(!cfg||cfg.pins===false||!pin||(cfg.source!=='all'&&pin.platform!==cfg.source)||(!cfg.gifts&&pin.kind==='gift')||(!cfg.media&&!pin.text))return;
    pinNode=row(pin,cfg,false,scheduleFit);
    pinNode.classList.add('pinned');
    pinNode.querySelector('.copy').prepend(el('div','pin-label','📌 SABİTLENDİ'));
    if(opts.onSelect){pinNode.classList.add('selectable');pinNode.onclick=e=>e.target.matches('.media-img')&&window.viewer?window.viewer.open(pin):opts.onSelect(pin);}
    container.prepend(pinNode);
  }
  function fit(){
    fitRaf=0;
    const rect=container.getBoundingClientRect();
    const isBar=container.classList.contains('bar');
    const last=container.lastElementChild;
    const bounds=pinNode?.getBoundingClientRect();
    const checks=[];
    for(const node of nodes.values()){
      const nr=node.getBoundingClientRect();
      checks.push([node, bounds ? (isBar ? nr.left<bounds.right+4 : nr.top<bounds.bottom+4) : node!==last && (isBar ? nr.left<rect.left : nr.top<rect.top)]);
    }
    for(const [node, clipped] of checks) node.style.visibility=clipped?'hidden':'visible';
  }
  function scheduleFit(){
    if(!fitRaf) fitRaf=requestAnimationFrame(fit);
  }
  new ResizeObserver(fit).observe(container);
  function draw(newRows) {
    clearTimeout(expiration);
    if(!cfg)return;
    const now=Date.now();
    const life=m=>m.demo?Infinity:m.ts+(m.kind==='test'?8000:cfg.duration?cfg.duration*1000:Infinity);
    const visible=rows.filter(m=>{
      if(cfg.pins!==false&&same(m,pin))return false;
      if(cfg.source!=='all'&&cfg.source!==m.platform)return false;
      if(!cfg.gifts&&m.kind==='gift')return false;
      if(cfg.media===false&&!m.text)return false;
      return life(m)>now;
    }).slice(-cfg.limit);
    const visSet=new Set(visible);
    const freshSet=Array.isArray(newRows)?new Set(newRows):null;
    for(const [m,n] of nodes) if(!visSet.has(m)){n.remove();nodes.delete(m);}
    let next=Infinity;
    for(const m of visible) {
      next=Math.min(next,life(m));
      if(!nodes.has(m)){
        const n=row(m,cfg,freshSet?.has(m),scheduleFit);
        if(typeof opts.onSelect==='function' && !m.demo && m.id){
          n.classList.add('selectable');
          n.title='Ekrana sabitlemek için tıkla';
          n.onclick=e=>{
            if(e.target.matches('.media-img')&&window.viewer)window.viewer.open(m);
            else opts.onSelect(m);
          };
        }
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
      nodes.clear();container.replaceChildren();drawPin();draw();
    },
    setHighlight(m){
      if(pin===m)return;
      pin=m;nodes.clear();container.replaceChildren();drawPin();draw();
    },
    updateGift(m){
      rows=rows.filter(r=>!same(m,r)).concat(m).slice(-50);
      draw();
    },
    replace(list){rows=list.slice(-50);draw();},
    add(list){rows=rows.concat(list).slice(-50);draw(list);},
    remove(platform,id){
      const matches=m=>m.id===id&&m.platform===platform;
      rows=rows.filter(m=>!matches(m));
      function refresh(){
        draw();
        // Removing a row can bring an older message back at the top.
        for(const m of rows){const node=nodes.get(m);if(node)container.append(node);}
        fit();
      }
      for(const [m,node] of nodes){
        if(!matches(m))continue;
        nodes.delete(m);
        if(cfg.motion&&cfg.exit!=='none'&&!matchMedia('(prefers-reduced-motion: reduce)').matches){
          const move={drop:'translateY(24px)',rise:'translateY(-24px)',slide:'translateX(44px)',pop:'scale(.76)',fade:'none'}[cfg.exit]||'none';
          node.style.pointerEvents='none';
          node.classList.remove('fresh');
          const finish=()=>{if(node.parentNode===container){node.remove();refresh();}};
          node.animate([{opacity:1,transform:'none'},{opacity:0,transform:move}],{duration:210,easing:'ease-in',fill:'forwards'}).finished.then(finish,finish);
          setTimeout(finish,260);
        }else{node.remove();refresh();}
        return;
      }
      refresh();
    },
    patchMedia(id,media,mediaKind,platform){
      if(!id)return;
      for(const m of rows){
        if(m.id!==id||(platform&&m.platform!==platform))continue;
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
    moderators(ids){
      const marked=new Set(ids);
      for(const m of rows){
        if(m.platform!=='lumni'||!marked.has(m.id))continue;
        m.mod=true;
        const n=nodes.get(m);
        if(cfg.badges&&n)addAdmin(n.querySelector('.by'));
      }
      scheduleFit();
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
 window.OrtakRender={row,icons,clsMap,fontStacks};
 if(!document.body.classList.contains('obs'))return;
 const stream=makeStream(document.getElementById('stream'));
 const query=new URLSearchParams(location.search);
 const solo=location.pathname.replace(/\/$/,'')==='/gorsel';
 const chat=document.getElementById('stream');
 const projected=document.createElement('img');
 projected.id='projected';projected.alt='';projected.hidden=true;projected.referrerPolicy='no-referrer';
 document.body.append(projected);
 let projection=null,activeStyle={};
 function showProjection(value){
   projection=value;
   const url=value&&safeMedia(value.media);
   const allowed=url&&(solo||(query.get('spot')!=='0'&&activeStyle.media!==false&&
    (activeStyle.source==='all'||activeStyle.source===value.platform)));
   if(allowed){
     if(projected.getAttribute('src')!==url){projected.hidden=true;projected.src=url;}
   }else{projected.hidden=true;projected.removeAttribute('src');}
   chat.style.visibility=solo||!projected.hidden?'hidden':'';
   document.body.classList.toggle('cover',solo||!projected.hidden);
 }
 projected.onload=()=>{if(projection&&projected.getAttribute('src')===projection.media){projected.hidden=false;showProjection(projection);}};
 projected.onerror=()=>{projected.hidden=true;chat.style.visibility=solo?'hidden':'';document.body.classList.toggle('cover',solo);};
 let customStyleTag=null;
 function applyCustomCss(css){
   if(!customStyleTag){customStyleTag=document.createElement('style');customStyleTag.id='ortakCustomCss';document.head.append(customStyleTag);}
   customStyleTag.textContent=typeof css==='string'?css:'';
 }
 function style(c){
   if(['lumni','tiktok','kick','youtube','twitch','all'].includes(query.get('source')))c.source=query.get('source');
   if(['gece','neon','kagit','terminal','seker','sade','kor','buz','retro','altin','orman','gunduz','aurora','lavanta','okyanus','piksel','hale','balon','arena','inci','bilet','kadife','serit','cizgi'].includes(query.get('theme')))c.theme=query.get('theme');
   if(query.get('gifts')==='0')c.gifts=false;
   c.pins=query.get('pins')!=='0';
   if(Object.hasOwn(fontStacks,query.get('font')))c.font=query.get('font');
   const box=document.getElementById('stream');
   const isBar=query.get('layout')==='bar';
   box.classList.toggle('bar',isBar);
   for(const [key,min,max] of [['width',160,3840],['height',80,2160]]){
    const value=query.has(key)?Number(query.get(key)):c[key];
    const pixels=Number.isFinite(value)?Math.min(max,Math.max(min,Math.round(value))):c[key];
    box.style[key]='min(100%, '+pixels+'px)';
   }
   box.style.top='auto';box.style.right='auto';
   applyCustomCss(c.customCss||'');
   activeStyle=c;
   stream.set(c);
   showProjection(projection);
 }
 const events=new EventSource('/events');
 events.onmessage=({data})=>{
   const msg=JSON.parse(data);
   if(solo){
     if(msg.type==='init')showProjection(msg.projection);
     if(msg.type==='projection')showProjection(msg.value);
     if(msg.type==='clear')showProjection(null);
     return;
   }
   switch(msg.type){
    case 'projection':showProjection(msg.value);break;
    case 'init':style(msg.style);showProjection(msg.projection);stream.setHighlight(msg.highlighted);stream.replace(msg.rows);break;
    case 'style':style(msg.value);break;
    case 'gift-update':stream.updateGift(msg.value);break;
    case 'highlight':stream.setHighlight(msg.value);break;
    case 'rows':stream.add(msg.value);break;
    case 'delete':stream.remove(msg.platform,msg.id);break;
    case 'media':stream.patchMedia(msg.id,msg.media,msg.mediaKind,msg.platform);break;
    case 'moderators':stream.moderators(msg.ids);break;
    case 'avatar':stream.patchAvatar(msg.id,msg.avatar);break;
    case 'reset':stream.replace(msg.value);break;
    case 'clear':showProjection(null);stream.setHighlight(null);stream.replace([]);break;
   }
 };
 events.onerror=()=>{showProjection(null);stream.setHighlight(null);stream.replace([]);};
})();
