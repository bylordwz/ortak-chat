'use strict';
const fs=require('node:fs');
const actions=['show','schema','preview','apply','undo'];
const [action,...args]=process.argv.slice(2);
function readPatch(){
 if(args.length===1&&args[0]==='-')return JSON.parse(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,''));
 const result={};
 for(const pair of args){
  const parts=/^(obs|panel)\.([a-zA-Z]+)=([a-zA-Z0-9_-]+)$/.exec(pair);
  if(!parts)throw Error('Örnek: obs.theme=hale panel.size=20');
  const [,section,key,raw]=parts;
  const fields=result[section]??={};
  if(Object.hasOwn(fields,key))throw Error('Tekrarlanan alan: '+key);
  fields[key]=raw==='true'||raw==='false'?raw==='true':/^\d+$/.test(raw)?Number(raw):raw;
 }
 return result;
}
async function main(){
 if(!action||['help','--help','-h'].includes(action)){
  console.log('node motor/ayar.cjs show | schema | preview obs.theme=hale panel.size=20 | apply obs.theme=hale | undo\nJSON girişi: preview - veya apply -\nKılavuz: AGENTS.md');
  return;
 }
 if(!actions.includes(action))throw Error('İşlem bulunamadı. help komutunu kullan.');
 const write=action==='preview'||action==='apply';
 if(!write&&args.length)throw Error('Bu işlem ek alan kabul etmiyor.');
 const body=JSON.stringify({action,patch:write?readPatch():undefined});
 const res=await fetch('http://127.0.0.1:4850/settings',{method:'POST',redirect:'error',signal:AbortSignal.timeout(4000),
  headers:{'Content-Type':'application/json','X-Ortak-Settings':'1'},body}).catch(()=>null);
 if(!res)throw Error('Ortak Chat 2.11.2 veya daha yeni bir sürüm açık olmalı.');
 if(res.status===404)throw Error('Çalışan Ortak Chat sürümü ayar aracını desteklemiyor.');
 const data=await res.json();
 if(!res.ok)throw Error(data.error||'Ayar isteği başarısız.');
 console.log(JSON.stringify(data,null,2));
}
main().catch(e=>{console.error(JSON.stringify({error:e.message}));process.exitCode=1;});
