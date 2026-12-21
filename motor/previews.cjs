'use strict';
const https=require('node:https');
const dns=require('node:dns').promises;
const ipaddr=require('ipaddr.js');
const sharp=require('sharp');
const MAX=6*1024*1024;
const pages=new Set(['tenor.com','www.tenor.com','hizliresim.com','www.hizliresim.com']);
const mediaHost=/^(?:media\d?\.tenor\.com|i\.hizliresim\.com)$/;
function check(raw){
 if(!raw||raw.length>1024||!/^https:\/\//i.test(raw)||/[\s\\@]/.test(raw))return;
 let u;
 try{u=new URL(raw);}catch{return;}
 if(u.port||u.username||u.password||u.protocol!=='https:')return;
 const host=u.hostname;
 if(pages.has(host)){
  if(host.endsWith('tenor.com')?!/^\/[a-z0-9_-]+\.gif$/i.test(u.pathname)&&!/^\/(?:[a-z]{2}(?:-[a-z]{2})?\/)?view\/[a-z0-9_%.-]+\/?$/i.test(u.pathname):!/^\/[A-Za-z0-9_-]{3,40}\/?$/.test(u.pathname))return;
 }else if(!mediaHost.test(host)||!/^\/[a-z0-9_%./-]+\.(?:gif|png|jpe?g|webp)$/i.test(u.pathname))return;
 u.hash='';u.search='';
 return u;
}
function find(text){
 for(let raw of text.match(/(?<![\w\/.=])https:\/\/[^\s<>"'\[\]()]+/gi)||[]){
  const u=check(raw.replace(/[.,;!?)\]}]+$/g,''));
  if(u)return u.href;
 }
}
async function read(u,signal){
 const result=await dns.lookup(u.hostname,{family:4,all:true});
 const publicIP=result.find(r=>ipaddr.parse(r.address).range()==='unicast');
 if(!publicIP||signal.aborted)throw Error('address');
 const isPage=pages.has(u.hostname);
 const limit=isPage?1024*1024:MAX;
 // Pin the checked address while retaining TLS hostname verification.
 return new Promise((resolve,reject)=>{
  const req=https.get(u,{agent:false,family:4,signal,
   lookup:(_host,_options,cb)=>cb(null,publicIP.address,4),
   headers:{Accept:isPage?'text/html':'image/gif,image/png,image/jpeg,image/webp','Accept-Encoding':'identity','User-Agent':'OrtakChat/2.11'}},
   async res=>{
    try{
     if([301,302,303,307,308].includes(res.statusCode)){
      const next=check(new URL(res.headers.location,u).href);
      if(!next||next.hostname.split('.').slice(-2).join('.')!==u.hostname.split('.').slice(-2).join('.'))throw Error('redirect');
      res.destroy();resolve({next});return;
     }
     const mime=(res.headers['content-type']||'').split(';')[0].trim().toLowerCase();
     if(res.statusCode!==200||Number(res.headers['content-length'])>limit||
       (!(isPage&&mime==='text/html')&&!['image/gif','image/png','image/jpeg','image/webp'].includes(mime)))throw Error('type');
     let size=0;const chunks=[];
     for await(const chunk of res){
      if((size+=chunk.length)>limit)throw Error('size');
      chunks.push(chunk);
     }
     resolve({bytes:Buffer.concat(chunks),mime});
    }catch(e){res.destroy();reject(e);}
   });
  req.on('error',reject);
 });
}
function imageOf(html,source){
 for(const tag of html.match(/<meta\s[^>]{1,2048}>/gi)||[]){
  if(!/\b(?:property|name)=["'](?:og:image(?::secure_url)?|twitter:image)["']/i.test(tag))continue;
  const url=check(tag.match(/\bcontent=["']([^"']+)["']/i)?.[1]);
  if(url&&mediaHost.test(url.hostname)&&source.hostname.endsWith('tenor.com')===url.hostname.endsWith('tenor.com'))return url;
 }
}
// Only use a compact variant explicitly published for the same Tenor asset.
function compactGif(html,original){
 if(!original||!/^media\d?\.tenor\.com$/.test(original.hostname))return;
 const id=original.pathname.match(/^\/(?:m\/)?([\w-]{11})[\w-]{5}\/([^/]+\.gif)$/i);
 if(!id)return;
 for(const match of html.matchAll(/https:\/\/media\.tenor\.com\/([\w-]{11})AAAAM\/([\w.%+-]+\.gif)/gi)){
  if(match[1]===id[1]&&match[2]===id[2]&&match[0]!==original.href)return check(match[0]);
 }
}
async function encode(bytes,mime){
 if(!bytes?.length||bytes.length>MAX)return;
 const signature=mime==='image/png'?bytes.subarray(0,8).toString('hex')==='89504e470d0a1a0a':
  mime==='image/jpeg'?bytes[0]===255&&bytes[1]===216&&bytes[2]===255:
  mime==='image/webp'?bytes.toString('ascii',0,4)==='RIFF'&&bytes.toString('ascii',8,12)==='WEBP':
  mime==='image/gif'&&/^GIF8[79]a$/.test(bytes.toString('ascii',0,6));
 if(!signature)return;
 const opt={failOn:'warning',limitInputPixels:12000000};
 const m=await sharp(bytes,opt).metadata();
 const frames=m.pages||1;
 if('image/'+m.format!==mime||frames>180||m.width>5000||m.height>5000||m.width*(m.pageHeight||m.height)*frames>24000000)return;
 const animated=frames>1;
 let job=sharp(bytes,{...opt,animated,limitInputPixels:24000000}).resize({width:animated?360:720,height:animated?280:540,fit:'inside',withoutEnlargement:true}).timeout({seconds:4});
 // Keep the entire timeline within the WPF renderer's 64-frame capacity.
 if(frames>64){
  const {data,info}=await job.ensureAlpha().raw().toBuffer({resolveWithObject:true});
  const h=info.height/frames;
  if(!Number.isInteger(h)||h<1||info.channels!==4)return;
  const stride=info.width*h*4;
  const step=Math.ceil(frames/64),delays=[];
  for(let i=0;i<frames;i+=step){
   data.copy(data,delays.length*stride,i*stride,(i+1)*stride);
   let ms=0;
   for(let j=i;j<Math.min(i+step,frames);j++)ms+=m.delay?.[j]||80;
   delays.push(Math.min(655350,ms));
  }
  const raw={width:info.width,height:h*delays.length,channels:4,pageHeight:h};
  job=sharp(data.subarray(0,stride*delays.length),{raw}).timeout({seconds:4});
  const buf=await job.gif({effort:2,delay:delays,loop:m.loop??0}).toBuffer();
  if(buf.length<=MAX)return {buf,mime:'image/gif',kind:'gif'};
  return;
 }
 const buf=await (animated?job.gif({effort:2}):job.png()).toBuffer();
 if(buf.length<=MAX)return {buf,mime:animated?'image/gif':'image/png',kind:animated?'gif':'image'};
}
async function load(url,signal){
 let u=check(url),fallback;
 for(let i=0;u&&i<5;i++){
  let response;
  try{response=await read(u,signal);}
  catch(error){
   if(!fallback||signal.aborted)throw error;
   u=fallback;fallback=null;
   continue;
  }
  const {next,bytes,mime}=response;
  if(next){u=next;continue;}
  if(mime==='text/html'){
   const html=bytes.toString('utf8');
   const original=imageOf(html,u);
   const compact=compactGif(html,original);
   u=compact||original;
   fallback=compact?original:null;
   continue;
  }
  const output=await encode(bytes,mime).catch(()=>undefined);
  if(output||!fallback)return output;
  u=fallback;fallback=null;
 }
}
const jobs=new Map();
let last=[];
function preview(url){
 if(jobs.has(url))return jobs.get(url);
 last=last.filter(t=>Date.now()-t<60000);
 if(jobs.size>=3||last.length>=24)return Promise.resolve();
 last.push(Date.now());
 const p=load(url,AbortSignal.timeout(8500)).catch(()=>undefined).finally(()=>jobs.delete(url));
 jobs.set(url,p);
 return p;
}
module.exports={find,preview,encode,imageOf,check};
