'use strict';
const $=id=>document.getElementById(id);
const themeNames={gece:'Gece',neon:'Neon',kagit:'Kâğıt',terminal:'Terminal',seker:'Şeker',sade:'Sade',kor:'Kor',buz:'Buz',retro:'Retro',altin:'Altın',orman:'Orman',gunduz:'Gündüz',aurora:'Aurora',lavanta:'Lavanta',okyanus:'Okyanus',piksel:'Piksel',hale:'Hale',balon:'Balon',arena:'Arena',inci:'İnci',bilet:'Bilet',kadife:'Kadife',serit:'Şerit',cizgi:'Çizgi'};
const defaults={width:460,height:720,theme:'gece',avatarSize:0,nameSize:0,entrance:'rise',exit:'fade',font:'default',size:19,opacity:88,limit:7,duration:30,avatar:true,badges:true,gifts:true,media:true,motion:true,linkPreviews:true,firstMsgHighlight:true,hideCommands:false,source:'all',ttsMode:'off',blockedWords:'',blockedUsers:'',customCss:''};
const panelDefaults={motion:true,theme:'gece',avatarSize:0,nameSize:0,entrance:'rise',exit:'fade',font:'default',size:16,opacity:88,bgOpacity:62,limit:24,duration:0,avatar:true,badges:true,gifts:true,media:true,bold:false,timestamps:false,source:'all'};
const samples=[
  ['lumni','Eylül','@Deniz bugün hangi haritadayız?',12,false],
  ['tiktok','Can','Son tur bayağı iyiydi 🔥',0,false],
  ['kick','Deniz','@Eylül herkese iyi yayınlar!',21,true,['VIP']],
  ['youtube','Mavi','Bir el daha oynayalım mı? 👀',0,false],
  ['twitch','Kaan','Merhaba! Yayına yeni geldim',6,false,['İlk mesaj']]
].map(([platform,user,text,level,mod,tags])=>({platform,user,text,level,mod,tags:tags||[],kind:'chat',demo:true}));
const ranges=['avatarSize','nameSize','size','opacity','limit','duration','bgOpacity'];
const checks=['avatar','media','badges','gifts','motion','bold','timestamps','firstMsgHighlight','hideCommands','linkPreviews'];
let config={...defaults},panelConfig={...panelDefaults},live=[],demo=true,accounts={tiktok:[],kick:[],youtube:[],twitch:[]},pollState={active:false,question:'',options:[],total:0},pin=null,connected=false,saveTimer,toastTimer,revision=0,dirty=false,saving=false;
let activeTarget=new URLSearchParams(location.search).get('tab')==='panel'?'panel':'obs';
const current=()=>activeTarget==='panel'?panelConfig:config;
const preview=makeStream($('preview'),{onSelect:async row=>{
 if(row.demo)return toast('Vurgulamak için Canlı sekmesinden bir mesaj seç.');
 try{await post('/highlight',{row});}catch{toast('Vurgulama gönderilemedi.');}
}});
const eventSource=new EventSource('/studio-events');
let seed=349;
function rnd(){seed=seed*16807%2147483647;return seed/2147483647;}
for(let i=0;i<85;i++){
 const s=document.createElementNS('http://www.w3.org/2000/svg','circle');
 s.setAttribute('cx',rnd()*540);s.setAttribute('cy',rnd()*172);s.setAttribute('r',.25+rnd()*.8);s.setAttribute('opacity',.22+rnd()*.65);$('stars').append(s);
}
for(let x=-5;x<550;x+=5+rnd()*9) {
 const s=document.createElementNS('http://www.w3.org/2000/svg','use');
 const k=.46+rnd()*.87;
 s.setAttribute('href','#tree');s.setAttribute('transform','translate('+x+' '+(410-Math.abs(280-x)*.51-k*39)+') scale('+k+')');$('trees').append(s);
}
$('scene').classList.add('land');
let scene=0;
$('bg').onclick=()=>{scene=(scene+1)%3;$('scene').className='scene '+['land','check','light'][scene];$('bg').textContent=['Manzara','Şeffaflık','Açık zemin'][scene];};
function toast(t){
 $('notice').hidden=false;$('notice').textContent=t;
 clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('notice').hidden=true,3000);
}
function show() {
 const list=demo?samples:live;
 preview.setHighlight(demo?null:pin);
 preview.replace(list);
 $('real').classList.toggle('active',!demo);$('sample').classList.toggle('active',demo);
 const isPanel=activeTarget==='panel';
 $('tag').textContent=isPanel?(demo?'OKUMA PANELİ · ÖRNEK':'OKUMA PANELİ · CANLI'):(demo?'ÖRNEK MESAJLAR':'CANLI SOHBET');
 $('empty').hidden=demo||!!$('preview').childElementCount;
}
new MutationObserver(()=>$('empty').hidden=demo||!!$('preview').childElementCount).observe($('preview'),{childList:true});
$('deskCopy').onclick=async()=>{
 const url=location.origin+'/yonet';
 try{await navigator.clipboard.writeText(url);toast('OBS özel tarayıcı paneli adresi kopyalandı.');}
 catch{toast(url);}
};
$('sample').onclick=()=>{demo=true;show();};$('real').onclick=()=>{demo=false;show();};
function paint(){
 const isPanel=activeTarget==='panel';
 const active=current();
 $('tabObs').classList.toggle('active',!isPanel);$('tabObs').setAttribute('aria-selected',!isPanel);
 $('tabPanel').classList.toggle('active',isPanel);$('tabPanel').setAttribute('aria-selected',isPanel);
 $('bgOpacityWrap').hidden=!isPanel;
 $('boldWrap').hidden=!isPanel;
 $('timestampsWrap').hidden=!isPanel;
 $('copyObs').hidden=!isPanel;
 for(const k of ['entrance','exit']){$(k).value=active[k];$(k).disabled=!active.motion;}
 $('tryMotion').disabled=!active.motion;
 $('firstMsgWrap').hidden=isPanel;
 $('advBox').hidden=isPanel;
 $('clearHighlight').hidden=!pin;
 $('demoHint').textContent=isPanel?'Bu ayarlar yalnızca masaüstü okuma panelini değiştirir.':'Canlı sekmesinde bir mesaja tıklayarak sohbetin üstüne ve /highlight kaynağına sabitleyebilirsin.';
 $('size').min=isPanel?11:13;$('size').max=isPanel?36:34;
 $('limit').min=isPanel?4:1;$('limit').max=isPanel?50:16;
 for(const b of $('themes').children){
   const on=b.dataset.theme===active.theme;
   b.classList.toggle('selected',on);b.setAttribute('aria-pressed',on);
 }
 for(const k of ranges){
   if(k==='bgOpacity'&&!isPanel)continue;
   const slider=$(k),v=Math.max(Number(slider.min),active[k]);slider.value=v;
   slider.style.setProperty('--pos',(v-slider.min)/(slider.max-slider.min)*100+'%');
   slider.parentElement.querySelector('output').textContent=({avatarSize:v===15?'Otomatik':v+' px',nameSize:v===9?'Otomatik':v+' px',size:v+' px',opacity:active.theme==='sade'?'Kapalı':'%'+v,bgOpacity:'%'+v,limit:v+' mesaj',duration:v?v+' sn':'Süresiz'})[k];
 }
 $('opacity').disabled=active.theme==='sade';
 for(const k of checks)if(k in active)$(k).checked=!!active[k];
 $('source').value=active.source;
 $('font').value=active.font||'default';
 $('ttsMode').value=config.ttsMode||'off';
 if(document.activeElement!==$('blockedUsers'))$('blockedUsers').value=config.blockedUsers||'';
 if(document.activeElement!==$('blockedWords'))$('blockedWords').value=config.blockedWords||'';
 if(document.activeElement!==$('customCss'))$('customCss').value=config.customCss||'';
 for(const k of ['width','height'])if(document.activeElement!==$(k))$(k).value=config[k];
 const box=$('preview');
 box.classList.toggle('panel-shell',isPanel);
 if(isPanel){
   box.style.maxWidth='404px';box.style.maxHeight='535px';
   box.style.background='rgba(11,16,25,'+(panelConfig.bgOpacity/100)+')';
 }else{
   box.style.maxWidth=config.width+'px';box.style.maxHeight=config.height+'px';
   box.style.background='';
 }
 preview.set(active);show();
}
async function post(route,body={}) {
 if(!connected)throw Error('offline');
 const res=await fetch(route,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
 if(!res.ok)throw Error('failed');
}
function savePayload(){return {...config,panel:panelConfig};}
async function save(){
 if(!dirty || saving || !connected)return;
 const currentRev=revision;
 saving=true;
 try{
   await post('/save',savePayload());
   if(currentRev===revision){dirty=false;$('save').textContent='✓ Değişiklikler kaydedildi';}
 }catch{$('save').textContent='Kaydedilemedi';toast('Uygulamayı ve klasör izinlerini kontrol et.');}
 finally{saving=false;if(currentRev!==revision)save();}
}
function change(patch,target=activeTarget) {
 if(target==='panel') panelConfig={...panelConfig,...patch};
 else config={...config,...patch};
 paint();revision++;dirty=true;
 $('save').textContent='Kaydediliyor…';clearTimeout(saveTimer);saveTimer=setTimeout(save,210);
}
$('tabObs').onclick=()=>{activeTarget='obs';paint();};
$('tabPanel').onclick=()=>{activeTarget='panel';paint();};
for(const [key,title] of Object.entries(themeNames)){
 const b=document.createElement('button');b.className='theme '+key;b.dataset.theme=key;
 const art=document.createElement('div');art.className='swatch';
 const label=document.createElement('span');label.textContent=title;b.append(art,label);
 b.onclick=()=>change({theme:key});$('themes').append(b);
}
for(const k of ['width','height']){
 const field=$(k);
 field.onchange=()=>{
  const raw=field.valueAsNumber;
  const n=Number.isFinite(raw)?Math.max(Number(field.min),Math.min(Number(field.max),Math.round(raw))):config[k];
  field.value=n;change({[k]:n},'obs');
 };
 field.onkeydown=e=>{if(e.key==='Enter')field.blur();};
}
for(const k of ranges)$(k).oninput=()=>{
 const v=Number($(k).value);
 change({[k]:(k==='avatarSize'||k==='nameSize')&&v===Number($(k).min)?0:v});
};
for(const k of ['entrance','exit'])$(k).onchange=()=>change({[k]:$(k).value,motion:true});
$('tryMotion').onclick=()=>{
 demo=true;show();
 const item={...samples.find(r=>current().source==='all'||r.platform===current().source),id:'example-'+Date.now(),text:'Örnek mesaj ✨',demo:true};
 preview.add([item]);
 setTimeout(()=>preview.remove(item.platform,item.id),1300);
};
for(const k of checks)$(k).onchange=()=>change({[k]:$(k).checked});
$('source').onchange=()=>change({source:$('source').value});
$('font').onchange=()=>change({font:$('font').value});
$('ttsMode').onchange=()=>change({ttsMode:$('ttsMode').value},'obs');
$('blockedUsers').oninput=()=>change({blockedUsers:$('blockedUsers').value},'obs');
$('blockedWords').oninput=()=>change({blockedWords:$('blockedWords').value},'obs');
$('customCss').oninput=()=>change({customCss:$('customCss').value},'obs');
$('presetDefault').onclick=()=>{change({theme:'gece',size:19,opacity:88,limit:7,duration:30,avatar:true,media:true,badges:true},'obs');toast('Varsayılan profil uygulandı.');};
$('presetFps').onclick=()=>{change({theme:'sade',size:17,opacity:75,limit:5,duration:20,avatar:false,media:false,badges:true},'obs');toast('FPS Minimal profili uygulandı.');};
$('presetBig').onclick=()=>{change({theme:'gece',size:25,opacity:94,limit:10,duration:60,avatar:true,media:true,badges:true},'obs');toast('Büyük Sohbet profili uygulandı.');};
$('presetQuiet').onclick=()=>{change({theme:'okyanus',size:17,opacity:90,limit:5,duration:20,avatar:false,media:false,badges:false,gifts:false,motion:false},'obs');toast('Sakin Akış uygulandı. Hediyeler gizlendi.');};
$('presetVertical').onclick=()=>{change({theme:'aurora',width:360,height:640,size:20,opacity:92,limit:6,duration:35,avatar:true,media:true,badges:true},'obs');toast('Dikey Yayın uygulandı. OBS ölçüsü 360 × 640.');};
$('clearHighlight').onclick=async()=>{try{await post('/highlight',{});}catch{toast('Uygulama bağlı değil.');}};
for(const btn of document.querySelectorAll('.extra-urls .chip')){
 btn.onclick=async()=>{
  const u=btn.dataset.url;
  try{await navigator.clipboard.writeText(u);toast('Widget adresi kopyalandı: '+u);}
  catch{toast(u);}
 };
}
$('reset').onclick=()=>change(activeTarget==='panel'?panelDefaults:defaults);
$('copyObs').onclick=()=>{
 change({avatarSize:config.avatarSize,nameSize:config.nameSize,entrance:config.entrance,exit:config.exit,motion:config.motion,theme:config.theme,font:config.font||'default',size:config.size,opacity:config.opacity,avatar:config.avatar,media:config.media,badges:config.badges,gifts:config.gifts,source:config.source},'panel');
 toast('OBS görünümü okuma paneline kopyalandı.');
};
function normAccounts(v){
 if(Array.isArray(v))return {tiktok:v,kick:[],youtube:[],twitch:[]};
 return {tiktok:Array.isArray(v?.tiktok)?v.tiktok:[],kick:Array.isArray(v?.kick)?v.kick:[],youtube:Array.isArray(v?.youtube)?v.youtube:[],twitch:Array.isArray(v?.twitch)?v.twitch:[]};
}
function cleanTwitch(raw){
 let s=String(raw||'').trim();
 if(!s)return '';
 if(/^(?:https?:\/\/)?(?:www\.|m\.)?twitch\.tv\//i.test(s)){
   s=s.replace(/^(?:https?:\/\/)?(?:www\.|m\.)?twitch\.tv\//i,'').split(/[/?#]/)[0];
 }
 s=s.replace(/^[@#]/,'').toLowerCase();
 return /^[a-z0-9_]{2,25}$/.test(s)?s:'';
}
function cleanKick(raw){
 let s=String(raw||'').trim();
 if(!s)return '';
 if(/^(?:https?:\/\/)?(?:www\.)?kick\.com\//i.test(s)){
   s=s.replace(/^(?:https?:\/\/)?(?:www\.)?kick\.com\//i,'').split(/[/?#]/)[0];
 }
 s=s.replace(/^@/,'').toLowerCase();
 return /^[a-z0-9_-]{1,32}$/.test(s)?s:'';
}
function cleanYouTube(raw){
 let s=String(raw||'').trim();
 if(!s)return '';
 try{
   if(/^https?:\/\//i.test(s)||/^(?:www\.|m\.)?(?:youtube\.com|youtu\.be)\//i.test(s)){
     const u=new URL(/^https?:\/\//i.test(s)?s:'https://'+s);
     const h=u.hostname.toLowerCase();
     if(h==='youtu.be'){const v=u.pathname.replace(/^\/+/,'').split('/')[0];return /^[a-zA-Z0-9_-]{11}$/.test(v)?'v:'+v:'';}
     if(h.endsWith('youtube.com')){
       const v=u.searchParams.get('v');if(v&&/^[a-zA-Z0-9_-]{11}$/.test(v))return 'v:'+v;
       const ml=u.pathname.match(/^\/(?:live|embed|shorts)\/([a-zA-Z0-9_-]{11})/);if(ml)return 'v:'+ml[1];
       const mh=u.pathname.match(/^\/(@[a-zA-Z0-9_.-]{2,40})/);if(mh)return mh[1];
       const mc=u.pathname.match(/^\/channel\/(UC[a-zA-Z0-9_-]{18,30})/);if(mc)return mc[1];
     }
     return '';
   }
 }catch{return '';}
 if(/^v:[a-zA-Z0-9_-]{11}$/.test(s))return s;
 if(/^UC[a-zA-Z0-9_-]{18,30}$/.test(s))return s;
 if(/^@[a-zA-Z0-9_.-]{2,40}$/.test(s))return s;
 if(/^[a-zA-Z0-9_.-]{2,40}$/.test(s))return '@'+s;
 return '';
}
$('channels').onclick=()=>{
 $('users').value=accounts.tiktok.map(x=>'@'+x).join(', ');
 $('kickUsers').value=accounts.kick.join(', ');
 $('ytUsers').value=accounts.youtube.map(x=>x.startsWith('v:')?'https://youtube.com/watch?v='+x.slice(2):x).join(', ');
 $('twitchUsers').value=accounts.twitch.join(', ');
 $('warn').textContent='';$('dialog').showModal();
};
$('close').onclick=()=>$('dialog').close();
$('connect').onsubmit=async e=>{
 e.preventDefault();
 const tiktok=$('users').value.split(/[\s,]+/).filter(Boolean).map(s=>s.replace(/^@/,''));
 if(tiktok.length>4 || tiktok.some(s=>!/^[a-z0-9_.]{1,24}$/i.test(s))) {
   $('warn').textContent='En fazla 4 geçerli TikTok kullanıcı adı gir.';return;
 }
 const rawKick=$('kickUsers').value.split(/[\s,]+/).filter(Boolean);
 const kick=rawKick.map(cleanKick);
 if(rawKick.length>2 || kick.some(s=>!s)) {
   $('warn').textContent='En fazla 2 geçerli Kick kanal adı gir.';return;
 }
 const rawYt=$('ytUsers').value.split(/[\s,]+/).filter(Boolean);
 const youtube=rawYt.map(cleanYouTube);
 if(rawYt.length>2 || youtube.some(s=>!s)) {
   $('warn').textContent='En fazla 2 geçerli YouTube kanalı veya yayın adresi gir.';return;
 }
 const rawTw=$('twitchUsers').value.split(/[\s,]+/).filter(Boolean);
 const twitch=rawTw.map(cleanTwitch);
 if(rawTw.length>2 || twitch.some(s=>!s)) {
   $('warn').textContent='En fazla 2 geçerli Twitch kanal adı gir.';return;
 }
 try{await post('/save',{tiktok,kick,youtube,twitch});$('dialog').close();toast('Kanal ayarları kaydedildi.');}
 catch{$('warn').textContent='Bağlantı kurulamadı.';}
};
function paintPoll(){
 if(!pollState||(!pollState.active&&(!pollState.options||!pollState.options.length))){$('pollPreview').textContent='Aktif anket yok.';return;}
 const lines=[(pollState.active?'● Aktif: ':'○ Kapandı: ')+pollState.question];
 (pollState.options||[]).forEach((o,i)=>lines.push('!'+(i+1)+' '+o.label+': '+o.count+' oy'));
 $('pollPreview').textContent=lines.join('   |   ');
}
$('pollBtn').onclick=()=>{$('pollWarn').textContent='';paintPoll();$('pollDialog').showModal();};
$('pollClose').onclick=()=>$('pollDialog').close();
$('pollStart').onclick=async()=>{
 const question=$('pollQ').value.trim();
 const options=$('pollOpts').value.split('\n').map(s=>s.trim()).filter(Boolean).slice(0,4);
 if(!question||options.length<2){$('pollWarn').textContent='Bir soru ve en az 2 seçenek gir.';return;}
 $('pollWarn').textContent='';
 try{await post('/poll',{action:'start',question,options});toast('Anket başlatıldı. OBS adresi: http://localhost:4850/poll');}
 catch{$('pollWarn').textContent='Anket başlatılamadı.';}
};
$('pollStop').onclick=async()=>{try{await post('/poll',{action:'stop'});toast('Anket durduruldu.');}catch{}};
$('pollReset').onclick=async()=>{try{await post('/poll',{action:'reset'});toast('Anket temizlendi.');}catch{}};
$('url').value='http://localhost:4850/obs';
$('url').onclick=()=>$('url').select();
$('copyURL').onclick=async()=>{
 try {await navigator.clipboard.writeText($('url').value);toast('OBS adresi kopyalandı.');}
 catch {$('url').select();toast(document.execCommand('copy')?'OBS adresi kopyalandı.':'Adresi Ctrl + C ile kopyala.');}
};
$('test').onclick=async()=>{
 try {await save();await post('/test');demo=false;show();toast('Test mesajı 8 saniye görünecek.');}
 catch{toast('Önce Ortak Chat uygulamasını aç.');}
};
$('clear').onclick=async()=>{
 try{await post('/clear');demo=false;show();toast('Sohbet temizlendi.');}
 catch{toast('Uygulama bağlı değil.');}
};
function state(s){
 const labels={waiting:'Bağlanıyor',offline:'Yayın bekleniyor',live:'Bağlı',error:'Bağlantı hatası'};
 $('status').className='status '+(s.outputs?'ok':'');
 $('status').textContent=s.outputs?s.outputs+' tarayıcı kaynağı bağlı':'Kaynak bekleniyor';
 $('lmState').textContent=({off:'Kapalı',open:'Oda bekleniyor',room:'Odada · Bağlı',live:'Odada · Canlı'})[s.room]||'Kapalı';
 $('ttState').textContent=Object.entries(s.tiktok||{}).map(([n,v])=>'@'+n+' · '+(labels[v]||v)).join('   ');
 $('kkState').textContent=Object.entries(s.kick||{}).map(([n,v])=>n+' · '+({waiting:'Bağlanıyor',offline:'Kanal bekleniyor',live:'Bağlı',error:'Bağlantı hatası'}[v]||v)).join('   ');
 $('ytState').textContent=Object.entries(s.youtube||{}).map(([n,v])=>(n.startsWith('v:')?n.slice(2):n)+' · '+(labels[v]||v)).join('   ');
 $('twState').textContent=Object.entries(s.twitch||{}).map(([n,v])=>n+' · '+(labels[v]||v)).join('   ');
}
eventSource.onmessage=e=>{
 const m=JSON.parse(e.data);
 window.viewer?.event(m);
 switch(m.type){
  case 'init':connected=true;accounts=normAccounts(m.accounts);state(m.state);live=m.rows;
    if(m.poll){pollState=m.poll;paintPoll();}
    pin=m.highlighted||null;$('clearHighlight').hidden=!pin;
    if(!dirty){
      config={...defaults,...m.style,...m.filters};
      if(m.panel)panelConfig={...panelDefaults,...m.panel};
      $('save').textContent='Otomatik kayıt açık';
    }else save();
    paint();break;
  case 'accounts':accounts=normAccounts(m.value);if(!dirty&&m.filters){Object.assign(config,m.filters);paint();}break;
  case 'style':if(!dirty){config={...config,...m.value};paint();}break;
  case 'panel':if(!dirty){panelConfig={...panelDefaults,...m.value};paint();}break;
  case 'moderators':
    for(const r of live)if(r.platform==='lumni'&&m.ids.includes(r.id))r.mod=true;
    if(!demo)preview.moderators(m.ids);
    break;
  case 'delete':live=live.filter(r=>r.id!==m.id||r.platform!==m.platform);if(!demo)preview.remove(m.platform,m.id);break;
  case 'gift-update':
    live=live.filter(r=>r.platform!==m.value.platform||r.id!==m.value.id).concat(m.value).slice(-50);
    if(!demo)preview.updateGift(m.value);
    break;
  case 'rows':live=live.concat(m.value).slice(-50);if(!demo)preview.add(m.value);break;
  case 'media':for(const r of live){if(r.id===m.id&&(!m.platform||m.platform===r.platform)){r.media=m.media;r.mediaKind=m.mediaKind;r.mediaPending=false;}}if(!demo)preview.patchMedia(m.id,m.media,m.mediaKind,m.platform);break;
  case 'avatar':for(const r of live){if(r.id===m.id)r.avatar=m.avatar;}if(!demo)preview.patchAvatar(m.id,m.avatar);break;
  case 'highlight':pin=m.value;if(!demo)preview.setHighlight(pin);$('clearHighlight').hidden=!pin;break;
  case 'poll':pollState=m.value||pollState;paintPoll();break;
  case 'reset':live=m.value;show();break;
  case 'clear':live=[];pin=null;preview.setHighlight(null);$('clearHighlight').hidden=true;show();break;
  case 'status':state(m.value);break;
 }
};
eventSource.onerror=()=>{connected=false;$('status').className='status error';$('status').textContent='Uygulama kapalı';live=[];show();};
window.addEventListener('pagehide',()=>{if(dirty&&connected)navigator.sendBeacon('/save',new Blob([JSON.stringify(savePayload())],{type:'application/json'}));});
paint();
