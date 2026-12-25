// Local visual preview only. Uses fixtures; never connects to a bot or Discord.
// Run: node tools/preview-portal.cjs; open http://127.0.0.1:4173
const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '..');
const resources = path.join(root, 'SysBot.Pokemon.WinForms/Resources');
const decode = s => s.replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&quot;/g,'"').replace(/&apos;/g,"'").replace(/&amp;/g,'&');
function strings(lang) {
 const text = fs.readFileSync(path.join(root, `SysBot.Pokemon/Localization/Resources/TradePortal${lang === 'es' ? '.es' : ''}.resx`),'utf8');
 return Object.fromEntries([...text.matchAll(/<data name="([^"]+)"[^>]*>\s*<value>([\s\S]*?)<\/value>/g)].map(m=>[m[1],decode(m[2])]));
}
const en = strings('en'), es = strings('es');
const modes = ['SV','SWSH','BDSP','LA','LGPE','PLZA'];
const names = ['Paldea','Galar','Sinnoh','Hisui','Kanto','Lumiose'];
const speciesNames = ['Sprigatito','Scorbunny','Piplup','Rowlet','Eevee','Chikorita'];
const speciesIds = [906,813,393,722,133,152];
const types = [11,9,10,11,0,11];
const typeNames = ['Normal','Fighting','Flying','Poison','Ground','Rock','Bug','Ghost','Steel','Fire','Water','Grass','Electric','Psychic','Ice','Dragon','Dark','Fairy'];
function catalog(mode) {
 const i = modes.indexOf(mode);
 const pick = (value) => ({label:value,value});
 return {pokemon:[{label:speciesNames[i],value:speciesNames[i],species:speciesIds[i],genders:[0,1],types:[types[i]],baseStats:[45,60,45,50,45,65],abilities:['Overgrow','Blaze','Torrent','Run Away'],sprites:[{gender:0,normal:'/preview-pokemon/'+speciesIds[i]+'.png',shiny:'/preview-pokemon/'+speciesIds[i]+'.png'}]}],
 natures:['Adamant','Timid','Modest','Jolly'].map(pick),abilities:mode==='LGPE'||mode==='LA'?[]:['Overgrow','Blaze','Torrent','Run Away'].map(pick),items:mode==='LGPE'||mode==='LA'?[]:['Leftovers','Life Orb','Focus Sash'].map(pick),moves:['Tackle','Growl','Protect','Swift'].map(pick),types:typeNames.map((label,type)=>({label,value:label,type})),balls:[{label:'Poké Ball',value:'Poke Ball',id:4}]};
}
const server=http.createServer((req,res)=>{
 const url=new URL(req.url,'http://localhost');
 const referer=new URL(req.headers.referer || 'http://localhost');
 const requested=url.searchParams.get('mode')||referer.searchParams.get('mode')||'SV';
 const mode=modes.includes(requested)?requested:'SV';
 const guest=referer.searchParams.has('guest'), language=referer.searchParams.get('lang')==='es'?'Spanish':'English';
 const send=(body,type='application/json',status=200)=>{res.writeHead(status,{'Content-Type':type,'Cache-Control':'no-store'});res.end(type==='application/json'?JSON.stringify(body):body);};
 if(url.pathname.startsWith('/api/')){
  const status={success:true,queueOpen:true,ready:true,gameMode:mode,activeTrade:null,tradeTypes:['specific','mystery','mysteryEgg','clone','fixOt','batch'].map(id=>({id,available:true}))};
  const routes={
   '/api/bot/localization':{language},'/api/trade/status':status,'/api/trade/queue':status,
   '/api/trade/auth/me':{authenticated:!guest,user:{username:'Alex'}},'/api/trade/auth/config':{discordConfigured:true},
   '/api/trade/profile':{success:true,tradeCode:'24081337',tradeCount:28,ot:'Alex',tid:240813,sid:1337,lastTrade:'Eevee',username:'Alex'},
   '/api/trade/catalog':{success:true,gameMode:mode,catalog:catalog(mode)},'/api/trade/files':{success:true,files:[]},
   '/api/trade/activity':{success:true,activity:[]},'/api/trade/history':{success:true,entries:[]}
  };
  return send(routes[url.pathname]||{success:false,error:'This is a design preview. No trades are sent.'});
 }
 if(url.pathname==='/')url.pathname='/previews/index.html';
 let file;
 if(['/trade','/trade/','/trade/history'].includes(url.pathname))file=path.join(resources,'TradePortal.html');
 else if(url.pathname.startsWith('/portal-scenes/'))file=path.join(resources,'PortalScenes',path.basename(url.pathname));
 else if(url.pathname.startsWith('/previews/'))file=path.join(root,'previews',path.basename(url.pathname));
 else if(url.pathname.startsWith('/preview-pokemon/'))file=path.join(root,'previews/fixtures',path.basename(url.pathname));
 else file=path.join(resources,path.basename(url.pathname));
 if(!fs.existsSync(file))return send('Not found','text/plain',404);
 if(file.endsWith('TradePortal.js'))return send(fs.readFileSync(file,'utf8').replace("open ? '/trade/history' : '/trade'","(open ? '/trade/history' : '/trade') + window.location.search").replace('/*__TRADE_PORTAL_EN__*/ {}',JSON.stringify(en)).replace('/*__TRADE_PORTAL_ES__*/ {}',JSON.stringify(es)),'text/javascript');
 const mime={'.html':'text/html','.css':'text/css','.js':'text/javascript','.png':'image/png','.jpg':'image/jpeg','.svg':'image/svg+xml','.woff2':'font/woff2'};
 send(fs.readFileSync(file),mime[path.extname(file)]||'application/octet-stream');
});
const port = Number(process.env.PORTAL_PREVIEW_PORT || 4173);
server.listen(port,'127.0.0.1',()=>console.log('TradeDex design preview: http://127.0.0.1:'+port+' (fixture data only)'));
