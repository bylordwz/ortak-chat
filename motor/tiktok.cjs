'use strict';
const {TikTokLiveConnection} = require('tiktok-live-connector');
function init(push,report) {
  const rooms=new Map();
  function connect(name,room) {
    if(rooms.get(name)!==room)return;
    report(name,'waiting');
    const retry=()=>{
      if(rooms.get(name)!==room || room.timer) return;
      const prev=room.conn;
      room.conn=null;
      report(name,'offline');
      room.timer=setTimeout(()=>{ room.timer=null;connect(name,room); },room.backoff);
      room.backoff=Math.min(120000,room.backoff*2);
      try {prev?.disconnect()?.catch?.(()=>{});}catch{}
    };
    try {
      const conn=room.conn=new TikTokLiveConnection(name,{processInitialData:false,enableExtendedGiftInfo:false});
      const active=()=>rooms.get(name)===room&&room.conn===conn;
      function publish(data,kind,txt) {
        if(!active())return;
        const u=data?.user || data || {};
        const badgeList=Array.isArray(u.badgeList)?u.badgeList:[];
        const level=Math.max(0,...badgeList.filter(b=>[8,10].includes(Number(b?.badgeSceneType))).map(b=>Number(b?.privilegeLogExtra?.level || b?.level)||0));
        const image=u.avatarThumb||u.avatarMedium;
        const avatar=image?.url?.[0]||image?.urlList?.[0]||data.profilePictureUrl||'';
        const id=String(data.common?.msgId||data.msgId||'');
        push({platform:'tiktok',kind,id:id?name+'-'+id:'',text:txt,
          user:u.nickname||u.uniqueId||data.nickname||'İzleyici',avatar,
          level:level || Number(data.gifterLevel)||0,mod:!!(u.userAttr?.isAdmin||data.isModerator)});
      }
      conn.on('chat',d=>publish(d,'chat',d.comment));
      conn.on('gift',d=>{
        if(Number(d.giftDetails?.giftType??d.giftType)===1 && !d.repeatEnd)return;
        publish(d,'gift','🎁 '+(d.giftDetails?.giftName||d.giftName||'Hediye')+' ×'+(Number(d.repeatCount)||1));
      });
      conn.on('error',()=>{});
      for(const ev of ['streamEnd','disconnected'])conn.on(ev,()=>{if(active())retry();});
      conn.connect().then(()=>{
        if(!active()){try{conn.disconnect()?.catch?.(()=>{});}catch{}return;}
        room.backoff=15000;report(name,'live');
      }).catch(()=>{if(active())retry();});
    } catch {retry();}
  }
  return {sync(accounts) {
    for(const [name,room] of rooms) if(!accounts.includes(name)){
      rooms.delete(name);clearTimeout(room.timer);
      try {room.conn?.disconnect()?.catch?.(()=>{});}catch{}
    }
    for(const name of accounts) if(!rooms.has(name)){
      const room={conn:null,timer:null,backoff:15000};rooms.set(name,room);connect(name,room);
    }
  }};
}
module.exports={init};
