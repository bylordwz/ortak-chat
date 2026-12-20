'use strict';
// Separate, read-only channel. No file access, commands or account settings.
const os=require('node:os'),net=require('node:net'),crypto=require('node:crypto');
const alphabet='0123456789ABCDEFGHJKMNPQRSTVWXYZ';
function lan(a){
 const ip=typeof a==='string'?a.replace(/^::ffff:/i,''):'';
 const [x,y]=ip.split('.').map(Number);
 return net.isIPv4(ip)&&(x===10||(x===192&&y===168)||(x===172&&y>=16&&y<=31));
}
function adapters(){
 return Object.entries(os.networkInterfaces()).flatMap(([name,ips])=>ips.filter(i=>!i.internal&&lan(i.address)).map(i=>({name,address:i.address})))
   .sort((a,b)=>Number(/virtual|vmware|vpn|vEthernet|Radmin/i.test(a.name))-Number(/virtual|vmware|vpn|vEthernet|Radmin/i.test(b.name)));
}
function encode(bytes){
 let bits=0,n=0,s='';
 for(const b of bytes){
  n=(n<<8)|b;bits+=8;
  while(bits>=5){bits-=5;s+=alphabet[(n>>>bits)&31];}
 }
 return s.match(/.{4}/g).join('-');
}
function create(notify,snapshot){
 let server=null,secret=null,heartbeat,expiry;
 const sockets=new Set(),stream=new Map();
 function publish(event){
  if(!stream.size||!['rows','gift-update','highlight','reset','clear','style','ping'].includes(event.type))return;
  for(const write of stream.values())write(event);
 }
 function stop(){
  clearTimeout(expiry);clearInterval(heartbeat);
  if(server)server.close();
  server=null;
  for(const client of sockets)client.destroy();
  sockets.clear();stream.clear();
  if(secret)secret.fill(0);
  secret=null;
 }
 function admit(socket){
  if(!secret||!lan(socket.remoteAddress)||sockets.size>=8){socket.destroy();return;}
  sockets.add(socket);
  const session=secret, nonce=crypto.randomBytes(32);
  socket.on('error',()=>socket.destroy());
  socket.on('close',()=>{
   sockets.delete(socket);
   if(stream.delete(socket)&&session===secret)notify({type:'mobile',status:'waiting'});
  });
  socket.setTimeout(5000,()=>socket.destroy());
  socket.write(nonce);
  let bytes=Buffer.alloc(0),index=0;
  socket.on('data',buf=>{
   if(session!==secret||bytes.length+buf.length>32)return socket.destroy();
   bytes=Buffer.concat([bytes,buf]);
   if(bytes.length<32)return;
   const mac=crypto.createHmac('sha256',secret).update('client').update(nonce).digest();
   if(!crypto.timingSafeEqual(mac,bytes))return socket.destroy();
   for(const c of stream.keys())c.destroy();
   stream.clear();
   const key=crypto.createHmac('sha256',secret).update('chat').update(nonce).digest();
   socket.setTimeout(0);
   const write=event=>{
    if(socket.destroyed||socket.writableLength>512*1024||index>=0xffffffff){socket.destroy();return;}
    const iv=Buffer.alloc(12);iv.writeUInt32BE(index++,8);
    const cipher=crypto.createCipheriv('aes-256-gcm',key,iv);
    const json=JSON.stringify(event,(k,v)=>(k==='avatar'||k==='media')&&typeof v==='string'?'':(k==='emotes'&&Array.isArray(v)?[]:v));
    const frame=Buffer.concat([cipher.update(json,'utf8'),cipher.final(),cipher.getAuthTag()]);
    const header=Buffer.alloc(4);header.writeUInt32BE(frame.length);
    socket.write(Buffer.concat([header,frame]));
   };
   stream.set(socket,write);
   write({type:'init',...snapshot()});
   notify({type:'mobile',status:'connected'});
  });
 }
 function start(index=0){
  stop();
  const selected=adapters()[index];
  if(!selected)return notify({type:'mobile',status:'unavailable'});
  secret=crypto.randomBytes(16);
  const current=server=net.createServer(admit);
  current.on('error',()=>{if(server===current){stop();notify({type:'mobile',status:'failed'});}});
  current.listen({host:selected.address,port:4851,exclusive:true},()=>{
   if(server!==current)return;
   const code=encode(Buffer.concat([Buffer.from(selected.address.split('.').map(Number)),secret]));
   notify({type:'mobile',status:'ready',code});
   heartbeat=setInterval(()=>publish({type:'ping'}),15000);
   expiry=setTimeout(()=>{stop();notify({type:'mobile',status:'expired'});},12*3600000);
  });
 }
 return {start,stop,publish,adapters:()=>adapters().map(i=>i.name)};
}
module.exports={create};
