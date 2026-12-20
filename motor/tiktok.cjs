'use strict';
const {TikTokLiveConnection} = require('tiktok-live-connector');

function collectUrls(src, out) {
  if (!src) return;
  if (typeof src === 'string') {
    const u = src.trim();
    if (/^https:\/\//i.test(u)) out.push(u);
    else if (/^http:\/\//i.test(u)) out.push('https://' + u.slice(7));
    return;
  }
  if (Array.isArray(src)) {
    for (const item of src) collectUrls(item, out);
    return;
  }
  if (typeof src === 'object') {
    collectUrls(src.urlList, out);
    collectUrls(src.url, out);
    collectUrls(src.urls, out);
    collectUrls(src.imageUrl, out);
  }
}

function pickBestUrl(candidates) {
  const urls = [];
  for (const c of candidates) collectUrls(c, urls);
  if (!urls.length) return '';
  return (
    urls.find(u => /100x100/i.test(u) && /\.(jpe?g|png)(?:[?#]|$)/i.test(u)) ||
    urls.find(u => /\.(jpe?g|png)(?:[?#]|$)/i.test(u)) ||
    urls.find(u => /100x100/i.test(u) && /\.webp(?:[?#]|$)/i.test(u)) ||
    urls.find(u => /\.webp(?:[?#]|$)/i.test(u)) ||
    urls.find(u => !/\.(heic|avif)(?:[?#]|$)/i.test(u)) ||
    urls[0]
  );
}

function pickEmoteMedia(data) {
  const list = Array.isArray(data?.emoteList) ? data.emoteList : (Array.isArray(data?.emotes) ? data.emotes : []);
  for (const item of list) {
    const em = item?.emote || item;
    const url = pickBestUrl([em?.image, item?.emoteImageUrl, em?.imageUrl]);
    if (url) {
      const animated = !!(em?.image?.isAnimated) || /\.(gif|webp)(?:[?#]|$)/i.test(url);
      return { media: url, mediaKind: animated ? 'gif' : 'image' };
    }
  }
  return { media: '', mediaKind: '' };
}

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
      room.backoff=Math.min(45000,room.backoff*2);
      try {prev?.disconnect()?.catch?.(()=>{});}catch{}
    };
    try {
      const conn=room.conn=new TikTokLiveConnection(name,{processInitialData:false,enableExtendedGiftInfo:false});
      const active=()=>rooms.get(name)===room&&room.conn===conn;
      function publish(data,kind,txt,suffix='',extra={}) {
        if(!active())return;
        const u=data?.user || data || {};
        const badgeList=Array.isArray(u.badgeList)?u.badgeList:(Array.isArray(data?.userBadges)?data.userBadges:[]);
        let level=0,badgeMod=false;
        for(const b of badgeList){
          const scene=Number(b?.badgeSceneType||b?.sceneType)||0;
          if(scene===1) badgeMod=true;
          if(scene===8||scene===10){
            let l=Number(b?.privilegeLogExtra?.level||b?.level)||0;
            if(!l && b?.combine?.str){const m=String(b.combine.str).match(/\d+/);if(m)l=Number(m[0])||0;}
            if(l>level) level=l;
          }
        }
        level=level||Number(u.payGrade?.level)||Number(u.fansClub?.data?.level)||Number(data?.gifterLevel)||0;
        const avatar=pickBestUrl([
          u.avatarThumb, u.avatarMedium, u.avatarLarge,
          u.profilePicture, u.profilePictureMedium, u.profilePictureLarge,
          data?.profilePictureUrl, data?.userDetails?.profilePictureUrls
        ]);
        const id=String(data.common?.msgId||data.msgId||'');
        push({platform:'tiktok',channel:name,userId:String(u.userId||u.uniqueId||u.id||''),kind,id:id?name+'-'+id+suffix:'',text:txt,
          user:u.nickname||u.uniqueId||u.displayId||data.nickname||'İzleyici',avatar,
          level,mod:!!(u.userAttr?.isAdmin||data.isModerator||badgeMod),...extra});
      }
      conn.on('chat',d=>{
        const em=pickEmoteMedia(d);
        let msgText=String(d.comment||'').trim();
        const at=d?.atUser;
        const atRaw=(at?.uniqueId||at?.displayId||at?.nickname||'').trim();
        if(atRaw){
          const atHandle=atRaw.replace(/^@/,'').replace(/\s+/g,'_');
          if(atHandle && !msgText.toLowerCase().includes('@'+atHandle.toLowerCase())){
            msgText='@'+atHandle+(msgText?' '+msgText:'');
          }
        }
        publish(d,'chat',msgText,'',em);
      });
      conn.on('emote',d=>{
        const em=pickEmoteMedia(d);
        if(em.media) publish(d,'chat','', '-em', em);
      });
      conn.on('gift',d=>{
        const gift=d.giftDetails||d.gift||{};
        const streak=Number(gift.giftType??gift.type??d.giftType)===1||gift.combo===true;
        const count=Number(d.repeatCount)||1;
        const group=String(d.groupId||d.comboId||'');
        publish(d,'gift','🎁 '+(gift.giftName||gift.name||d.giftName||'Hediye'),'-'+count,{
          giftCount:count,giftId:String(gift.giftId||gift.id||d.giftId||''),
          comboTotal:streak?count:0,comboId:group==='0'?'':group,comboEnd:d.repeatEnd===true||Number(d.repeatEnd)===1
        });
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
