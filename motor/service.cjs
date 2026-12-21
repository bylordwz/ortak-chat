'use strict';
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const crypto = require('node:crypto');
const readline = require('node:readline');
const { normalizeTarget: normalizeYouTube } = require('./youtube.cjs');
const { normalizeChannel: normalizeTwitch } = require('./twitch.cjs');
const previews=require('./previews.cjs');
const root = path.join(__dirname,'www');
const port = 4850;
const address = '127.0.0.1';
const hosts = new Set(['localhost:'+port, address+':'+port]);
const configDir = path.join(process.env.LOCALAPPDATA || require('node:os').homedir(), 'OrtakChatStudio');
const file = path.join(configDir, 'tercihler.json');
const mediaToken = crypto.randomBytes(16).toString('hex');
const platforms = ['lumni','tiktok','kick','youtube','twitch'];
const defaults = {width:460, height:720, theme:'gece', avatarSize:0, nameSize:0, entrance:'rise', exit:'fade', font:'default', size:19, opacity:88, limit:7, duration:30, avatar:true, badges:true, gifts:true, media:true, motion:true, linkPreviews:true, firstMsgHighlight:true, hideCommands:false, source:'all', ttsMode:'off', blockedWords:'', blockedUsers:'', customCss:'', tiktok:[], kick:[], youtube:[], twitch:[]};
const panelDefaults = {motion:true, theme:'gece', avatarSize:0, nameSize:0, entrance:'rise', exit:'fade', font:'default', size:16, opacity:88, bgOpacity:62, limit:24, duration:0, avatar:true, badges:true, gifts:true, media:true, bold:false, timestamps:false, source:'all'};
const themes = ['gece','neon','kagit','terminal','seker','sade','kor','buz','retro','altin','orman','gunduz','aurora','lavanta','okyanus','piksel','hale','balon','arena','inci','bilet','kadife','serit','cizgi'];
const fonts = ['default','segoe','arial','verdana','trebuchet','tahoma','georgia','consolas'];
const effects=['rise','drop','slide','pop','fade','none'];
const options = {entrance:effects,exit:effects,theme:themes, font:fonts, source:['all',...platforms], ttsMode:['off','gifts','mentions','all']};
const range = {width:[160,3840], height:[80,2160], avatarSize:[0,80],nameSize:[0,38],size:[13,34], opacity:[0,100], limit:[1,16], duration:[0,180]};
const panelRange = {avatarSize:[0,80],nameSize:[0,38],size:[11,36], opacity:[0,100], bgOpacity:[0,100], limit:[4,50], duration:[0,180]};
function cleanKickSlug(raw) {
  let s = String(raw || '').trim();
  if (!s) return '';
  if (/^(?:https?:\/\/)?(?:www\.)?kick\.com\//i.test(s)) {
    s = s.replace(/^(?:https?:\/\/)?(?:www\.)?kick\.com\//i, '').split(/[/?#]/)[0];
  }
  s = s.replace(/^@/, '').toLowerCase();
  return /^[a-z0-9_-]{1,32}$/.test(s) ? s : '';
}
function cleanCss(raw) {
  if (typeof raw !== 'string') return '';
  return raw
    .replace(/<\/?style[^>]*>/gi, '')
    .replace(/@import\b/gi, '')
    .replace(/expression\s*\(/gi, '')
    .replace(/javascript:/gi, '')
    .slice(0, 3000);
}
function cleanCsv(raw, maxLen = 500) {
  if (typeof raw !== 'string') return '';
  return raw.replace(/[\x00-\x1F\x7f]/g, ' ').trim().slice(0, maxLen);
}
function cleanPanel(raw) {
  const out = {...panelDefaults};
  if (!raw || typeof raw!=='object') return out;
  for (const [k,values] of Object.entries(options)) if (values.includes(raw[k])) out[k]=raw[k];
  for (const [k,[min,max]] of Object.entries(panelRange)) if (Number.isFinite(raw[k])) out[k]=Math.min(max,Math.max(min,Math.round(raw[k])));
  for (const k of ['avatar','badges','gifts','media','bold','timestamps','motion']) if (typeof raw[k]==='boolean') out[k]=raw[k];
  return out;
}
function clean(raw) {
  const out = {...defaults, panel:{...panelDefaults}};
  if (!raw || typeof raw!=='object') return out;
  for (const [k,values] of Object.entries(options)) if (values.includes(raw[k])) out[k]=raw[k];
  for(const [k,[min,max]] of Object.entries(range)) if(Number.isFinite(raw[k])) out[k]=Math.min(max,Math.max(min,Math.round(raw[k])));
  for (const k of ['avatar','badges','gifts','media','motion','linkPreviews','firstMsgHighlight','hideCommands']) if (typeof raw[k]==='boolean') out[k]=raw[k];
  if (typeof raw.blockedWords==='string') out.blockedWords=cleanCsv(raw.blockedWords);
  if (typeof raw.blockedUsers==='string') out.blockedUsers=cleanCsv(raw.blockedUsers);
  if (typeof raw.customCss==='string') out.customCss=cleanCss(raw.customCss);
  if (Array.isArray(raw.tiktok)) out.tiktok=[...new Set(raw.tiktok.map(s=>String(s).toLowerCase().trim().replace(/^@/,'')).filter(s=>/^[a-z0-9_.]{1,24}$/.test(s)))].slice(0,4);
  if (Array.isArray(raw.kick)) out.kick=[...new Set(raw.kick.map(cleanKickSlug).filter(Boolean))].slice(0,2);
  if (Array.isArray(raw.youtube)) out.youtube=[...new Set(raw.youtube.map(normalizeYouTube).filter(Boolean))].slice(0,2);
  if (Array.isArray(raw.twitch)) out.twitch=[...new Set(raw.twitch.map(normalizeTwitch).filter(Boolean))].slice(0,2);
  out.panel = cleanPanel(raw.panel);
  return out;
}
let settings = {...defaults, panel:{...panelDefaults}};
try { settings = clean(JSON.parse(fs.readFileSync(file,'utf8'))); } catch {}
let cachedFilters = { words: [], users: new Set() };
function rebuildFilters() {
  cachedFilters = {
    words: settings.blockedWords.split(',').map(s=>s.trim().toLowerCase()).filter(Boolean).slice(0,40),
    users: new Set(settings.blockedUsers.split(',').map(s=>s.trim().toLowerCase().replace(/^@/,'')).filter(Boolean).slice(0,40))
  };
}
rebuildFilters();
const staticCache = new Map();
let history = [], pending = [], batchTimer = null;
let highlighted = null, nativePin = false;
const giftChanges = new Set();
const combos = new Map();
const comboWindow = 10000;
function queueBatch(){
  if (!batchTimer) batchTimer=setTimeout(flush,8);
}
function moveLast(list,row){
  const i=list.indexOf(row);
  if(i>=0){list.splice(i,1);list.push(row);}
}
// Public rows never carry the sender's account ID, room or combo identifier.
function mergeGift(row,data){
  const suffix=/\s+[×x](\d{1,7})$/i;
  const amount=Number(data.giftCount || row.text.match(suffix)?.[1] || 1);
  const qty=Number.isSafeInteger(amount)&&amount>0&&amount<=1000000?amount:1;
  const label=row.text.replace(suffix,'');
  const key=JSON.stringify([row.platform,text(data.channel,256),text(data.userId,128)||row.user,text(data.giftId,100)||label]);
  const group=text(data.comboId,128);
  const total=Number(data.comboTotal);
  const cumulative=Number.isSafeInteger(total)&&total>0&&total<=1000000;
  let state=combos.get(key);
  if(!state || row.ts-state.row.ts>comboWindow || !(history.includes(state.row)||pending.includes(state.row))){
    // A late final packet can arrive after the card expired or left the 50-row buffer.
    const groups=state&&row.ts-state.row.ts<60000?state.groups:new Map();
    if(row.ts-(state?.row.ts||0)>comboWindow)groups.delete('');
    state={row,count:0,groups};
  }
  let delta=qty;
  if(cumulative){
    const prior=state.groups.get(group);
    const previous=prior?.count||0;
    // TikTok may omit a group id. The next open streak starts from zero.
    const restart=!group && prior?.ended && !data.comboEnd;
    delta=total-(restart?0:previous);
    if(delta>=0)state.groups.set(group,{count:total,ended:!!data.comboEnd||(!restart&&delta===0&&!!prior?.ended)});
    if(state.groups.size>32)state.groups.delete(state.groups.keys().next().value);
    if(delta<=0)return true;
  }
  const target=state.row;
  state.count+=delta;
  target.ts=row.ts;
  target.text=label+' ×'+state.count;
  target.giftCount=state.count;
  combos.delete(key);
  combos.set(key,state);
  if(combos.size>100)combos.delete(combos.keys().next().value);
  if(target===row)return false;
  if(pending.includes(target))moveLast(pending,target);
  else {moveLast(history,target);giftChanges.delete(target);giftChanges.add(target);}
  queueBatch();
  return true;
}
const poll = { active: false, question: '', options: [], counts: [], voters: new Set() };
const pollPayload = () => ({
  active: poll.active,
  question: poll.question,
  options: poll.options.map((label, i) => ({ label, count: poll.counts[i] || 0 })),
  total: poll.counts.reduce((a, b) => a + b, 0)
});
const clients = new Map(), seen = new Set();
const mediaStore = new Map();
let mediaBytes = 0;
const MAX_MEDIA_ITEMS = 32, MAX_MEDIA_BYTES = 24 * 1024 * 1024, MAX_SINGLE_MEDIA = 6 * 1024 * 1024;
const ALLOWED_MIME = new Set(['image/gif','image/jpeg','image/png','image/webp']);
let room = 'off';
let tiktok = {}, kick = {}, youtube = {}, twitch = {};
const state = () => ({room, tiktok, kick, youtube, twitch, outputs:[...clients.values()].filter(mode=>mode==='obs').length});
const accountsPayload = () => ({tiktok:settings.tiktok, kick:settings.kick, youtube:settings.youtube, twitch:settings.twitch});
function native(event) {
  process.stdout.write(JSON.stringify(event)+'\n');
}
function send(res, packet) {
  if (res.writableLength>256*1024) {res.destroy();return;}
  res.write('data: '+packet+'\n\n');
}
let mobile;

// Only the local producer view sees the queue. Keep source rows server-side.
const roomMods=new Map();
function updateModerators(ids){
  const now=Date.now();
  for(const [id,at] of roomMods)if(now-at>15000)roomMods.delete(id);
  const keys=new Set(ids.filter(id=>typeof id==='string'&&id.length<=256).slice(0,100));
  for(const id of keys)roomMods.set(id,now);
  while(roomMods.size>300)roomMods.delete(roomMods.keys().next().value);
  const changed=new Set();
  for(const r of [highlighted,...pending,...recent,...lineup]){
    if(r?.platform!=='lumni'||!keys.has(r.id)||r.mod)continue;
    r.mod=true;
    changed.add(r.id);
  }
  if(changed.size){
    const event={type:'moderators',ids:[...changed]};
    broadcast(event);
    deskSend(event);
    if(highlighted?.platform==='lumni'&&changed.has(highlighted.id))broadcast({type:'highlight',value:highlighted});
  }
}
let recent=[], lineup=[], projection=null;
function projectionState(){
  return projection?{id:projection.id,platform:projection.platform,media:projection.media}:null;
}
function project(row){
  if(row&&(!validMediaUrl(row.media)||(row.media.startsWith('/media/')&&!mediaStore.has(row.media.slice(7)))))return false;
  projection=row;
  const event={type:'projection',value:projectionState()};
  native(event);
  const data=JSON.stringify(event);
  for(const res of clients.keys())send(res,data);
  return true;
}
function selectProjection(cmd){
  if(cmd.action==='stop')return project(null);
  const row=[highlighted,...lineup,...recent].find(r=>r&&(cmd.key?
    summary(r).key===cmd.key:r.id===cmd.id&&r.platform===cmd.platform&&r.media===cmd.media));
  return !!row&&project(row);
}
const deskIds=new WeakMap();
function summary(row){
  if(!row)return null;
  if(!deskIds.has(row))deskIds.set(row,crypto.randomUUID());
  const {user,platform,kind,text,ts}=row;
  const media=row.media?.startsWith('/media/')?row.media:'';
  return {key:deskIds.get(row),id:row.id,mod:row.mod,user,platform,kind,text,ts,media};
}
function deskState(){
  return {type:'snapshot',projection:projectionState(),rows:recent.map(summary),queue:lineup.map(summary),pin:summary(highlighted)};
}
function deskSend(event){
  const data=JSON.stringify(event);
  for(const [res,mode] of clients)if(mode==='desk')send(res,data);
}
function queueChanged(){deskSend({type:'queue',queue:lineup.map(summary)});}
function manage(cmd){
  const {action,key}=cmd;
  if(action==='project'||action==='stop')return selectProjection(cmd);
  if(action==='unpin'){
    if(!highlighted||summary(highlighted).key!==key)return false;
    showPin(null);
    return true;
  }
  const row=lineup.find(r=>summary(r).key===key)||recent.find(r=>summary(r).key===key);
  if(!row)return false;
  switch(action){
    case 'hide':removeMessage(row.platform,row.id);return true;
    case 'add':
      if(lineup.includes(row))return true;
      if(lineup.length>=20)return false;
      lineup.push(row);
      break;
    case 'remove':
      lineup=lineup.filter(r=>r!==row);
      break;
    case 'next':
      if(lineup[0]!==row)return false;
      lineup.shift();
      showPin(row);
      break;
    case 'show':
      showPin(row);
      return true;
    default:return false;
  }
  queueChanged();
  return true;
}

function broadcast(event, studioOnly=false) {
  if(event.type==='highlight')deskSend({type:'pin',pin:summary(event.value)});
  if(event.type==='gift-update')deskSend({type:'gift',row:summary(event.value)});
  if(mobile&&!studioOnly)mobile.publish(event);
  const data=JSON.stringify(event);
  process.stdout.write(data+'\n');
  for(const [res,mode] of clients) if(mode!=='desk'&&(!studioOnly || mode==='studio')) send(res,data);
}
function status() {broadcast({type:'status',value:state()},true);}
function presentation() {
  const {tiktok,kick,youtube,twitch,panel,blockedWords,blockedUsers,...style}=settings;
  return style;
}
function emitConfig() {
  broadcast({type:'style',value:presentation()});
  broadcast({type:'panel',value:settings.panel},true);
  const data=JSON.stringify({type:'accounts',value:accountsPayload(),filters:{blockedUsers:settings.blockedUsers,blockedWords:settings.blockedWords}});
  for(const [res,mode] of clients) if(mode==='studio') send(res,data);
}
function flush() {
  batchTimer=null;
  for(const row of giftChanges){
    if(!history.includes(row))continue;
    broadcast({type:'gift-update',value:row});
    if(highlighted===row)broadcast({type:'highlight',value:row});
  }
  giftChanges.clear();
  if(!pending.length) return;
  const rows=pending;
  pending=[];
  history.push(...rows);
  recent=recent.concat(rows).slice(-200);
  deskSend({type:'rows',rows:rows.map(summary)});
  if(history.length>50) history.splice(0,history.length-50);
  broadcast({type:'rows',value:rows});
  for(const row of rows)if(row.kind==='gift')broadcast({type:'alert',value:row});
}
const text=(s,n)=>typeof s==='string'?s.replace(/[\x00-\x1F\x7f\u202A-\u202E\u2066-\u2069]/g,' ').trim().slice(0,n):'';
function validMediaUrl(u) {
  if (typeof u !== 'string' || u.length > 1500) return '';
  if (/^https:\/\//i.test(u)) return u;
  if (/^\/media\/[a-zA-Z0-9_-]{1,64}$/.test(u)) return u;
  return '';
}
function putMedia(key, mime, buf) {
  if (!/^[a-zA-Z0-9_-]{1,64}$/.test(key) || !ALLOWED_MIME.has(mime) || !Buffer.isBuffer(buf) || !buf.length || buf.length > MAX_SINGLE_MEDIA) return '';
  if (mediaStore.has(key)) {
    mediaBytes -= mediaStore.get(key).buf.length;
    mediaStore.delete(key);
  }
  while (mediaStore.size >= MAX_MEDIA_ITEMS || mediaBytes + buf.length > MAX_MEDIA_BYTES) {
    const oldest = mediaStore.keys().next().value;
    if (!oldest) break;
    if(projection?.media==='/media/'+oldest)project(null);
    mediaBytes -= mediaStore.get(oldest).buf.length;
    mediaStore.delete(oldest);
  }
  mediaStore.set(key, {mime, buf});
  mediaBytes += buf.length;
  return '/media/' + key;
}
function attachMedia(msgId, mediaUrl, mediaKind) {
  const id = text(msgId, 300);
  const media = validMediaUrl(mediaUrl);
  const kind = ['gif','image'].includes(mediaKind) ? mediaKind : 'image';
  if (!id || !media) return;
  let updatedHistory = false;
  for (const r of pending) {
    if (r.id === id) { r.media = media; r.mediaKind = kind; r.mediaPending = false; }
  }
  for (const r of history) {
    if (r.id === id) { r.media = media; r.mediaKind = kind; r.mediaPending = false; updatedHistory = true; }
  }
  if(updatedHistory){
    broadcast({type:'media', id, media, mediaKind:kind});
    for(const r of history)if(r.id===id&&r.media.startsWith('/media/'))deskSend({type:'preview',row:summary(r)});
  }
  if(highlighted?.id===id){
    Object.assign(highlighted,{media,mediaKind:kind,mediaPending:false});
    broadcast({type:'highlight',value:highlighted});
  }
}
function attachAvatar(msgId, avatarUrl, userMatch, platformMatch) {
  const avatar = typeof avatarUrl === 'string' && avatarUrl.length < 1500 && /^https:\/\//i.test(avatarUrl) ? avatarUrl : '';
  if (!avatar) return;
  const id = text(msgId, 300);
  const user = text(userMatch, 50);
  const patchedIds = [];
  for (const r of pending) {
    if ((id && r.id === id) || (user && (!platformMatch || r.platform === platformMatch) && r.user === user && !r.avatar)) r.avatar = avatar;
  }
  for (const r of history) {
    if ((id && r.id === id) || (user && (!platformMatch || r.platform === platformMatch) && r.user === user && !r.avatar)) {
      r.avatar = avatar;
      if (r.id) patchedIds.push(r.id);
    }
  }
  if (highlighted && highlighted.id && patchedIds.includes(highlighted.id)) {
    highlighted.avatar = avatar;
    broadcast({type:'highlight', value:highlighted});
  }
  for (const pid of patchedIds) broadcast({type:'avatar', id:pid, avatar});
}
function failMedia(msgId, mediaKind) {
  const id = text(msgId, 300);
  if (!id) return;
  let updatedHistory = false;
  for (const r of pending) if (r.id === id) r.mediaPending = false;
  for (const r of history) if (r.id === id) { r.mediaPending = false; updatedHistory = true; }
  if (updatedHistory) broadcast({type:'media', id, media:'', mediaKind: ['gif','image'].includes(mediaKind)?mediaKind:'image'});
}
function handlePollVote(row) {
  if (!poll.active || row.kind !== 'chat' || !row.text) return;
  const m = row.text.trim().match(/^(?:!(?:oy\s*)?([1-4])\b|([1-4])$)/i);
  if (!m) return;
  const idx = Number(m[1] || m[2]) - 1;
  if (idx < 0 || idx >= poll.options.length) return;
  const vkey = row.platform + ':' + row.user.toLowerCase();
  if (poll.voters.has(vkey)) return;
  poll.voters.add(vkey);
  poll.counts[idx] = (poll.counts[idx] || 0) + 1;
  broadcast({type:'poll', value:pollPayload()});
}
function push(data,pinOnly=false) {
  if(!data || !platforms.includes(data.platform)) return;
  if(data.kind==='delete'&&!pinOnly)return removeMessage(data.platform,data.id);
  if(!['chat','gift','test'].includes(data.kind)) return;
  let message=text(data.text,500);
  if(settings.hideCommands&&data.kind==='chat'&&/^![^!\s]/u.test(message))return;
  if(data.platform==='lumni'&&data.kind==='chat'&&data.replyId&&!data.hasTarget){
    const id=text(data.replyId,256);
    const match=m=>m.platform==='lumni'&&m.kind==='chat'&&m.id===id;
    const parent=pending.findLast(match)||history.findLast(match);
    if(parent){
      const handle='@'+parent.user.replace(/^@/,'').replace(/\s+/g,'_');
      if(!message.toLowerCase().includes(handle.toLowerCase()))message=(handle+' '+message).slice(0,500);
    }
  }
  const media=validMediaUrl(data.media);
  const mediaPending=!!data.mediaPending && !media;
  const mediaKind=['gif','image'].includes(data.mediaKind)?data.mediaKind:'';
  const emotes=[];
  if(Array.isArray(data.emotes)){
    for(const em of data.emotes){
      const code=text(em?.code,40);
      const url=validMediaUrl(em?.url);
      if(code && url && emotes.length<12) emotes.push({code,url});
    }
  }
  if(!message && !media && !mediaPending && !emotes.length) return;
  const user=text(data.user,50)||'İzleyici';
  if(data.kind!=='test'){
    const {words,users}=cachedFilters;
    if(users.has(user.toLowerCase().replace(/^@/,''))) return;
    if(message && words.length){
      const low=message.toLowerCase();
      if(words.some(w=>low.includes(w))) return;
    }
  }
  const rawId=text(data.id,300)||crypto.randomUUID();
  const key=JSON.stringify([data.platform,data.kind,text(data.channel,256),rawId,data.comboTotal||0,!!data.comboEnd]);
  if(!pinOnly && seen.has(key)) return;
  if(!pinOnly) seen.add(key);
  if(seen.size>1200) seen.delete(seen.values().next().value);
  let avatar='';
  if(typeof data.avatar==='string' && data.avatar.length<1500 && /^https:\/\//i.test(data.avatar)) avatar=data.avatar;
  let tags=Array.isArray(data.tags)?data.tags.map(t=>text(t,20)).filter(Boolean).slice(0,3):[];
  if(!settings.firstMsgHighlight) tags=tags.filter(t=>t!=='İlk mesaj');
  const row={id:rawId,platform:data.platform,kind:data.kind,user,text:message,
    level:Math.min(999,Math.max(0,Math.floor(Number(data.level)||0))),mod:!!data.mod||(data.platform==='lumni'&&Date.now()-(roomMods.get(rawId)||0)<15000),firstMsg:!!data.firstMsg,tags,emotes,avatar,
    media,mediaKind,mediaPending,ts:Date.now()};
  if(pinOnly)return row;
  if(row.kind==='gift' && mergeGift(row,data))return;
  pending.push(row);
  if(settings.linkPreviews&&(settings.media||settings.panel.media)&&row.kind==='chat'&&!media&&!mediaPending){
    const link=previews.find(message);
    if(link){
      row.mediaPending=true;
      row.mediaKind=link.includes('tenor.com/')?'gif':'image';
      previews.preview(link).then(result=>{
        if(!pending.includes(row)&&!recent.includes(row)&&!lineup.includes(row)&&highlighted!==row)return;
        row.mediaPending=false;
        if(result&&settings.linkPreviews){
          row.media=putMedia(crypto.randomUUID(),result.mime,result.buf);
          row.mediaKind=result.kind;
        }
        if(!pending.includes(row)&&row.media)deskSend({type:'preview',row:summary(row)});
        if(!pending.includes(row))broadcast({type:'media',id:row.id,platform:row.platform,media:row.media,mediaKind:row.mediaKind});
        if(highlighted===row)broadcast({type:'highlight',value:row});
      });
    }
  }
  if (pending.length>50) pending.shift();
  queueBatch();
  handlePollVote(row);
}
function removeMessage(platform,id){
  if(!platforms.includes(platform)||typeof id!=='string'||!id)return;
  const hit=r=>r&&r.platform===platform&&r.id===id;
  const removed=new Set([...recent,...pending,...lineup,projection,highlighted].filter(hit));
  if(!removed.size)return;
  for(const r of removed)giftChanges.delete(r);
  for(const [k,v] of combos)if(removed.has(v.row))combos.delete(k);
  const keep=r=>!removed.has(r);
  history=history.filter(keep);
  pending=pending.filter(keep);
  recent=recent.filter(keep);
  lineup=lineup.filter(keep);
  if(hit(projection))project(null);
  if(hit(highlighted))showPin(null);
  deskSend({type:'remove',keys:[...removed].map(r=>summary(r).key)});
  broadcast({type:'delete',platform,id});
  if(mobile)mobile.publish({type:'reset',value:history});
}
function clear() {
  if(projection)project(null);
  clearTimeout(batchTimer);batchTimer=null;pending=[];history=[];highlighted=null;nativePin=false;giftChanges.clear();combos.clear();
  mediaStore.clear();mediaBytes=0;
  roomMods.clear();recent=[];lineup=[];
  deskSend(deskState());
  broadcast({type:'clear'});
}
function showPin(next,isNative=false){
  if(highlighted===next && nativePin===isNative)return;
  highlighted=next;
  nativePin=!!next&&isNative;
  broadcast({type:'highlight',value:highlighted});
}
function setLumniPin(data){
  if(!data){if(nativePin)showPin(null);return;}
  const row=push({...data,kind:'chat',platform:'lumni'},true);
  if(!row){if(nativePin)showPin(null);return;}
  if(nativePin&&highlighted.id===row.id&&highlighted.text===row.text&&highlighted.user===row.user)return;
  showPin(row,true);
}
function setHighlight(cmd){
  const id=text(cmd?.row?.id||cmd?.id,300);
  const platform=cmd?.row?.platform;
  const match=r=>r.id===id&&(!platform||r.platform===platform);
  const next=id&&!(highlighted&&match(highlighted))?
    history.find(match)||pending.find(match)||null:null;
  showPin(next);
}
function handlePollAction(body) {
  const act = String(body?.action || '');
  if (act === 'start') {
    const q = text(body?.question, 140);
    const opts = Array.isArray(body?.options) ? body.options.map(s=>text(s,50)).filter(Boolean).slice(0,4) : [];
    if (!q || opts.length < 2) return false;
    poll.active = true;
    poll.question = q;
    poll.options = opts;
    poll.counts = opts.map(()=>0);
    poll.voters.clear();
  } else if (act === 'stop') {
    poll.active = false;
  } else if (act === 'reset') {
    poll.active = false;
    poll.question = '';
    poll.options = [];
    poll.counts = [];
    poll.voters.clear();
  } else return false;
  broadcast({type:'poll', value:pollPayload()});
  return true;
}
let ttConnector = null, ytConnector = null, twConnector = null;
function syncTikTok() {
  if (!ttConnector && settings.tiktok.length) {
    try {
      ttConnector=require('./tiktok.cjs').init(push,(account,mode)=>{
        if(!settings.tiktok.includes(account))return;
        if(tiktok[account]!==mode) {tiktok[account]=mode;status();}
      });
    } catch {for(const a of settings.tiktok) tiktok[a]='error';}
  }
  for(const a of Object.keys(tiktok)) if(!settings.tiktok.includes(a)) delete tiktok[a];
  ttConnector?.sync(settings.tiktok);
  status();
}
function syncYouTube() {
  if (!ytConnector && settings.youtube.length) {
    try {
      ytConnector=require('./youtube.cjs').init(push,(account,mode)=>{
        if(!settings.youtube.includes(account))return;
        if(youtube[account]!==mode) {youtube[account]=mode;status();}
      },id=>removeMessage('youtube',id));
    } catch {for(const a of settings.youtube) youtube[a]='error';}
  }
  for(const a of Object.keys(youtube)) if(!settings.youtube.includes(a)) delete youtube[a];
  ytConnector?.sync(settings.youtube);
  status();
}
function syncTwitch() {
  if (!twConnector && settings.twitch.length) {
    try {
      twConnector=require('./twitch.cjs').init(push,(account,mode)=>{
        if(!settings.twitch.includes(account))return;
        if(twitch[account]!==mode) {twitch[account]=mode;status();}
      },(msgId,avatarUrl)=>attachAvatar(msgId,avatarUrl,'','twitch'),id=>removeMessage('twitch',id));
    } catch {for(const a of settings.twitch) twitch[a]='error';}
  }
  for(const a of Object.keys(twitch)) if(!settings.twitch.includes(a)) delete twitch[a];
  twConnector?.sync(settings.twitch);
  status();
}
function syncKick() {
  for(const a of Object.keys(kick)) if(!settings.kick.includes(a)) delete kick[a];
  for(const a of settings.kick) if(!kick[a]) kick[a]='waiting';
  native({type:'kick-sync',accounts:settings.kick});
  status();
}
function update(raw) {
  const merged = {...settings, ...(raw&&typeof raw==='object'?raw:{}), panel: raw&&raw.panel&&typeof raw.panel==='object' ? {...settings.panel,...raw.panel} : settings.panel};
  const next = clean(merged);
  fs.mkdirSync(configDir,{recursive:true});
  fs.writeFileSync(file+'.tmp',JSON.stringify(next),'utf8');
  try { fs.renameSync(file+'.tmp',file); } catch { fs.copyFileSync(file+'.tmp',file); try{fs.unlinkSync(file+'.tmp');}catch{} }
  const ttChanged = next.tiktok.join(',')!==settings.tiktok.join(',');
  const kkChanged = next.kick.join(',')!==settings.kick.join(',');
  const ytChanged = next.youtube.join(',')!==settings.youtube.join(',');
  const twChanged = next.twitch.join(',')!==settings.twitch.join(',');
  settings=next;
  rebuildFilters();
  if (ttChanged || kkChanged || ytChanged || twChanged) {
    const drop = new Set();
    if (ttChanged) drop.add('tiktok');
    if (kkChanged) drop.add('kick');
    if (ytChanged) drop.add('youtube');
    if (twChanged) drop.add('twitch');
    if(projection&&drop.has(projection.platform))project(null);
    if(highlighted&&drop.has(highlighted.platform))showPin(null);
    for(const [key,state] of combos)if(drop.has(state.row.platform))combos.delete(key);
    recent=recent.filter(m=>!drop.has(m.platform));
    lineup=lineup.filter(m=>!drop.has(m.platform));
    deskSend(deskState());
    history=history.filter(m=>!drop.has(m.platform));
    pending=pending.filter(m=>!drop.has(m.platform));
    broadcast({type:'reset',value:history});
    if (ttChanged) syncTikTok();
    if (kkChanged) syncKick();
    if (ytChanged) syncYouTube();
    if (twChanged) syncTwitch();
  }
  emitConfig();
}
const assets = {
  '/gorsel':'obs.html','/gorsel/':'obs.html','/viewer.js':'viewer.js','/viewer.css':'viewer.css',
  '/yonet':'desk.html','/yonet/':'desk.html','/desk.css':'desk.css','/desk.js':'desk.js',
  '/':'studio.html','/obs':'obs.html','/obs/':'obs.html','/studio':'studio.html',
  '/highlight':'highlight.html','/highlight/':'highlight.html','/highlight.js':'highlight.js',
  '/alert':'alert.html','/alert/':'alert.html','/alert.js':'alert.js',
  '/poll':'poll.html','/poll/':'poll.html','/poll.js':'poll.js',
  '/chat.css':'chat.css','/studio.css':'studio.css','/chat.js':'chat.js','/studio.js':'studio.js','/logo.svg':'logo.svg','/admin.svg':'admin.svg'
};
const types={html:'text/html',css:'text/css',js:'text/javascript',svg:'image/svg+xml'};
const manageSettings=require('./settings.cjs').create({
  defaults,panelDefaults,range,panelRange,options,get:()=>settings,update
});
const server=http.createServer(async(req,res)=>{
  res.setHeader('Cache-Control','no-store');
  res.setHeader('X-Content-Type-Options','nosniff');
  res.setHeader('Referrer-Policy','no-referrer');
  res.setHeader('Content-Security-Policy',"default-src 'self'; img-src 'self' https:; object-src 'none'; style-src 'self' 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'");
  function fail(code) {res.writeHead(code);res.end();}
  if(!hosts.has(req.headers.host)) return fail(403);
  const origin = 'http://' + req.headers.host;
  if(req.headers.origin && req.headers.origin!==origin && req.method!=='GET') return fail(403);
  let url;
  try { url = new URL(req.url,origin); } catch {return fail(400);}
  const p=url.pathname;
  if(req.method==='POST'&&p==='/settings'){
    if(req.headers.origin||req.headers['x-ortak-settings']!=='1'||req.headers['content-type']!=='application/json')return fail(403);
    const chunks=[];
    let length=0;
    res.setHeader('Content-Type','application/json; charset=utf-8');
    try{
      for await(const chunk of req){
        length+=chunk.length;
        if(length>8192){res.statusCode=413;res.end(JSON.stringify({error:'En fazla 8192 bayt.'}));return;}
        chunks.push(chunk);
      }
      const result=manageSettings(JSON.parse(Buffer.concat(chunks).toString('utf8')));
      res.end(JSON.stringify(result));
    }catch(e){
      res.statusCode=400;
      res.end(JSON.stringify({error:e.code||e instanceof SyntaxError?'Ayar dosyası okunamadı veya kaydedilemedi.':e.message}));
    }
    return;
  }
  if (req.method==='GET' && Object.hasOwn(assets,p)) {
    const name=assets[p];
    try {
      let cached=staticCache.get(name);
      if(!cached){
        const buf=fs.readFileSync(path.join(root,name));
        cached={type:types[name.split('.').pop()]+'; charset=utf-8', buf};
        staticCache.set(name, cached);
      }
      res.writeHead(200,{'Content-Type':cached.type,'Content-Length':cached.buf.length});
      res.end(cached.buf);
    } catch {fail(500);}
    return;
  }
  if (req.method==='GET' && p.startsWith('/media/')) {
    const key = p.slice(7);
    const entry = mediaStore.get(key);
    if (!entry) return fail(404);
    res.setHeader('Cache-Control','private, max-age=600');
    res.writeHead(200,{'Content-Type':entry.mime,'Content-Length':entry.buf.length});
    res.end(entry.buf);
    return;
  }
  if (req.method==='POST' && p==='/internal-media') {
    const tok = String(req.headers['x-ortak-token'] || '');
    const a = Buffer.from(tok, 'utf8'), b = Buffer.from(mediaToken, 'utf8');
    if (a.length !== b.length || !crypto.timingSafeEqual(a, b)) return fail(403);
    const key = String(req.headers['x-media-key'] || '');
    const msgId = String(req.headers['x-message-id'] || '');
    const mediaKind = String(req.headers['x-media-kind'] || 'image');
    const mime = String(req.headers['content-type'] || '').split(';')[0].trim().toLowerCase();
    if (!/^[a-zA-Z0-9_-]{1,64}$/.test(key) || !ALLOWED_MIME.has(mime)) return fail(400);
    try {
      const chunks = [];
      let size = 0;
      for await (const c of req) {
        if ((size += c.length) > MAX_SINGLE_MEDIA) return fail(413);
        chunks.push(c);
      }
      const saved = putMedia(key, mime, Buffer.concat(chunks));
      if (!saved) return fail(400);
      if (msgId) attachMedia(msgId, saved, mediaKind);
      res.writeHead(200,{'Content-Type':'application/json'});
      res.end(JSON.stringify({ok:true, url:saved}));
    } catch { fail(400); }
    return;
  }
  if(req.method==='GET' && (p==='/events'||p==='/studio-events'||p==='/desk-events')) {
    const mode=p==='/events'?'obs':p==='/desk-events'?'desk':'studio';
    if(clients.size>=24) return fail(503);
    res.writeHead(200,{'Content-Type':'text/event-stream; charset=utf-8','Connection':'keep-alive'});
    res.write('retry: 1800\n\n');
    clients.set(res,mode);
    if(mode==='desk')send(res,JSON.stringify(deskState()));
    else send(res,JSON.stringify({type:'init',projection:projectionState(),style:presentation(),rows:history,highlighted,poll:pollPayload(),...(mode==='studio'?{panel:settings.panel,state:state(),accounts:accountsPayload(),filters:{blockedUsers:settings.blockedUsers,blockedWords:settings.blockedWords}}:{})}));
    res.on('close',()=>{ clients.delete(res); if(mode==='obs') status(); });
    if(mode==='obs') status();
    return;
  }
  if(req.method==='POST' && ['/save','/clear','/test','/highlight','/poll','/desk'].includes(p)) {
    const ct=(req.headers['content-type']||'').split(';')[0].trim().toLowerCase();
    if(req.headers.origin!==origin || ct!=='application/json')return fail(403);
    try {
      const chunks=[];
      let size=0;
      for await(const c of req) {
        if((size+=c.length)>16384) return fail(413);
        chunks.push(c);
      }
      const body=JSON.parse(Buffer.concat(chunks).toString('utf8'));
      if (p==='/desk'&&!manage(body))return fail(409);
      if (p==='/save') update(body);
      if (p==='/clear') clear();
      if (p==='/test') {
        const plat = platforms.includes(settings.source) ? settings.source : 'lumni';
        push({platform:plat,kind:'test',user:'Yayın testi',text:'Sohbet ekranda görünüyor ✨'});
      }
      if (p==='/highlight') setHighlight(body);
      if (p==='/poll') {
        if (!handlePollAction(body)) return fail(400);
      }
      res.writeHead(200,{'Content-Type':'application/json'});res.end('{"ok":true}');
    } catch {fail(400);}
    return;
  }
  fail(404);
});
server.on('error',err=>{native({type:'error',code:err.code});process.exitCode=1;process.stdin.destroy();});
server.listen(port,address,()=>{
  native({type:'init',style:presentation(),panel:settings.panel,state:state(),mediaToken,kick:settings.kick});
  syncTikTok();
  syncYouTube();
  syncTwitch();
  if (settings.kick.length) syncKick();
});
server.on('clientError',(_,socket)=>socket.destroy());
const input=readline.createInterface({input:process.stdin,crlfDelay:Infinity});
input.on('line',line=>{
  if(line.length>100000)return;
  try {
    const cmd=JSON.parse(line);
    if(cmd.type==='lumni-badges'&&Array.isArray(cmd.ids))updateModerators(cmd.ids);
    if(cmd.type==='projection'&&!selectProjection(cmd))native({type:'projection-error'});
    if(cmd.type==='delete')removeMessage(cmd.platform,cmd.id);
    if(cmd.type==='clear') clear();
    if(cmd.type==='highlight') setHighlight(cmd);
    if(cmd.type==='lumni-pin')setLumniPin(cmd.row);
    if(cmd.type==='panel-gifts'&&typeof cmd.value==='boolean')update({panel:{gifts:cmd.value}});
    if(cmd.type==='phones'){
      if(!mobile)mobile=require('./mobile.cjs').create(native,()=>({rows:history,style:presentation(),highlighted}));
      native({type:'adapters',items:mobile.adapters()});
    }
    if(cmd.type==='pair'&&mobile&&Number.isInteger(cmd.index))mobile.start(cmd.index);
    if(cmd.type==='unpair'&&mobile){mobile.stop();mobile=null;}
    if(cmd.type==='room' && ['off','open','room','live'].includes(cmd.value)) {
      if(room!==cmd.value) {
        room=cmd.value;
        if(room==='off'||room==='open'){
          setLumniPin(null);
          for(const [k,v] of combos)if(v.row.platform==='lumni')combos.delete(k);
        }
        status();
      }
    }
    if(cmd.type==='kick-status' && typeof cmd.account==='string' && ['waiting','live','offline','error'].includes(cmd.value)) {
      if(settings.kick.includes(cmd.account) && kick[cmd.account]!==cmd.value) {kick[cmd.account]=cmd.value;status();}
    }
    if(cmd.type==='media' && typeof cmd.id==='string') attachMedia(cmd.id, cmd.media, cmd.mediaKind);
    if(cmd.type==='media-fail' && typeof cmd.id==='string') failMedia(cmd.id, cmd.mediaKind);
    if(cmd.type==='avatar' && typeof cmd.avatar==='string') attachAvatar(cmd.id, cmd.avatar, cmd.user, 'kick');
    if (cmd.type==='lumni' && Array.isArray(cmd.rows)) for(const item of cmd.rows.slice(-50)) push({...item,channel:cmd.channel,platform:'lumni'});
    if (cmd.type==='kick' && Array.isArray(cmd.rows)) for(const item of cmd.rows.slice(-50)) push({...item,channel:cmd.channel,platform:'kick'});
    if (cmd.type==='youtube' && Array.isArray(cmd.rows)) for(const item of cmd.rows.slice(-50)) push({...item,platform:'youtube'});
    if (cmd.type==='twitch' && Array.isArray(cmd.rows)) for(const item of cmd.rows.slice(-50)) push({...item,platform:'twitch'});
  }catch{}
});
input.on('close',()=>process.exit(0));
