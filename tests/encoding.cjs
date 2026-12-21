'use strict';
// Run from a checkout, or pass a path to an unpacked Windows build.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=path.resolve(process.argv[2]||path.join(__dirname,'..'));
const utf8=new TextDecoder('utf-8',{fatal:true});
let checked=0;
function scan(dir){
 for(const item of fs.readdirSync(dir,{withFileTypes:true})){
  const name=path.join(dir,item.name);
  if(item.isDirectory()){
   if(!/^(?:node_modules|build|obj|bin|licenses|lisanslar|\.git|tempBrowser.*)$/.test(item.name))scan(name);
  }else if(/\.(?:cjs|js|css|cs|xaml|md|html|svg|txt|java|xml|json|ps1)$/i.test(item.name)){
   const text=utf8.decode(fs.readFileSync(name));
   assert(!/[\uFFFD\u0080-\u009F]|[\u00c3\u00c4\u00c5][\u0080-\u00bf\u0152\u0153\u0178\u2010-\u203a]|\u00e2[\u20ac\u02dc\u201c\u201d]|\u011f\u0178/.test(text),'Possible encoding issue: '+name);
   checked++;
  }
 }
}
scan(root);
assert(checked>5);
const chat=fs.readFileSync(path.join(root,'motor/www/chat.js'),'utf8');
for(const s of ['📌 SABİTLENDİ','★ ','×','GIF yükleniyor…'])assert(chat.includes(s),s);
console.log('UTF-8 and labels OK:',checked,'files');
