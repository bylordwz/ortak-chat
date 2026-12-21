'use strict';
// Receive only the fields exposed by the renderer. Do not return raw settings.
function create({defaults,panelDefaults,options,range,panelRange,get,update}){
 const schema={obs:{},panel:{}};
 const flags=['avatar','badges','gifts','media','motion'];
 function describe(target,base,limits,extra){
  for(const [k,[min,max]] of Object.entries(limits)){
   target[k]={type:'integer',minimum:min,maximum:max,default:base[k]};
   if(k==='avatarSize'||k==='nameSize'){
    const first=k==='avatarSize'?16:10;
    target[k]={type:'integer',anyOf:[{const:0},{minimum:first,maximum:max}],default:0};
   }
  }
  for(const k of ['theme','font','source','entrance','exit'])target[k]={type:'string',enum:options[k],default:base[k]};
  for(const k of [...flags,...extra])target[k]={type:'boolean',default:base[k]};
 }
 describe(schema.obs,defaults,range,['firstMsgHighlight','hideCommands']);
 describe(schema.panel,panelDefaults,panelRange,['bold','timestamps']);
 function snapshot(){
  const current=get();
  const fields=(keys,data)=>Object.fromEntries(Object.keys(keys).map(k=>[k,data[k]]));
  return {obs:fields(schema.obs,current),panel:fields(schema.panel,current.panel)};
 }
 const object=x=>x&&typeof x==='object'&&!Array.isArray(x);
 function changes(patch,current){
  if(!object(patch)||!Object.keys(patch).length)throw Error('Boş ayar isteği.');
  const diff=[];
  for(const [section,fields] of Object.entries(patch)){
   if(!Object.hasOwn(schema,section)||!object(fields)||!Object.keys(fields).length)throw Error('obs veya panel alanı bekleniyor.');
   for(const [key,value] of Object.entries(fields)){
    if(!Object.hasOwn(schema[section],key))throw Error('Desteklenmeyen ayar: '+section+'.'+key);
    const rule=schema[section][key];
    const valid=rule.enum?rule.enum.includes(value):rule.type==='boolean'?typeof value==='boolean':
     Number.isInteger(value)&&(rule.anyOf?value===0||(value>=rule.anyOf[1].minimum&&value<=rule.anyOf[1].maximum):
      value>=rule.minimum&&value<=rule.maximum);
    if(!valid)throw Error('Geçersiz değer: '+section+'.'+key);
    const before=current[section][key];
    if(before!==value)diff.push({section,key,before,after:value});
   }
  }
  return diff;
 }
 let previous;
 return function handle(body){
  const current=snapshot();
  const {action,patch}=body||{};
  if(action==='schema')return {schema};
  if(action==='show')return {settings:current};
  if(action==='undo'){
   if(!previous)throw Error('Bu oturumda geri alınacak değişiklik bulunmuyor.');
   const restore={};
   for(const {section,key,before,after} of previous){
    if(current[section][key]!==after)throw Error('Ayar daha sonra değişti. Önce show ile kontrol et.');
    (restore[section]??={})[key]=before;
   }
   const diff=changes(restore,current);
   update({...restore.obs,panel:restore.panel});
   previous=null;
   return {changes:diff,settings:snapshot()};
  }
  if(action!=='apply'&&action!=='preview')throw Error('Geçersiz işlem.');
  const diff=changes(patch,current);
  if(action==='apply'&&diff.length){
   update({...patch.obs,panel:patch.panel});
   previous=diff;
  }
  return {changes:diff,...(action==='apply'?{settings:snapshot()}:{})};
 };
}
module.exports={create};
