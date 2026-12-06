// Export design frames offscreen, without using a foreground desktop window.
const fs=require('node:fs'), path=require('node:path');
const {pathToFileURL}=require('node:url');
const {spawn}=require('node:child_process');
const root=__dirname, out=path.join(root,'generated');
fs.mkdirSync(out,{recursive:true});
const profile=path.join(root,'offscreen-profile');
const browser=spawn(process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe',[
  '--headless=new','--remote-debugging-pipe','--disable-gpu','--disable-extensions',
  '--disable-background-networking','--no-first-run','--no-default-browser-check',
  '--hide-scrollbars','--allow-file-access-from-files','--user-data-dir='+profile
],{stdio:['ignore','ignore','ignore','pipe','pipe'],windowsHide:true});
let id=0,buffer=Buffer.alloc(0),session;
const pending=new Map();
browser.on('exit',(code)=>{for(const entry of pending.values())entry.reject(new Error('renderer closed '+code));pending.clear()});
browser.stdio[4].on('data',d=>{
  buffer=Buffer.concat([buffer,d]); let end;
  while((end=buffer.indexOf(0))!==-1){
    const message=JSON.parse(buffer.subarray(0,end).toString());
    buffer=buffer.subarray(end+1);
    if(!message.id || !pending.has(message.id))continue;
    const p=pending.get(message.id);pending.delete(message.id);
    if(message.error)p.reject(new Error(JSON.stringify(message.error)));else p.resolve(message.result);
  }
});
function call(method,params={},sessionId){
  return new Promise((resolve,reject)=>{
    const command={id:++id,method,params};if(sessionId)command.sessionId=sessionId;
    pending.set(command.id,{resolve,reject});
    browser.stdio[3].write(JSON.stringify(command)+'\0');
  });
}
function page(method,params){return call(method,params,session)}
async function evaluate(expression){
  const r=await page('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});
  if(r.exceptionDetails)throw new Error(JSON.stringify(r.exceptionDetails));
  return r.result.value;
}
async function size(width,height){
  await page('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
}
async function paint(){
 await evaluate("new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))");
}
async function save(name,format='png'){
 await paint();
 const params={format,fromSurface:true};if(format==='jpeg')params.quality=95;
 const r=await page('Page.captureScreenshot',params);
 fs.writeFileSync(path.join(out,name),Buffer.from(r.data,'base64'));
}
async function visit(name,fn){
 await page('Page.navigate',{url:pathToFileURL(path.resolve(root,name)).href});
 for(let i=0;i<100 && !await evaluate('typeof '+fn+'==="function"');i++)await new Promise(r=>setTimeout(r,80));
 await evaluate('Promise.all([document.fonts.ready,...Array.from(document.images,im=>im.decode())]).then(()=>true)');
}
function style(txt){return evaluate("document.head.appendChild(Object.assign(document.createElement('style'),{textContent:"+JSON.stringify(txt)+"}));true")}
async function coords(selectors){
 return evaluate('Object.fromEntries('+JSON.stringify(selectors)+'.map(s=>[s,Array.from(document.querySelectorAll(s),e=>{const r=e.getBoundingClientRect();return [e.textContent.trim(),r.x,r.y,r.width,r.height]})]))');
}
async function main(){
 const target=await call('Target.createTarget',{url:'about:blank'});session=(await call('Target.attachToTarget',{targetId:target.targetId,flatten:true})).sessionId;
 await size(1920,1080);await page('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}});
 await visit('panorama/lobby.html','setScreen');
 const stats='<span><span id="expN">0</span> XP</span><i></i><span><svg><use href="#key"></use></svg> <span id="keyN">0</span></span>';
 await evaluate("document.querySelector('.stats').innerHTML="+JSON.stringify(stats)+";true");
 await style('html,body{background:transparent!important}.stage{display:none!important}.profile b,#expN,#keyN,.weekly time,#homePick,#picked{color:transparent!important;text-shadow:none!important}');
 const selectors=['.rib','.profile b','#expN','#keyN','.weekly time','#homePick','.weekly','.play','.profile','.drawer','.back','.tab','.tile','.other button','.go','#picked'];
 await evaluate('setScreen(0)');await paint();const home=await coords(selectors);await save('lobby-home.png');
 await evaluate('setScreen(1)');await paint();const drawer=await coords(selectors);await save('lobby-drawer.png');
 await evaluate('document.querySelectorAll(".tile")[1].click(); true');await save('lobby-drawer-regional.png');
 fs.writeFileSync(path.join(out,'layout.json'),JSON.stringify({home,drawer},null,2));
 await evaluate('document.querySelectorAll(".tile")[0].click();setEnglishPlate();setScreen(0)');
 // Align the date, division and click targets with the game's 1920-unit overlay.
 await style('html[lang="en"] .weekly strong{width:132px;white-space:nowrap;font-size:21px} html[lang="en"] .mode .slash{position:absolute;left:142px} html[lang="en"] #homePick{position:absolute;left:164px} html[lang="en"] .tabs .tab:first-child{min-width:100px} html[lang="en"] .go{width:233px;justify-content:space-between}');
 await save('lobby-home-en.png');
 await evaluate('setScreen(1)');await save('lobby-drawer-en.png');
 await evaluate('document.querySelectorAll(".tile")[1].click()');await save('lobby-drawer-regional-en.png');
 await visit('preview-loading/scene.html','drawTime');
 await style('.identity,.wordmark,.status,.ice{visibility:hidden}');await evaluate('drawTime(0)');
 await save('blade-rink.jpg','jpeg');
 await style('html,body,main{background:transparent!important}.image,.shade,.ice{visibility:hidden!important}.identity,.wordmark,.status{visibility:visible}.dots i{visibility:hidden}');
 const marks={};await save('blade-title.png');marks.full=await coords(['.dots i']);
 await page('Emulation.setDeviceMetricsOverride',{width:640,height:360,deviceScaleFactor:3,mobile:false});
 await save('blade-title-small.png');marks.small=await coords(['.dots i']);
 await evaluate('setEnglishTitle()');await save('blade-title-small-en.png');marks.enSmall=await coords(['.dots i']);
 await size(1920,1080);await save('blade-title-en.png');marks.enFull=await coords(['.dots i']);
 fs.writeFileSync(path.join(out,'dots.json'),JSON.stringify(marks,null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>browser.kill());
