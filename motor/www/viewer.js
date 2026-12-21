'use strict';
(()=>{
 const modal=document.createElement('dialog');
 modal.id='viewer';
 modal.setAttribute('aria-label','Görsel önizlemesi');
 modal.innerHTML='<div class="vtools"><button data-act="out" aria-label="Uzaklaştır">−</button><button data-act="fit" title="Ekrana sığdır">100%</button><button data-act="in" aria-label="Yakınlaştır">+</button><button data-act="close" aria-label="Kapat">✕</button></div><div class="viewport"><img referrerpolicy="no-referrer" alt="Görsel"></div><div class="vtools"><button data-act="send">OBS’ye ver</button><button data-act="stop">Yayından kaldır</button></div><div class="vstatus" role="status"></div>';
 document.body.append(modal);
 const get=key=>modal.querySelector('[data-act="'+key+'"]');
 const image=modal.querySelector('img'),box=modal.querySelector('.viewport'),status=modal.querySelector('.vstatus');
 const stop=document.getElementById('stopProjection');
 let selection,zoom=1,live=null;
 function scale(next,x=box.clientWidth/2,y=box.clientHeight/2){
   const z=Math.max(1,Math.min(6,next)),ratio=z/zoom;
   const left=(box.scrollLeft+x)*ratio-x,top=(box.scrollTop+y)*ratio-y;
   zoom=z;
   image.style.width=image.style.height=Math.round(zoom*100)+'%';
   get('fit').textContent=Math.round(100*zoom)+'%';
   box.scrollLeft=left;box.scrollTop=top;
 }
 function state(value){
   live=value;stop.hidden=!live;
   get('stop').disabled=!live;
   status.textContent=live?(live.media===selection?.media?'Bu görsel OBS’ye gönderildi.':'OBS’de başka bir görsel seçili.'):'Önizleme · Yakınlaştırma sadece bu pencereye uygulanır.';
 }
 async function send(action){
   try{
     const body={action};
     if(action==='project')Object.assign(body,{key:selection.key,id:selection.id,platform:selection.platform,media:selection.media});
     const res=await fetch('/desk',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
     if(!res.ok)throw Error();
   }catch{status.textContent='Görsel artık mevcut değil veya bağlantı kesildi.';if(!modal.open)stop.textContent='Bağlantıyı kontrol et ve tekrar kaldır';}
 }
 get('send').onclick=()=>send('project');
 get('stop').onclick=stop.onclick=()=>send('stop');
 get('fit').onclick=()=>scale(1);
 get('out').onclick=()=>scale(zoom-.25);
 get('in').onclick=()=>scale(zoom+.25);
 get('close').onclick=()=>modal.close();
 modal.onclose=()=>{image.removeAttribute('src');selection=null;};
 image.onerror=()=>{if(modal.open){get('send').disabled=true;status.textContent='Görsel yüklenemedi.';}};
 image.onload=()=>{get('send').disabled=false;};
 box.onwheel=e=>{
   e.preventDefault();
   const r=box.getBoundingClientRect();
   scale(zoom+(e.deltaY<0?.25:-.25),e.clientX-r.left,e.clientY-r.top);
 };
 image.draggable=false;
 let drag=null;
 box.onpointerdown=e=>{if(zoom>1){box.setPointerCapture(e.pointerId);drag=[e.clientX+box.scrollLeft,e.clientY+box.scrollTop];}};
 box.onpointermove=e=>{if(drag){box.scrollLeft=drag[0]-e.clientX;box.scrollTop=drag[1]-e.clientY;}};
 box.onlostpointercapture=()=>{drag=null;};
 window.viewer={
  open(row){
   if(!row?.media)return;
   selection=row;get('send').disabled=true;
   image.src=row.media;modal.showModal();scale(1);state(live);
  },
  event(m){
   if(m.type==='init'||m.type==='snapshot')state(m.projection);
   if(m.type==='projection')state(m.value);
   if(m.type==='clear'||m.type==='reset'||m.type==='snapshot')modal.close();
   if(m.type==='clear')state(null);
   if(selection&&((m.type==='delete'&&selection.id===m.id&&selection.platform===m.platform)||
      (m.type==='remove'&&m.keys.includes(selection.key))))modal.close();
  }
 };
})();
