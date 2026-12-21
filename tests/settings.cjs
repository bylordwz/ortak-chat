'use strict';
const assert=require('node:assert/strict');
const fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {spawn,spawnSync}=require('node:child_process');
const cwd=path.resolve(process.argv[2]||path.join(__dirname,'..'),'motor');
const node=fs.existsSync(path.join(cwd,'node.exe'))?path.join(cwd,'node.exe'):process.execPath;
const home=fs.mkdtempSync(path.join(os.tmpdir(),'ortak-settings-'));
const file=path.join(home,'OrtakChatStudio','tercihler.json');
fs.mkdirSync(path.dirname(file));
fs.writeFileSync(file,JSON.stringify({blockedUsers:'TEST_USER',blockedWords:'TEST_WORD',customCss:'.row{color:red}',theme:'gece'}));
const opts={cwd,env:{...process.env,LOCALAPPDATA:home},windowsHide:true};
const engine=spawn(node,['service.cjs'],opts);
const lines=require('node:readline').createInterface({input:engine.stdout});
const ready=new Promise((resolve,reject)=>{
 const timer=setTimeout(()=>reject(Error('Startup failed. Port 4850 must be free.')),6000);
 lines.on('line',l=>{if(JSON.parse(l).type==='init'){clearTimeout(timer);resolve();}});
});
function run(command,expected=0,input=''){
 const r=spawnSync(node,['ayar.cjs',...command.split(' ')],{...opts,input,encoding:'utf8',timeout:7500});
 assert.equal(r.status,expected,command+': '+r.stderr);
 const text=expected?r.stderr:r.stdout;
 assert(!/TEST_USER|TEST_WORD|"(?:customCss|blockedUsers|blockedWords|twitch)"\s*:/.test(text));
 return JSON.parse(text);
}
(async()=>{
 await ready;
 const initial=run('show').settings;
 assert(run('schema').schema.obs.theme.enum.includes('hale'));
 assert.equal(run('preview obs.theme=hale panel.size=20').changes.length,2);
 assert.deepEqual(run('show').settings,initial);
 for(const invalid of ['obs.theme=hale panel.size=900','obs.nameSize=4','obs.customCss=x','panel.theme=x','obs.media=yes','panel.__proto__=abc'])run('apply '+invalid,1);
 assert.deepEqual(run('show').settings,initial);
 const current=run('apply -',0,'{"obs":{"theme":"hale","avatarSize":56},"panel":{"size":20}}').settings;
 assert.equal(current.obs.theme,'hale');
 assert.equal(current.panel.size,20);
 assert.equal(current.obs.avatarSize,56);
 assert.deepEqual(run('show').settings,current);
 assert.equal(JSON.parse(fs.readFileSync(file)).blockedUsers,'TEST_USER');
 assert.deepEqual(run('undo').settings,initial);
 run('undo',1);
 run('apply obs.theme=hale');
 const base='http://127.0.0.1:4850';
 const headers={'Content-Type':'application/json',Origin:base};
 assert.equal((await fetch(base+'/save',{method:'POST',headers,body:'{"theme":"neon"}'})).status,200);
 run('undo',1);
 assert.equal(run('show').settings.obs.theme,'neon');
 assert.equal((await fetch(base+'/settings',{method:'POST',headers,body:'{"action":"show"}'})).status,403);
 console.log('OK: schema, preview, JSON apply, validation, private fields, undo and edit conflicts');
})().catch(e=>{console.error(e);process.exitCode=1;}).finally(()=>engine.stdin.end());
