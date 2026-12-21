'use strict';
const $=id=>document.getElementById(id);
const names={lumni:'Lumni',tiktok:'TikTok',kick:'Kick',youtube:'YouTube',twitch:'Twitch'};
const clock=new Intl.DateTimeFormat('tr-TR',{hour:'2-digit',minute:'2-digit'});
const fold=s=>s.toLocaleLowerCase('tr').replaceAll('ı','i').normalize('NFD').replace(/\p{M}/gu,'');
const element=(tag,label,cls)=>{
 const n=document.createElement(tag);
 n.textContent=label;
 if(cls)n.className=cls;
 return n;
};
let rows=[],queue=[],pin=null,paused=null,unread=0,type='all',online=false,busy=false,timer,frame;
const stream=new EventSource('/desk-events');
function notify(message){
 $('toast').textContent=message;
 $('toast').hidden=false;
 clearTimeout(timer);
 timer=setTimeout(()=>$('toast').hidden=true,3200);
}
function controls(){
 $('next').disabled=!online||busy||!queue.length;
 $('unpin').disabled=!online||busy;
 $('status').textContent=online?'Bağlı':'Yeniden bağlanıyor…';
 $('status').classList.toggle('online',online);
}
async function act(action,key){
 if(!online)return notify('Bağlantı bekleniyor.');
 if(busy)return;
 busy=true;controls();
 try{
  const res=await fetch('/desk',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action,key})});
  if(!res.ok)notify(action==='add'&&queue.length>=20?'Sıra dolu. En fazla 20 mesaj ekleyebilirsin.':'Mesaj artık mevcut değil veya sıra değişti.');
 }catch{notify('İşlem gönderilemedi. Bağlantıyı kontrol et.');}
 finally{busy=false;controls();}
}
function copy(row){
 const card=element('div','','copy');
 const who=element('div','','who');
 who.append(element('small',names[row.platform],row.platform),element('bdi',row.user),element('time',clock.format(row.ts)));
 if(row.mod){
  const badge=element('span','','admin-mark');
  badge.setAttribute('role','img');
  badge.title='Admin / Moderatör';badge.setAttribute('aria-label',badge.title);
  who.querySelector('bdi').after(badge);
 }
 const text=element('div',row.text||'Medya mesajı');
 text.dir='auto';
 card.append(who,text);
 if(row.media){
  const image=element('img','');
  image.alt='Görsel önizlemesi';image.loading='lazy';
  image.onerror=()=>image.remove();
  image.tabIndex=0;image.title='Büyüt ve OBS’ye ver';
  image.onclick=()=>window.viewer.open(row);
  image.onkeydown=e=>{if(e.key==='Enter')window.viewer.open(row);};
  image.src=row.media;
  card.append(image);
 }
 return card;
}
function card(row,inQueue,added){
 const node=element('article','');
 node.dataset.key=row.key;
 const tools=element('div','','tools');
 const add=element('button',inQueue?'Çıkar':added?'✓ Sırada':'+ Sıraya');
 add.onclick=()=>act(added?'remove':'add',row.key);
 add.title=added?'Sıradan çıkar':'Yayın sırasına ekle';
 const show=element('button',pin?.key===row.key?'Kaldır':'Sabitle');
 show.onclick=()=>act(pin?.key===row.key?'unpin':'show',row.key);
 tools.append(add,show);
 if(!inQueue){
  const hide=element('button','Gizle');
  hide.title='Sadece Ortak Chat ve yayından kaldır';
  hide.onclick=()=>act('hide',row.key);
  tools.append(hide);
 }
 node.append(copy(row),tools);
 return node;
}
// Reuse cards so new messages do not interrupt keyboard focus.
function list(root,items,empty,inQueue=false){
 const old=new Map(Array.from(root.children,n=>[n.dataset.key,n]));
 const keys=new Set(queue.map(r=>r.key));
 let cursor=root.firstChild;
 for(const r of items){
  const added=keys.has(r.key);
  const state=JSON.stringify([r.text,r.media,r.mod,added,pin?.key===r.key]);
  let n=old.get(r.key);
  if(!n||n.dataset.state!==state){
   n=card(r,inQueue,added);
   n.dataset.state=state;
  }else old.delete(r.key);
  if(cursor===n)cursor=n.nextSibling;
  else root.insertBefore(n,cursor);
 }
 for(const n of old.values())n.remove();
 if(!items.length)root.append(element('div',empty,'empty'));
}
function render(){
 frame=0;
 const query=fold($('search').value.trim());
 const platform=$('source').value;
 const items=(paused||rows).filter(r=>{
  if(platform&&platform!==r.platform)return false;
  if(type==='questions'&&!/[?？؟]/u.test(r.text))return false;
  if(type==='mentions'&&!/@[\p{L}\d_]/u.test(r.text))return false;
  if(type==='gifts'&&r.kind!=='gift')return false;
  return !query||fold(r.user+' '+r.text).includes(query);
 }).reverse();
 $('count').textContent=items.length+' mesaj'+(paused?' · Duraklatıldı':'');
 $('pause').textContent=paused?'Devam et ('+unread+')':'Ⅱ Duraklat';
 $('pause').setAttribute('aria-pressed',!!paused);
 $('total').textContent=queue.length;
 $('view').textContent=document.body.classList.contains('queued')?'Sohbete dön':'Yayın sırası ('+queue.length+')';
 $('pin').hidden=!pin;
 $('now').replaceChildren(...(pin?[copy(pin)]:[]));
 list($('feed'),items,rows.length?'Filtreye uyan mesaj yok.':'Sohbet bağlandığında son 200 mesaj burada görünür.');
 list($('queue'),queue,'Mesajları “+ Sıraya” ile seç. Sıradakini göster düğmesi ilk mesajı yayına sabitler.',true);
 controls();
}
function paint(){if(!frame)frame=requestAnimationFrame(render);}
function filter(next){
 type=next;
 for(const btn of document.querySelectorAll('[data-type]'))btn.setAttribute('aria-pressed',type===btn.dataset.type);
 $('feed').scrollTop=0;
 paint();
}
for(const btn of document.querySelectorAll('[data-type]'))btn.onclick=()=>filter(btn.dataset.type);
$('search').oninput=$('source').onchange=()=>filter(type);
$('reset').onclick=()=>{$('search').value=$('source').value='';filter('all');};
$('pause').onclick=()=>{
 paused=paused?null:rows.slice();
 unread=0;
 if(!paused)$('feed').scrollTop=0;
 paint();
};
$('next').onclick=()=>{if(queue.length)act('next',queue[0].key);};
$('unpin').onclick=()=>{if(pin)act('unpin',pin.key);};
$('view').onclick=()=>{$('view').setAttribute('aria-pressed',document.body.classList.toggle('queued'));paint();};
stream.onerror=()=>{online=false;controls();};
stream.onmessage=({data})=>{
 const m=JSON.parse(data);
 window.viewer?.event(m);
 switch(m.type){
  case 'snapshot':
   online=true;paused=null;unread=0;rows=m.rows;queue=m.queue;pin=m.pin;
   break;
  case 'rows':
   rows=rows.concat(m.rows).slice(-200);
   if(paused)unread+=m.rows.length;
   break;
  case 'moderators':
   for(const r of [...rows,...queue,...(paused||[])])if(r.platform==='lumni'&&m.ids.includes(r.id))r.mod=true;
   break;
  case 'preview':
  case 'gift':
   rows=rows.map(r=>r.key===m.row.key?m.row:r);
   queue=queue.map(r=>r.key===m.row.key?m.row:r);
   break;
  case 'remove':{
   const keep=r=>!m.keys.includes(r.key);
   rows=rows.filter(keep);queue=queue.filter(keep);
   if(paused)paused=paused.filter(keep);
   break;
  }
  case 'queue':queue=m.queue;break;
  case 'pin':pin=m.pin;break;
 }
 paint();
};
