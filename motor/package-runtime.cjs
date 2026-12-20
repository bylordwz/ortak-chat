'use strict';
// Copy only the production install, keeping license and attribution files.
const fs = require('node:fs');
const path = require('node:path');
const [source, destination] = process.argv.slice(2);
const packages = require('./package-lock.json').packages;
const additions = {
  'agent-base@6.0.2': ['agent-base-6.0.2.txt'],
  'https-proxy-agent@5.0.1': ['https-proxy-agent-5.0.1.txt'],
  'tiktok-live-api-sdk@0.4.0-beta1': ['tiktok-live-api-sdk-0.4.0-beta1.txt'],
  '@bufbuild/protobuf@2.17.0': ['bufbuild-protobuf-2.17.0.txt','protobuf-BSD.txt']
};
const notice = /^(license|licence|notice|copying|copyright)/i;
const modules = 'node_modules';
fs.cpSync(path.join(source,modules),path.join(destination,modules),{
  recursive:true,
  filter(file) {
    const name=path.basename(file);
    if(notice.test(name))return true;
    return !/^(\.|tsconfig\.|eslint\.config\.)|\.(map|md|lock|cts|tsx?|pdb|log)$/i.test(name)
      && !['tests','test','__tests__','examples'].includes(name);
  }
});
const list = [
  'ORTAK CHAT • ÜÇÜNCÜ TARAF BİLEŞENLERİ',
  '',
  'Dosya yolları Windows paketindeki motor klasörüne göredir.',
  'Node.js   lisanslar/Node.txt',
  'Microsoft.Web.WebView2   lisanslar/WebView2.txt, lisanslar/WebView2-Notice.txt',
  '',
  'Sürüm ve lisans adları npm paket bilgilerinden alınır.',
  'TikTok bağlayıcısı ve protokol paketinin tam lisanslarındaki ek izin ve',
  'koşulları da inceleyin. Bağımlılıkların asıl metinleri aşağıda listelenmiştir.',
  '',
];
for (const [dir,meta] of Object.entries(packages)) {
  if(!dir||meta.dev)continue;
  if(meta.optional&&!fs.existsSync(path.join(destination,dir)))continue;
  const id = dir.split('node_modules/').at(-1)+'@'+meta.version;
  const found = fs.readdirSync(path.join(destination,dir)).filter(f=>notice.test(f)).map(f=>dir+'/'+f);
  const paths = [...found,...(additions[id]||[]).map(f=>'lisanslar/'+f)];
  if(!paths.length)throw Error('Lisans eksik: '+id);
  for(const file of paths) {
    const stat=fs.statSync(path.join(destination,file));
    if(!stat.isFile()||!stat.size)throw Error('Lisans okunamadı: '+file);
  }
  list.push(id+'  |  '+meta.license,...paths.map(f=>'  '+f),'');
}
list.push('EK METİNLERİN KAYNAKLARI',
 'agent-base 6.0.2 ve https-proxy-agent 5.0.1 için npm paketlerindeki README dosyaları',
 'https://github.com/EulerStream/TikTok-Api-Sdk/blob/master/sdk/typescript/live/LICENSE',
 'https://github.com/bufbuild/protobuf-es/blob/v2.17.0/LICENSE',
 'https://github.com/protocolbuffers/protobuf/blob/main/LICENSE','');
fs.writeFileSync(path.join(destination,'lisanslar','BILESENLER.txt'),list.join('\n'));

