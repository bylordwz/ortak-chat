'use strict';
// Run against the Java client without entering a real account or publishing a code.
const {spawn,execFileSync}=require('node:child_process');
const path=require('node:path'),fs=require('node:fs'),os=require('node:os');
const out=fs.mkdtempSync(path.join(os.tmpdir(),'ortak-test-'));
const java=path.join(process.env.JAVA_HOME,'bin');
execFileSync(path.join(java,'javac.exe'),['-encoding','UTF-8','-d',out,path.join(__dirname,'../android/ChatLink.java'),path.join(__dirname,'PhoneTest.java')]);
const server=require('../motor/mobile.cjs').create(event=>{
 if(event.status==='connected'){
   server.publish({type:'rows',value:[{text:'Selam'}]});
   server.publish({type:'highlight',value:{text:'Sabit'}});
   server.publish({type:'gift-update',value:{text:'Cay',giftCount:8}});
   server.publish({type:'clear'});
 }else if(event.status==='ready'){
   const child=spawn(path.join(java,'java.exe'),['-cp',out,'app.ortakchat.mobile.PhoneTest'],{stdio:['pipe','inherit','inherit'],timeout:18000,windowsHide:true});
   child.on('exit',code=>{server.stop();process.exitCode=code===0?0:1;});
   child.stdin.end(event.code+'\n');
 }else if(event.status!=='waiting') throw Error('Test requires a private network adapter with TCP 4851 available');
},()=>({rows:[{text:'Merhaba',avatar:'avatar-secret'}]}));
server.start();
