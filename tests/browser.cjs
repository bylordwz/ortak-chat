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
 assert.equal(await page.locator('.theme').count(),12);
 const style=async patch=>page.evaluate(body=>fetch('/save',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}).then(r=>r.ok),patch);
 await style({duration:0});
 inject(testRows);inject(testRows);await obs.waitForSelector('.gift');
 assert.equal(await obs.locator('.row').count(),3);assert((await obs.locator('body').innerText()).includes('İyi yayınlar! 🎉'));
 for(const key of ['neon','kagit','terminal','seker','sade','kor','buz','retro','altin','orman','gunduz','gece']){
   await page.click('.theme.'+key);
   await obs.waitForSelector('.stream[data-theme="'+key+'"]');
   assert.equal(await obs.locator('.row').count(),3);
   await obs.screenshot({path:__dirname+'/'+key+'.png',omitBackground:true});
 }
 await page.setViewportSize({width:390,height:844});
 await page.screenshot({path:__dirname+'/mobile.png',fullPage:true});
 for(const width of [340,390,640,800,960,1180,1360]){
  await page.setViewportSize({width,height:900});
  assert(await page.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'screen obs '+width);
 }
 assert.equal(await page.locator('#copyObs').isVisible(),false);
 await page.click('#tabPanel');
 assert.equal(await page.locator('#copyObs').isVisible(),true);
 for(const width of [340,390,640,800,960,1180,1360]){
  await page.setViewportSize({width,height:900});
  assert(await page.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'screen panel '+width);
 }
 await page.setViewportSize({width:1360,height:900});
 await page.click('.theme.neon');
 await page.selectOption('#font','georgia');
 await page.click('#bold');
 await page.click('#timestamps');
 await page.waitForTimeout(350);
 // Panel changes MUST NOT affect OBS theme or font
 assert.equal(await obs.locator('.stream').getAttribute('data-theme'),'gece');
 assert.equal(await obs.evaluate(()=>getComputedStyle(document.querySelector('#stream')).getPropertyValue('--font').trim()),'');
 const panelEvents=lines.filter(x=>x.type==='panel');
 assert(panelEvents.length>0,'native panel event');
 const lastPanel=panelEvents[panelEvents.length-1].value;
 assert.equal(lastPanel.theme,'neon');
 assert.equal(lastPanel.font,'georgia');
 assert.equal(lastPanel.bold,true);
 assert.equal(lastPanel.timestamps,true);
 // OBS font change works independently without changing panel
 await page.click('#tabObs');
 await page.selectOption('#font','consolas');
 await obs.waitForFunction(()=>getComputedStyle(document.querySelector('#stream')).getPropertyValue('--font').includes('Consolas'));
 await page.selectOption('#font','default');
 await page.waitForTimeout(320);
 await page.click('#channels');await page.fill('#users','a/b');
 await page.click('#connect button');assert((await page.locator('#warn').innerText()).length);await page.fill('#users','');
 await page.fill('#kickUsers','bad/slug!');await page.click('#connect button');assert((await page.locator('#warn').innerText()).length);
 await page.fill('#kickUsers','');await page.fill('#ytUsers','http://example.com/nope');await page.click('#connect button');assert((await page.locator('#warn').innerText()).length);
 await page.fill('#ytUsers','');await page.fill('#twitchUsers','bad channel!');await page.click('#connect button');assert((await page.locator('#warn').innerText()).length);
 await page.fill('#twitchUsers','');await page.click('#connect button');
 await page.click('#gifts');await obs.waitForSelector('.gift',{state:'detached'});assert.equal(await obs.locator('.row').count(),2);
 command({type:'kick',rows:[{id:'kk-1',user:'Kicker',text:'@Yayıncı :KEKW: Kick :LUL: selam!',tags:['VIP'],emotes:[{code:':KEKW:',url:'https://files.kick.com/emotes/37226/fullsize'},{code:':LUL:',url:'https://files.kick.com/emotes/1234/fullsize'}],kind:'chat',level:30,mod:true}]});
 command({type:'youtube',rows:[{id:'yt-1',user:'YouTuber',text:'YouTube selam!',kind:'chat'}]});
 command({type:'twitch',rows:[{id:'tw-1',user:'Twitcher',text:'Twitch merhaba!',tags:['İlk mesaj'],kind:'chat',level:6}]});
 await obs.waitForSelector('.kk');await obs.waitForSelector('.yt');await obs.waitForSelector('.tw');
 await obs.waitForSelector('.row.kk .mention');
 await obs.waitForSelector('.row.kk .tag');
 assert.equal(await obs.locator('.row.kk .inline-emote').count(),2);
 assert.equal(await obs.locator('.row.kk .mention').innerText(),'@Yayıncı');
 assert.equal(await obs.locator('.row.kk .tag').innerText(),'VIP');
 const mentionColor=await obs.locator('.row.kk .mention').evaluate(n=>getComputedStyle(n).color);
 assert(mentionColor==='rgb(255, 169, 77)'||mentionColor==='rgb(201, 74, 0)','orange mention color: '+mentionColor);
 // Moderation filter + Highlight / Alert / Poll widget tests
 await style({blockedWords:'yasakli',blockedUsers:'Nightbot'});
 command({type:'twitch',rows:[{id:'tw-ban1',user:'Nightbot',text:'spam mesaj',kind:'chat'},{id:'tw-ban2',user:'Normal',text:'bu yasakli kelime',kind:'chat'}]});
 await sleep(180);
 assert(!(await obs.locator('body').innerText()).includes('spam mesaj'));
 assert(!(await obs.locator('body').innerText()).includes('yasakli kelime'));
 await style({blockedWords:'',blockedUsers:''});
 const spotPage=await context.newPage(),alertPage=await context.newPage(),pollPage=await context.newPage();
 await spotPage.goto(base+'/highlight',{waitUntil:'domcontentloaded'});
 await alertPage.goto(base+'/alert?sound=0',{waitUntil:'domcontentloaded'});
 await pollPage.goto(base+'/poll',{waitUntil:'domcontentloaded'});
 command({type:'highlight',id:'kk-1'});
 await spotPage.waitForSelector('.spotlight');
 assert((await spotPage.locator('.spotlight').innerText()).includes('Kicker'));
 command({type:'twitch',rows:[{id:'tw-sub1',user:'Abone',text:'🎁 Abone oldu (3 ay)',kind:'gift'}]});
 await alertPage.waitForSelector('.alert-card');
 await page.evaluate(()=>fetch('/poll',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action:'start',question:'Hangi oyun?',options:['Valo','CS2']})}));
 command({type:'lumni',rows:[{id:'lm-v1',user:'Oy1',text:'!1',kind:'chat'}]});
 command({type:'twitch',rows:[{id:'tw-v2',user:'Oy2',text:'!2',kind:'chat'}]});
 await pollPage.waitForSelector('.poll-box');
 await pollPage.waitForFunction(()=>document.querySelector('.poll-foot')?.textContent.includes('2 oy'));
 await spotPage.close();await alertPage.close();await pollPage.close();
 await page.selectOption('#source','kick');await obs.waitForFunction(()=>document.querySelectorAll('.row').length===1&&Boolean(document.querySelector('.row.kk')));
 await page.selectOption('#source','youtube');await obs.waitForFunction(()=>document.querySelectorAll('.row').length===1&&Boolean(document.querySelector('.row.yt')));
 await page.selectOption('#source','twitch');await obs.waitForFunction(()=>document.querySelectorAll('.row').length>=1&&Boolean(document.querySelector('.row.tw')));
 await page.selectOption('#source','tiktok');await obs.waitForSelector('.row',{state:'detached'});
 await page.click('#test');await obs.waitForSelector('.tt');assert.equal(await obs.locator('.row').count(),1);
 await page.click('#clear');await obs.waitForSelector('.row',{state:'detached'});
 await page.selectOption('#source','all');
 command({type:'kick',rows:[{id:'kk-av',user:'AvUser',text:'Avatar patch',kind:'chat'}]});
 await obs.waitForSelector('.row.kk');
 command({type:'avatar',id:'kk-av',user:'AvUser',avatar:'https://files.kick.com/images/user/1/profile_image/test.webp'});
 await sleep(150);
 assert(lines.some(x=>x.type==='avatar'&&x.id==='kk-av'),'native avatar patch event');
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
 const initNative=lines.find(x=>x.type==='init');
 assert(initNative && typeof initNative.mediaToken==='string' && initNative.mediaToken.length>=16,'mediaToken');
 const tinyGif=Buffer.from('R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7','base64');
 assert.equal((await fetch(base+'/internal-media',{method:'POST',headers:{'Content-Type':'image/gif','X-Ortak-Token':'bad','X-Media-Key':'bad1'},body:tinyGif})).status,403);
 inject([{id:'gif-1',user:'Ece',text:'',kind:'chat',level:5,mediaKind:'gif',mediaPending:true}]);
 await obs.waitForSelector('.media-loading');
 const upRes=await fetch(base+'/internal-media',{method:'POST',headers:{'Content-Type':'image/gif','X-Ortak-Token':initNative.mediaToken,'X-Media-Key':'lumni-99','X-Message-Id':'gif-1','X-Media-Kind':'gif'},body:tinyGif});
 assert.equal(upRes.status,200);
 await obs.waitForSelector('.media-img');
 await obs.waitForFunction(()=>{const img=document.querySelector('.media-img');return img&&img.complete&&img.naturalWidth===1;});
 assert.equal(await obs.locator('.media-loading').count(),0);
 const item=await obs.locator('.row').last().boundingBox();assert(item.y+item.height<=720);
 await stop();await sleep(500);await start();
 await page.waitForFunction(()=>document.getElementById('status').classList.contains('ok'),{},{timeout:10000});
 await obs.waitForSelector('.row',{state:'detached'});
 inject([message('again')]);await obs.waitForSelector('.row .avatar',{timeout:5500});
 assert.equal(await obs.locator('.stream').getAttribute('data-theme'),'seker');
 assert.equal(await page.locator('#copyObs').isVisible(),false);
 await page.click('#tabPanel');
 assert.equal(await page.locator('#copyObs').isVisible(),true);
 assert.equal(await page.locator('#font').inputValue(),'georgia');
 assert(await page.locator('.theme.neon').evaluate(el=>el.classList.contains('selected')));
 assert.equal(await page.locator('#bold').isChecked(),true);
 assert.equal(await page.locator('#timestamps').isChecked(),true);
 const out=await obs.locator('body').innerText();assert(!out.includes('Satır'));
  console.log('OK. 12 themes / Twitch / inline emotes / highlight / alert / poll / filters / orange tags / 2000 rows / persistence. Errors:',errors);
 assert.equal(errors.length,0);
})().catch(e=>{console.error(e);process.exitCode=1}).finally(async()=>{await browser?.close();await stop();});
