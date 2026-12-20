const {chromium}=require('../motor/node_modules/playwright-core');
const {spawn}=require('node:child_process'),assert=require('node:assert/strict');
const path=require('node:path'),fs=require('node:fs'),os=require('node:os');
const base='http://localhost:4850';
const home=fs.mkdtempSync(path.join(os.tmpdir(),'ortak-desk-'));
const child=spawn(process.execPath,['service.cjs'],{cwd:path.resolve(__dirname,'../motor'),env:{...process.env,LOCALAPPDATA:home},windowsHide:true});
const errors=[];
child.stderr.on('data',buf=>errors.push(String(buf)));
const ready=new Promise((resolve,reject)=>{
 const timer=setTimeout(()=>reject(Error('Server unavailable')),6000);
 require('node:readline').createInterface({input:child.stdout}).on('line',l=>{
  if(JSON.parse(l).type==='init'){clearTimeout(timer);resolve();}
 });
});
const inject=rows=>child.stdin.write(JSON.stringify({type:'lumni',rows})+'\n');
const msg=(id,user,text,kind='chat')=>({id,user,text,kind});
let browser;
(async()=>{
 await ready;
 browser=await chromium.launch({channel:'msedge',headless:true});
 const context=await browser.newContext({viewport:{width:1060,height:780},locale:'tr-TR'});
 const [desk,obs,studio]=await Promise.all([context.newPage(),context.newPage(),context.newPage()]);
 for(const p of [desk,obs,studio]){
  p.setDefaultTimeout(9000);
  p.on('pageerror',e=>errors.push(e.message));
 }
 await Promise.all([desk.goto(base+'/yonet'),obs.goto(base+'/obs'),studio.goto(base)]);
 await desk.waitForSelector('#status.online');
 await studio.waitForSelector('#status.ok');
 const save=data=>studio.evaluate(data=>fetch('/save',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)}).then(r=>r.ok),data);
 await save({hideCommands:true,blockedUsers:'SpamBot',blockedWords:'yasak',duration:0});
 await studio.reload();
 await studio.waitForSelector('#status.ok');
 assert(await studio.isChecked('#hideCommands'));
 assert.equal(await studio.inputValue('#blockedUsers'),'SpamBot');
 assert.equal(await studio.inputValue('#blockedWords'),'yasak');
 inject([msg('1','İpek','Yeni harita ne zaman geliyor?'),msg('2','Eren','@İpek bugün sanırım.'),msg('3','Mira','Gül ×2','gift'),msg('4','Test','!puan'),msg('5','SpamBot','test'),msg('6','Arda','Yasak')]);
 await desk.waitForSelector('#feed article:nth-child(3)');
 assert.equal(await desk.locator('#feed article').count(),3);
 await desk.click('[data-type=questions]');
 await desk.fill('#search','ipek');
 await desk.waitForFunction(()=>document.querySelectorAll('#feed article').length===1);
 await desk.click('#feed button');
 await desk.waitForSelector('#queue article');
 await desk.click('#reset');
 await desk.click('[data-type=mentions]');
 await desk.waitForFunction(()=>document.querySelectorAll('#feed article').length===1);
 assert.match(await desk.innerText('#feed'),/Eren/);
 await desk.click('#feed button');
 await desk.waitForSelector('#queue article:nth-child(2)');
 await desk.click('#reset');
 await desk.click('#pause');
 inject([msg('7','Selim','Bir tur daha oynayalım mı?'),msg('8','Duru','Harika yayın!')]);
 await obs.getByText('Harika yayın!').waitFor();
 await desk.waitForFunction(()=>document.querySelector('#pause').textContent.includes('(2)'));
 assert(!(await desk.innerText('#feed')).includes('Harika'));
 await desk.click('#pause');
 await desk.getByText('Harika yayın!').waitFor();
 const other=await context.newPage();
 await other.goto(base+'/yonet');
 await other.waitForSelector('#queue article:nth-child(2)');
 await other.click('#next');
 await obs.locator('.pinned').getByText('İpek',{exact:true}).waitFor();
 await desk.waitForSelector('#pin:not([hidden])');
 if(process.env.DESK_PREVIEW)await desk.screenshot({path:process.env.DESK_PREVIEW});
 for(const width of [280,340,480,820,1060]){
  await desk.setViewportSize({width,height:740});
  assert(await desk.evaluate(()=>document.body.scrollWidth<=innerWidth+1),'width '+width);
  if(width<761){await desk.click('#view');await desk.waitForSelector('#queue article');await desk.click('#view');}
 }
 await desk.click('#unpin');
 await obs.waitForSelector('.pinned',{state:'detached'});
 for(let i=0;i<5;i++){
  inject(Array.from({length:50},(_,j)=>msg('f'+i+'-'+j,'Ozan','Mesaj '+i+'-'+j)));
  await desk.getByText('Mesaj '+i+'-49',{exact:true}).waitFor();
 }
 assert.equal(await desk.locator('#feed article').count(),200);
 await desk.click('#next');
 await obs.locator('.pinned').getByText('Eren',{exact:true}).waitFor();
 await desk.locator('#feed button').first().click();
 await other.waitForSelector('#queue article');
 child.stdin.write('{"type":"clear"}\n');
 await desk.waitForSelector('#feed article',{state:'detached'});
 await other.waitForSelector('#queue article',{state:'detached'});
 await obs.waitForSelector('.pinned',{state:'detached'});
 assert.deepEqual(errors,[]);
 console.log('OK: filters, pause, two desks, queue, pin, history, clearing, responsive layout');
})().catch(e=>{console.error(e,errors);process.exitCode=1;}).finally(async()=>{
 await browser?.close();
 child.stdin.end();
});
