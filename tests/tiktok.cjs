'use strict';
// Feed both connector event formats into the adapter without opening a live room.
const {EventEmitter}=require('node:events');
const assert=require('node:assert/strict');
const path=require('node:path');
const api=require.resolve('tiktok-live-connector',{paths:[path.join(__dirname,'../motor')]});
let connection;
class FakeConnection extends EventEmitter {
  constructor(){super();connection=this;}
  async connect(){}
  async disconnect(){}
}
require.cache[api]={exports:{TikTokLiveConnection:FakeConnection}};
const events=[];
const adapter=require('../motor/tiktok.cjs').init(row=>events.push(row),()=>{});
adapter.sync(['demo']);
const base={user:{id:'7',nickname:'Ada'},groupId:'10',giftId:'5'};
for(const [id,repeatCount,repeatEnd] of [['a',1,0],['b',4,0],['c',4,1]]){
  connection.emit('gift',{...base,msgId:id,giftDetails:{giftName:'Gül',giftType:1},repeatCount,repeatEnd});
}
connection.emit('gift',{...base,msgId:'d',gift:{name:'Yıldız',type:1},repeatCount:2,repeatEnd:0});
assert.deepEqual(events.map(r=>r.comboTotal),[1,4,4,2]);
assert.deepEqual(events.map(r=>r.comboEnd),[false,false,true,false]);
assert.equal(events[3].text,'🎁 Yıldız');
assert(events.every(r=>r.userId==='7'&&r.channel==='demo'&&r.comboId==='10'));
adapter.sync([]);
console.log('OK: TikTok live streaks and final packet, both formats.');
