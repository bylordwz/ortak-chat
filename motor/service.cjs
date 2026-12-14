'use strict';
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const readline = require('node:readline');
const root = path.join(__dirname,'www');
const port = 4850;
const address = '127.0.0.1';
const hosts = new Set(['localhost:'+port, address+':'+port]);
const configDir = path.join(process.env.LOCALAPPDATA || require('node:os').homedir(), 'OrtakChatStudio');
const file = path.join(configDir, 'tercihler.json');
const defaults = {width:460, height:720, theme:'gece', size:19, opacity:88, limit:7, duration:30, avatar:false, badges:true, gifts:true, motion:false, source:'all', tiktok:[]};
const themes = ['gece','neon','kagit','terminal','seker','sade'];
const options = {theme:themes, source:['all','lumni','tiktok']};
const range = {width:[160,3840], height:[80,2160], size:[13,34], opacity:[0,100], limit:[1,16], duration:[0,180]};
function clean(raw) {
  const out = {...defaults};
  for (const [k,values] of Object.entries(options)) if (values.includes(raw[k])) out[k]=raw[k];
  for(const [k,[min,max]] of Object.entries(range)) if(Number.isFinite(raw[k])) out[k]=Math.min(max,Math.max(min,Math.round(raw[k])));
  for (const k of ['avatar','badges','gifts','motion']) if (typeof raw[k]==='boolean') out[k]=raw[k];
  if (Array.isArray(raw.tiktok)) out.tiktok=[...new Set(raw.tiktok.map(s=>String(s).toLowerCase().trim().replace(/^@/,'')).filter(s=>/^[a-z0-9_.]{1,24}$/.test(s)))].slice(0,4);
  return out;
}
let settings = {...defaults};
try { settings = clean(JSON.parse(fs.readFileSync(file,'utf8'))); } catch {}
let history = [], pending = [], batchTimer = null;
const clients = new Map(), seen = new Set();
let room = 'off';
let tiktok = {};
const state = () => ({room, tiktok, outputs:[...clients.values()].filter(mode=>mode==='obs').length});
function native(event) {
  process.stdout.write(JSON.stringify(event)+'\n');
}
function send(res, packet) {
  if (res.writableLength>256*1024) {res.destroy();return;}
  res.write('data: '+packet+'\n\n');
}
let mobile;
function broadcast(event, studioOnly=false) {
  if(mobile&&!studioOnly)mobile.publish(event);
  native(event);
  const data=JSON.stringify(event);
  for(const [res,mode] of clients) if(!studioOnly || mode==='studio') send(res,data);
}
function status() {broadcast({type:'status',value:state()},true);}
function presentation() {
  const {tiktok,...style}=settings;
  return style;
}
function emitConfig() {
  broadcast({type:'style',value:presentation()});
  const data=JSON.stringify({type:'accounts',value:settings.tiktok});
  for(const [res,mode] of clients) if(mode==='studio') send(res,data);
}
function flush() {
  batchTimer=null;
  if(!pending.length) return;
  const rows=pending;
  pending=[];
  history=history.concat(rows).slice(-50);
  broadcast({type:'rows',value:rows});
}
const text=(s,n)=>typeof s==='string'?s.replace(/[\x00-\x1F\x7f\u202A-\u202E\u2066-\u2069]/g,' ').trim().slice(0,n):'';
function push(data) {
  if(!data || !['tiktok','lumni'].includes(data.platform)) return;
  const message=text(data.text,500);
  if(!message || !['chat','gift','test'].includes(data.kind)) return;
  const key=data.platform+':'+data.kind+':'+text(data.id,300);
  if(data.id && seen.has(key)) return;
  if(data.id) seen.add(key);
  if(seen.size>1200) seen.delete(seen.values().next().value);
  let avatar='';
  if(settings.avatar && typeof data.avatar==='string' && data.avatar.length<1500 && /^https:\/\//i.test(data.avatar)) avatar=data.avatar;
  const row={platform:data.platform,kind:data.kind,user:text(data.user,50)||'İzleyici',text:message,
    level:Math.min(999,Math.max(0,Math.floor(Number(data.level)||0))),mod:!!data.mod,avatar,ts:Date.now()};
  pending.push(row);
  if (pending.length>50) pending.shift();
  if (!batchTimer) batchTimer=setTimeout(flush,90);
}
function clear() {
  clearTimeout(batchTimer);batchTimer=null;pending=[];history=[];
  broadcast({type:'clear'});
}
let connector = null;
function syncTikTok() {
  if (!connector && settings.tiktok.length) {
    try {
      connector=require('./tiktok.cjs').init(push,(account,mode)=>{
        if(!settings.tiktok.includes(account))return;
        if(tiktok[account]!==mode) {tiktok[account]=mode;status();}
      });
    } catch {for(const a of settings.tiktok) tiktok[a]='error';}
  }
  for(const a of Object.keys(tiktok)) if(!settings.tiktok.includes(a)) delete tiktok[a];
  connector?.sync(settings.tiktok);
  status();
}
function update(raw) {
  const next = clean({...settings,...raw});
  fs.mkdirSync(configDir,{recursive:true});
  fs.writeFileSync(file+'.tmp',JSON.stringify(next),'utf8');
  try { fs.renameSync(file+'.tmp',file); } catch { fs.copyFileSync(file+'.tmp',file); try{fs.unlinkSync(file+'.tmp');}catch{} }
  const changed = next.tiktok.join(',')!==settings.tiktok.join(',');
  settings=next;
  if (changed) {
    history=history.filter(m=>m.platform!=='tiktok');
    pending=pending.filter(m=>m.platform!=='tiktok');
    broadcast({type:'reset',value:history});
    syncTikTok();
  }
  emitConfig();
}
const assets = {'/':'studio.html','/obs':'obs.html','/obs/':'obs.html','/studio':'studio.html','/chat.css':'chat.css','/studio.css':'studio.css','/chat.js':'chat.js','/studio.js':'studio.js','/logo.svg':'logo.svg'};
const types={html:'text/html',css:'text/css',js:'text/javascript',svg:'image/svg+xml'};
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
  if (req.method==='GET' && Object.hasOwn(assets,p)) {
    const name=assets[p];
    try {
      const contents=fs.readFileSync(path.join(root,name));
      res.writeHead(200,{'Content-Type':types[name.split('.').pop()]+'; charset=utf-8'});
      res.end(contents);
    } catch {fail(500);}
    return;
  }
  if(req.method==='GET' && (p==='/events'||p==='/studio-events')) {
    const mode=p==='/events'?'obs':'studio';
    if(clients.size>=24) return fail(503);
    res.writeHead(200,{'Content-Type':'text/event-stream; charset=utf-8','Connection':'keep-alive'});
    res.write('retry: 1800\n\n');
    clients.set(res,mode);
    send(res,JSON.stringify({type:'init',style:presentation(),rows:history,...(mode==='studio'?{state:state(),accounts:settings.tiktok}:{})}));
    res.on('close',()=>{ clients.delete(res); if(mode==='obs') status(); });
    if(mode==='obs') status();
    return;
  }
  if(req.method==='POST' && ['/save','/clear','/test'].includes(p)) {
    const ct=(req.headers['content-type']||'').split(';')[0].trim().toLowerCase();
    if(req.headers.origin!==origin || ct!=='application/json')return fail(403);
    try {
      const chunks=[];
      let size=0;
      for await(const c of req) {
        if((size+=c.length)>8192) return fail(413);
        chunks.push(c);
      }
      const body=JSON.parse(Buffer.concat(chunks).toString('utf8'));
      if (p==='/save') update(body);
      if (p==='/clear') clear();
      if (p==='/test') push({platform:settings.source==='tiktok'?'tiktok':'lumni',kind:'test',user:'Yayın testi',text:'Sohbet ekranda görünüyor ✨'});
      res.writeHead(200,{'Content-Type':'application/json'});res.end('{"ok":true}');
    } catch {fail(400);}
    return;
  }
  fail(404);
});
server.on('error',err=>{native({type:'error',code:err.code});process.exitCode=1;process.stdin.destroy();});
server.listen(port,address,()=>{
  native({type:'init',style:presentation(),state:state()});
  syncTikTok();
});
server.on('clientError',(_,socket)=>socket.destroy());
const input=readline.createInterface({input:process.stdin,crlfDelay:Infinity});
input.on('line',line=>{
  if(line.length>100000)return;
  try {
    const cmd=JSON.parse(line);
    if(cmd.type==='clear') clear();
    if(cmd.type==='phones'){
      if(!mobile)mobile=require('./mobile.cjs').create(native,()=>({rows:history,style:presentation()}));
      native({type:'adapters',items:mobile.adapters()});
    }
    if(cmd.type==='pair'&&mobile&&Number.isInteger(cmd.index))mobile.start(cmd.index);
    if(cmd.type==='unpair'&&mobile){mobile.stop();mobile=null;}
    if(cmd.type==='room' && ['off','open','room','live'].includes(cmd.value)) {
      if(room!==cmd.value) {room=cmd.value;status();}
    }
    if (cmd.type==='lumni' && Array.isArray(cmd.rows)) for(const item of cmd.rows.slice(-50)) push({...item,platform:'lumni'});
  }catch{}
});
input.on('close',()=>process.exit(0));
