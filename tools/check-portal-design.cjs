const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const output = process.env.PORTAL_SCREENSHOTS || path.resolve(__dirname, '../previews');
const modes = ['SV','SWSH','BDSP','LA','LGPE','PLZA'];
const species = ['Sprigatito','Scorbunny','Piplup','Rowlet','Eevee','Chikorita'];
const host = 'http://127.0.0.1:' + Number(process.env.PORTAL_PREVIEW_PORT || 4173);
const errors = [];
async function check(browser,mode,i) {
 const page = await browser.newPage({reducedMotion:'reduce',viewport:{width:1440,height:900}});
 const $ = selector => page.locator(selector);
 const id = mode.toLowerCase();
 const launcher = ['SWSH','LGPE','BDSP'].includes(mode);
 page.setDefaultTimeout(6500);
 page.on('pageerror',e=>errors.push(mode+' '+e.message));
 async function visit(extra='') {
  await page.goto(host+'/trade?mode='+mode+extra);
  await $(extra.includes('guest')?'#login-panel':'#trade-panel').waitFor();
  if (!extra.includes('guest')) await page.waitForFunction(()=>document.querySelector('#profile-code').textContent.includes('2408') && document.querySelector('#builder-status').hidden);
  await page.evaluate(()=>document.fonts.ready);
  assert.equal(await $('html').getAttribute('data-region'),id);
 }
 async function fits(screen){
  // Wait for media queries, variable fonts and layout to settle after viewport or panel changes.
  await page.evaluate(async()=>{await document.fonts.ready; await new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(done))))});
  const result = await page.evaluate(()=>({size:innerWidth,actual:document.documentElement.scrollWidth}));
  if(result.actual>result.size+1)errors.push(mode+' '+screen+' '+result.size+'px to '+result.actual);
 }
 async function shot(suffix=''){
  await page.mouse.move(2,2);
  await page.evaluate(async()=>{document.activeElement.blur();scrollTo(0,0);await Promise.all([...document.images].filter(el=>el.src).map(el=>el.decode().catch(()=>{})));});
  await page.screenshot({path:path.join(output,id+suffix+'.png'),fullPage:true,animations:'disabled'});
 }
 async function choose(kind){
  if(mode==='LA') {
   const option = await $('#trade-type').evaluate((el,id)=>Array.from(el.options).findIndex(o=>o.value===id),kind);
   await $('#trade-type-picker').click();
   await $('#choice-list [data-index="'+option+'"]').click();
  }
  else {
   if(launcher && await $('#menu-back').isVisible())await $('#menu-back').click();
   await $('[data-trade-kind="'+kind+'"]').click();
  }
  assert.equal(await $('#trade-type').inputValue(),kind);
  assert.equal(await $('#trade-panel').getAttribute('data-screen'),'edit');
 }
 async function fill(){
  await $('#builder-pokemon').fill(species[i]);
  await $('#builder-level').fill('50');
  await page.waitForFunction(()=>{const img=document.querySelector('#builder-image');return !img.hidden && img.complete && img.naturalWidth>0});
 }
 async function checkMenus(){
  const popup = $('#choice-list');
  const move = $('#builder-move-3');
  await tab('moves');
  await move.click();
  assert(await popup.isVisible());
  assert.equal(await popup.locator('[role=option]').count(),4);
  const rect=await popup.boundingBox();
  const viewport=page.viewportSize();
  assert(rect.x>=0 && rect.x+rect.width<=viewport.width && rect.y>=0 && rect.y+rect.height<=viewport.height);
  await move.press('ArrowDown');
  await move.press('ArrowDown');
  await move.press('Enter');
  assert.equal(await move.inputValue(),'Protect');
  assert(!await popup.isVisible());
  await move.fill('gro');
  assert.equal(await popup.locator('[role=option]').count(),1);
  await popup.locator('[role=option]').click();
  assert.equal(await move.inputValue(),'Growl');
  await move.click();
  await move.press('Escape');
  assert(!await popup.isVisible());
  assert(await move.isVisible());
  await move.click();
  await popup.locator('[data-index="0"]').click();
  assert.equal(await move.inputValue(),'');
  await tab('game');
  const ball=$('#builder-ball-picker');
  await ball.click();
  await popup.locator('[data-index="1"]').click();
  assert.equal(await $('#builder-ball').inputValue(),'Poke Ball');
  await ball.click();
  await ball.press('Home');
  await ball.press('Enter');
  assert.equal(await $('#builder-ball').inputValue(),'');
  await tab('details');
 }
 async function checkOptions(){
  for (const selector of ['#builder-shiny','#ignore-autoot']){
   const box = $(selector);
   assert.equal(await box.isChecked(),false);
   await box.locator('..').click();
   assert.equal(await box.isChecked(),true);
   await box.press('Space');
   assert.equal(await box.isChecked(),false);
   assert(await box.evaluate(el=>el.matches(':focus-visible') && getComputedStyle(el).outlineStyle!=='none'));
   await box.blur();
  }
 }
 async function checkTraining(capture){
  const slider=$('#iv-slider-hp');
  const hp=$('#builder-iv-hp');
  await $('#builder-clear-stats').click();
  assert.equal(await hp.inputValue(),'');
  assert.equal(await slider.getAttribute('aria-valuetext'),'Auto');
  await slider.press('Home');
  assert.equal(await hp.inputValue(),'0');
  await slider.press('End');
  assert.equal(await hp.inputValue(),'31');
  await slider.press('ArrowLeft');
  assert.equal(await hp.inputValue(),'30');
  await hp.fill('14');
  assert.equal(await slider.inputValue(),'14');
  await hp.locator('..').locator('.step-up').click();
  assert.equal(await slider.inputValue(),'15');
  await hp.locator('..').locator('.step-down').click();
  assert.equal(await hp.inputValue(),'14');
  const base=await $('#builder-base-hp').textContent();
  await slider.scrollIntoViewIfNeeded();
  const rect=await slider.boundingBox();
  const y=rect.y+rect.height/2;
  await page.mouse.move(rect.x+rect.width*.45,y);
  await page.mouse.down();
  await page.mouse.move(rect.x+rect.width*.76,y,{steps:5});
  const dragged=Number(await hp.inputValue());
  assert(dragged>=22 && dragged<=27,mode+' drag '+dragged);
  await page.mouse.move(rect.x+1,y,{steps:5});
  await page.mouse.up();
  assert.equal(await hp.inputValue(),'0');
  assert.equal(await $('#builder-base-hp').textContent(),base);
  await $('#builder-max-ivs').click();
  assert.deepEqual(await $('.iv-slider').evaluateAll(list=>list.map(e=>e.value)),Array(6).fill('31'));
  await hp.locator('..').locator('.step-up').click();
  assert.equal(await hp.inputValue(),'31');
  const secondary=$(['LA','LGPE'].includes(mode)?'#builder-special-hp':'#builder-ev-hp');
  const max=mode==='LA'?10:mode==='LGPE'?200:252;
  await secondary.fill(String(max-1));
  await secondary.locator('..').locator('.step-up').click({clickCount:2});
  assert.equal(await secondary.inputValue(),String(max));
  if(capture){
   for (const [stat,n] of Object.entries({hp:24,atk:31,def:9,spa:17,spd:0,spe:29})) await $('#builder-iv-'+stat).fill(String(n));
   await shot('-training');
  }
  await $('#builder-clear-stats').click();
  assert.deepEqual(await $('.iv-slider').evaluateAll(list=>list.map(e=>e.getAttribute('aria-valuetext'))),Array(6).fill('Auto'));
 }
 async function checkMotion(){
  await page.emulateMedia({reducedMotion:'no-preference'});
  await tab('training');
  await page.evaluate(()=>document.getAnimations().filter(a=>Number.isFinite(a.effect.getComputedTiming().endTime)).forEach(a=>a.finish()));
  const frames=await page.evaluate(()=>{
   const editor=document.querySelector('#workbench');
   const select=name=>document.querySelector('#workbench-tab-'+name).click();
   const hit=selector=>{
    const element=document.querySelector(selector);
    const r=element.getBoundingClientRect();
    return element.contains(document.elementFromPoint(r.left+2,r.bottom-5));
   };
   select('details');
   editor.scrollIntoView({block:'center',behavior:'instant'});
   const sampled=[65,155].map(ms=>{
    for(const animation of editor.getAnimations({subtree:true})){
     animation.pause();
     animation.currentTime=ms;
    }
    return {resizing:editor.getAnimations().some(a=>a.effect.getKeyframes().some(f=>f.height)),
     overflow:getComputedStyle(editor).overflowX,header:hit('.edit-heading'),tab:hit('#workbench-tab-details')};
   });
   for(const animation of editor.getAnimations({subtree:true}))animation.play();
   for(const name of ['moves','training','game','details'])select(name);
   return sampled;
  });
  for(const frame of frames){
   assert.equal(frame.overflow,'visible',mode+' clips the sides of the editor');
   if(mode==='SWSH')assert(frame.resizing && frame.header && frame.tab,'Galar corners cut off mid-switch '+JSON.stringify(frame));
  }
  await page.waitForFunction(()=>!document.querySelector('#workbench').getAnimations().length);
  assert(await $('#workbench-details').isVisible());
  await page.emulateMedia({reducedMotion:'reduce'});
 }
 async function checkLabels(width){
  const broken=await $('.workbench-tabs button').evaluateAll(buttons=>buttons.filter(b=>{
   const range=document.createRange();
   range.selectNodeContents(b.querySelector('span'));
   return b.scrollWidth>b.clientWidth+1 || range.getClientRects().length>1;
  }).map(b=>b.innerText));
  assert.deepEqual(broken,[],mode+' clipped Spanish tabs at '+width+'px: '+broken);
 }
 async function checkPreview(){
  await fill();
  await page.route('**/api/trade/preview',route=>route.fulfill({json:{
   success:true,previewToken:'fixture',tradeType:'specific',pokemon:species[i],level:50,
   nature:'Adamant',moves:['Growl','Tackle','Swift','Protect']
  }}));
  await $('#preview-button').click();
  await $('#preview-card').waitFor();
  assert.equal(await $('#preview-name').textContent(),species[i]);
  assert(await $('#submit-button').isEnabled());
  for(const width of [1440,768,390,320]){
   await page.setViewportSize({width,height:844});
   await fits('verified preview');
  }
  await $('#builder-level').fill('51');
  assert(await $('#preview-card').isHidden());
  assert(await $('#submit-button').isDisabled());
 }
 async function checkSessionPages(){
  await page.route('**/api/trade/history',route=>route.fulfill({json:{success:true,entries:[
   {gameMode:mode,tradeType:'specific',sentPokemon:species[i],receivedPokemon:'Ditto',completedAt:'2026-01-02T12:00:00Z',fileId:'example',fileName:'Ditto.pkm'}
  ]}}));
  await page.goto(host+'/trade/history?mode='+mode+'&lang=es');
  await $('.history-card').waitFor();
  await fits('history');
  await $('#history-search').fill('no matches');
  assert.equal(await $('.history-card').count(),0);
  await $('#history-search').fill('ditto');
  assert.equal(await $('.history-card').count(),1);
  assert.equal(await $('.history-download').getAttribute('href'),'/api/trade/files/example');
  await $('#back-to-trade').click();
  for(const [button,popup] of [['download-button','download-popover'],['guide-button','guide-popover'],['profile-trainer','trainer-popover']]){
   await $('#'+button).click();
   await $('#'+popup).waitFor();
   const bounds=await $('#'+popup).boundingBox();
   assert(bounds.x>=0 && bounds.x+bounds.width<=321,mode+' '+popup+' clipped on mobile');
   await page.keyboard.press('Escape');
   assert(!await $('#'+popup).isVisible());
  }
  await page.setViewportSize({width:667,height:320});
  await $('#profile-code').click();
  await fits('landscape profile');
  const box=await $('#code-editor').boundingBox();
  assert(box.y>=0 && box.y+box.height<=321,'code editor clipped '+JSON.stringify(box));
  await page.keyboard.press('Escape');
  let state='searching';
  await page.route('**/api/trade/queue',async route=>{
   const response=await route.fetch();
   const data=await response.json();
   data.activeTrade={state,pokemon:species[i],code:'24081337',position:1,total:2,
    pictocodes:mode==='LGPE'?['Charmander','Bulbasaur','Jigglypuff']:[]};
   await route.fulfill({response,json:data});
  });
  await page.route('**/api/trade/cancel',route=>{
   state='cancelled';
   return route.fulfill({json:{success:true}});
  });
  await page.setViewportSize({width:320,height:844});
  await page.goto(host+'/trade?mode='+mode+'&lang=es');
  await $('#trade-terminal').waitFor();
  await fits('active trade');
  const initial=await $('#trade-terminal').boundingBox();
  assert.equal(await $('#terminal-pokemon').textContent(),species[i]);
  assert.equal(await $('.copy-code:visible').count(),1);
  // Lines type in order. Check the preparation instructions once the next line starts.
  await page.waitForFunction(()=>document.querySelector('[data-line-id="search"] .terminal-text')?.textContent.length>0);
  assert.equal((await $('#terminal-list').innerText()).includes('Poke Portal'),mode==='SV');
  assert.equal((await $('#trade-terminal').boundingBox()).width,initial.width);
  await page.setViewportSize({width:1440,height:900});
  await fits('desktop trade');
  await $('#cancel-button').click();
  await $('#new-trade-button').waitFor();
  assert(!await $('#cancel-button').isVisible());
  await $('#new-trade-button').click();
  await $('#trade-panel').waitFor();
 }
 async function checkLeagueNames() {
  const route = '**/api/trade/profile*';
  const label = $('.league-name [data-trainer-name]');
  async function checkName(expected, width) {
   await page.setViewportSize({width,height:860});
   await fits('league name');
   const layout = await label.evaluate(el => {
    const style = getComputedStyle(el);
    const region = el.nextElementSibling;
    return {value:el.textContent, ink:style.overflowX,
      fits:el.scrollWidth<=el.clientWidth+1 && el.offsetLeft+el.offsetWidth < region.offsetLeft,
      lines:Math.round(el.offsetHeight/parseFloat(style.lineHeight))};
   });
   assert.equal(layout.value,expected);
   assert.equal(layout.ink,'visible','The last italic glyph must be allowed to overhang');
   assert(layout.fits && layout.lines<=2,'League name overflow at '+width+'px '+JSON.stringify(layout));
  }
  await checkName('Alex',1440);
  for(const sample of ['Maximiliano','AlexandriaTheLeagueChampion']) {
   await page.route(route,async handler=>{
    const response=await handler.fetch();
    const body=await response.json();
    await handler.fulfill({response,json:{...body,ot:sample}});
   });
   await visit('&lang=es');
   for(const width of [1440,741,390,320,1024])await checkName(sample,width);
   await page.unroute(route);
  }
  await page.setViewportSize({width:1440,height:900});
  await visit();
 }
 async function tab(name){
  await $('#workbench-tab-'+name).click();
  assert(await $('#workbench-'+name).isVisible());
  await fits(name);
 }
 await visit();
 if(launcher)await shot();
 if(mode==='SWSH')await checkLeagueNames();
 if(mode==='BDSP'){
  await $('.trade-kind').last().click();
  assert(await $('#guide-popover').isVisible());
  await $('#guide-button').click();
  await $('.trade-kind').nth(6).click();
  assert(await $('#history-page').isVisible());
  await $('#back-to-trade').click();
 }
 if(launcher)await choose('specific');
 await fill();
 assert(await $('#submit-button').isDisabled());
 await shot(launcher?'-editor':'');
 await checkOptions();
 await checkMenus();
 await checkMotion();
 await $('#regional-feature-shortcut').click();
 assert(await $('#workbench-game').isVisible());
 await tab('training');
 await checkTraining(true);
 for(const name of ['moves','game','details'])await tab(name);
 if(launcher){
  await page.keyboard.press('Escape');
  assert(await $('.launcher').isVisible());
  await choose('specific');
  assert.equal(await $('#builder-pokemon').inputValue(),species[i]);
 }
 await $('#advanced-tab').click();
 assert(await $('#showdown-set').isVisible());
 await $('#builder-tab').click();
 await $('#profile-code').click();
 assert(await $('#code-editor').isVisible());
 await page.keyboard.press('Escape');
 await $('#history-link').click();
 assert(await $('#history-page').isVisible());
 await $('#station-link').click();
 assert(await $('#trade-panel').isVisible());
 for(const width of [390,320]){
  await page.setViewportSize({width,height:844});
  if(launcher)await $('#menu-back').click();
  await fits('landing');
  if(width===390)await shot('-mobile');
  if(launcher)await choose('specific');
  await fits('editor');
  await checkOptions();
  if(width===390 && launcher)await shot('-editor-mobile');
  await tab('training');
  if(width===320){await checkTraining(false);await checkMenus();}
  for(const name of ['moves','game','details'])await tab(name);
  for(const kind of ['mystery','mysteryEgg','clone','fixOt','batch','specific']){
   await choose(kind);
   await fits(kind);
   assert.equal(await $('#showdown-set').isVisible(),kind==='batch');
  }
 }
 await visit('&lang=es');
 assert.equal(await $('html').getAttribute('lang'),'es');
 for(const width of [320,390,768,820,1024,1152,1440]){
  await page.setViewportSize({width,height:900});
  if(launcher && await $('#menu-back').isVisible())await $('#menu-back').click();
  await fits('Spanish');
  if(launcher)await choose('specific');
  await fits('Spanish editor');
  await checkLabels(width);
  if(width===390)await checkMenus();
 }
 await checkPreview();
 await checkSessionPages();
 await visit('&guest=1');
 assert(await $('#login-button').isVisible());
 assert(!await $('#trade-panel').isVisible());
 await shot('-guest');
 await page.setViewportSize({width:320,height:800});
 await fits('guest');
 await page.close();
 console.log(mode+' checked');
}
(async()=>{
 fs.mkdirSync(output,{recursive:true});
 const browser = await chromium.launch({headless:true,...(process.env.CHROMIUM_PATH ? {executablePath:process.env.CHROMIUM_PATH} : {})});
 try{
  for(let i=0;i<modes.length;i+=2){
   await Promise.all(modes.slice(i,i+2).map((mode,j)=>check(browser,mode,i+j).catch(e=>errors.push(mode+' '+e.stack))));
  }
 }finally{await browser.close();}
 assert.deepEqual(errors,[]);
 console.log('All six menus passed');
})().catch(e=>{console.error(e);process.exitCode=1});
