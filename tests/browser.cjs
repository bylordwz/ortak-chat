const {chromium}=require('../motor/node_modules/playwright-core');
const {spawn}=require('child_process'),fs=require('fs'),path=require('path'),assert=require('assert/strict');
const root=path.resolve(__dirname,'../motor');
const home=path.join(__dirname,'tempBrowser'+Date.now());
const base='http://localhost:4850';
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
let child,lines=[],errors=[],browser;
async function start(){
 const proc=spawn(process.execPath,['service.cjs'],{cwd:root,env:{...process.env,LOCALAPPDATA:home},windowsHide:true,stdio:'pipe'});
 child=proc;
 let ok=false;
 require('readline').createInterface({input:proc.stdout}).on('line',l=>{const p=JSON.parse(l);lines.push(p);if(p.type==='init')ok=true;});
 proc.stderr.on('data',s=>errors.push(String(s)));
 for(let i=0;i<60&&!ok;i++)await sleep(100);assert(ok,'Node init');
}
async function stop(){
 if(!child || child.exitCode!==null)return;
 const done=new Promise(r=>child.once('exit',r));child.stdin.end();await done;
}
const command=obj=>child.stdin.write(JSON.stringify(obj)+'\n');
const inject=rows=>command({type:'lumni',rows});
const message=(id,user='Ülkü',text='İyi yayınlar! 🎉',kind='chat')=>({id,user,text,kind,level:17});
const testRows=[message('one'),message('two','Şule','Buralar çok güzel olmuş!'),message('three','Emir','🎁 Alkış ×2','gift')];
(async()=>{
 await start();
 browser=await chromium.launch({channel:'msedge',headless:true});
 const context=await browser.newContext({viewport:{width:1360,height:900},locale:'tr-TR'});
 const page=await context.newPage(),obs=await context.newPage();
 for(const p of [page,obs]){
  p.on('pageerror',e=>errors.push(e.message));p.on('console',m=>{if(m.type()==='error'&&!m.text().includes('ERR_CONNECTION'))errors.push(m.text());});
 }
 await obs.setViewportSize({width:460,height:720});
 await page.goto(base,{waitUntil:'domcontentloaded'});await obs.goto(base+'/obs',{waitUntil:'domcontentloaded'});
 await page.waitForFunction(()=>document.querySelector('#status').classList.contains('ok'));
 await page.waitForTimeout(320);
 await page.screenshot({path:__dirname+'/panel.png',fullPage:true});
 assert.equal(await obs.locator('.row').count(),0);assert.equal(await obs.locator('body').innerText(),'');
 assert.equal(await obs.locator('body').evaluate(n=>getComputedStyle(n).backgroundColor),'rgba(0, 0, 0, 0)');
 assert.equal(await page.locator('#url').inputValue(),base+'/obs');
 for(const [id,n]of [['width','330'],['height','420']]){
  await page.fill('#'+id,n);await page.press('#'+id,'Enter');
 }
 await obs.waitForFunction(()=>{const r=document.querySelector('#stream').getBoundingClientRect();return r.width===330&&r.height===420&&r.bottom===720;});
 await page.click('#reset');
 await obs.waitForFunction(()=>document.querySelector('#stream').offsetWidth===460);
 assert.equal((await fetch(base+'/test',{method:'POST',headers:{Origin:'https://example.org','Content-Type':'application/json'},body:'{}'})).status,403);
 assert.equal((await fetch('http://127.0.0.1:4850/obs')).status,200);
 await page.click('#channels');
 command({type:'room',value:'open'});await page.waitForFunction(()=>document.querySelector('#lmState').textContent==='Oda bekleniyor');
 command({type:'room',value:'room'});await page.waitForFunction(()=>document.querySelector('#lmState').textContent==='Odada · Bağlı');
 command({type:'room',value:'live'});await page.waitForFunction(()=>document.querySelector('#lmState').textContent==='Odada · Canlı');
 command({type:'room',value:'off'});await page.waitForFunction(()=>document.querySelector('#lmState').textContent==='Kapalı');
 await page.click('#close');
 assert.equal(await page.locator('.theme').count(),6);
 const style=async patch=>page.evaluate(body=>fetch('/save',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}).then(r=>r.ok),patch);
 inject(testRows);inject(testRows);await obs.waitForSelector('.gift');
 assert.equal(await obs.locator('.row').count(),3);assert((await obs.locator('body').innerText()).includes('İyi yayınlar! 🎉'));
 for(const key of ['neon','kagit','terminal','seker','sade','gece']){
   await page.click('.theme.'+key);
   await obs.waitForSelector('.stream[data-theme="'+key+'"]');
   assert.equal(await obs.locator('.row').count(),3);
   await obs.screenshot({path:__dirname+'/'+key+'.png',omitBackground:true});
 }
 await page.setViewportSize({width:390,height:844});
 await page.screenshot({path:__dirname+'/mobile.png',fullPage:true});
 for(const width of [340,390,640,800,960,1180,1360]){
  await page.setViewportSize({width,height:900});
  assert(await page.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'screen '+width);
 }
 await page.click('#channels');await page.fill('#users','a/b');
 await page.click('#connect button');assert((await page.locator('#warn').innerText()).length);await page.fill('#users','');await page.click('#connect button');
 await page.click('#gifts');await obs.waitForSelector('.gift',{state:'detached'});assert.equal(await obs.locator('.row').count(),2);
 await page.selectOption('#source','tiktok');await obs.waitForSelector('.row',{state:'detached'});
 await page.click('#test');await obs.waitForSelector('.tt');assert.equal(await obs.locator('.row').count(),1);
 await page.click('#clear');await obs.waitForSelector('.row',{state:'detached'});
 await page.click('#reset');await page.waitForTimeout(420);
 await style({duration:1,limit:3,theme:'neon'});await obs.waitForSelector('.stream[data-theme="neon"]');
 inject([message('four','<Yayın>','<b>Türkçe</b>')]);await obs.waitForSelector('.row');
 assert.equal(await obs.locator('.comment').innerText(),'<b>Türkçe</b>');
 await obs.waitForSelector('.row',{state:'detached',timeout:2500});
 await style({duration:0,limit:6,theme:'seker',avatar:true,motion:false});
 for(let i=0;i<40;i++) inject(Array.from({length:50},(_,j)=>message('id'+(i*50+j),'Yayın','Satır '+(i*50+j))));
 await obs.getByText('Satır 1999',{exact:true}).waitFor({timeout:4000});
 assert.equal(await obs.locator('.row').count(),6);assert.equal(await obs.locator('.avatar').count(),6);
 const item=await obs.locator('.row').last().boundingBox();assert(item.y+item.height<=720);
 await stop();await sleep(500);await start();
 await page.waitForFunction(()=>document.getElementById('status').classList.contains('ok'),{},{timeout:10000});
 await obs.waitForSelector('.row',{state:'detached'});
 inject([message('again')]);await obs.waitForSelector('.row .avatar',{timeout:5500});
 assert.equal(await obs.locator('.stream').getAttribute('data-theme'),'seker');
 const out=await obs.locator('body').innerText();assert(!out.includes('Satır'));
 console.log('OK. 6 themes / blank transparent source / 2000 rows / filtering / expiry / dedup / clear / reconnect / persistence. Errors:',errors);
 assert.equal(errors.length,0);
})().catch(e=>{console.error(e);process.exitCode=1}).finally(async()=>{await browser?.close();await stop();});
