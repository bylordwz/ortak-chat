// Report only the public message ids that Lumni marks with its moderator badge.
(()=>{
 if(location.origin!=='https://app.lumni.live'||window.top!==window)return;
 const sent=new Set();
 let timer;
 function scan(){
  timer=null;
  const ids=[];
  for(const badge of document.querySelectorAll('[data-mod-etiketi]')){
   const row=badge.closest('[data-feed-channel][data-mesaj-id]');
   if(!row||row.closest('[data-konusma-mesaj],[data-dm],[data-private]'))continue;
   const id=row.getAttribute('data-mesaj-id');
   if(!id||id.length>256||sent.has(id))continue;
   sent.add(id);ids.push(id);
   if(sent.size>1000)sent.delete(sent.values().next().value);
   if(ids.length>=100)break;
  }
  if(ids.length)window.chrome.webview.postMessage(JSON.stringify({kind:'room-badges',ids}));
 }
 const observer=new MutationObserver(records=>{
  if(timer)return;
  for(const record of records){
   if(record.type==='attributes'||[...record.addedNodes].some(n=>n.nodeType===1&&(n.matches('[data-mod-etiketi]')||n.querySelector('[data-mod-etiketi]')))){
    timer=setTimeout(scan,60);break;
   }
  }
 });
 observer.observe(document,{childList:true,subtree:true,attributes:true,attributeFilter:['data-mesaj-id','data-mod-etiketi']});
 scan();
})();
