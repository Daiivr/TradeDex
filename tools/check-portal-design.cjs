const { chromium } = require(process.env.PLAYWRIGHT_MODULE || 'playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const output = path.resolve(__dirname, '../previews');
const modes = ['SV','SWSH','BDSP','LA','LGPE','PLZA'];
const species = ['Sprigatito','Scorbunny','Piplup','Rowlet','Eevee','Chikorita'];
const host = 'http://127.0.0.1:4173';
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
 async function tab(name){
  await $('#workbench-tab-'+name).click();
  assert(await $('#workbench-'+name).isVisible());
  await fits(name);
 }
 await visit();
 if(launcher)await shot();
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
 for(const width of [320,390,768,1024,1440]){
  await page.setViewportSize({width,height:900});
  if(launcher && await $('#menu-back').isVisible())await $('#menu-back').click();
  await fits('Spanish');
  if(launcher)await choose('specific');
  await fits('Spanish editor');
  if(width===390)await checkMenus();
 }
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
