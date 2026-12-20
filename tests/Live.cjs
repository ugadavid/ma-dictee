// Playwright ne pilote que le Chrome de test, lancé sur le bureau non interactif.
const {chromium}=require('../obj/MD003a/browser/node_modules/playwright-core');
const fs=require('node:fs'),path=require('node:path');
async function run(address){
  const origin=new URL(address).origin;
  if(origin!=='http://127.0.0.1:48930')throw Error();
  const wav=path.resolve(process.argv.includes('--lecture')?'../samples/lecture.wav':'../samples/grenoble.wav');
  fs.accessSync(wav);
  const context=await chromium.launchPersistentContext(fs.mkdtempSync('obj/client-'),{
    executablePath:path.join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe'),
    headless:false,chromiumSandbox:true,ignoreDefaultArgs:['--disable-background-networking'],
    args:['--use-fake-device-for-media-stream','--use-file-for-fake-audio-capture='+wav+'%noloop','--no-first-run']
  });
  try{
    await context.grantPermissions(['microphone'],{origin});
    const page=context.pages()[0];
    await page.goto(origin+'/speech.js');
    if(!await page.evaluate(async()=>(await navigator.mediaDevices.enumerateDevices()).some(d=>d.kind==='audioinput'&&/fake/i.test(d.label))))throw Error();
    await page.goto(address);
    const session=await context.newCDPSession(page);
    const {windowId}=await session.send('Browser.getWindowForTarget');
    const rl=require('node:readline').createInterface({input:process.stdin});
    rl.on('line',async command=>{
      if(command!=='minimize')return;
      await session.send('Browser.setWindowBounds',{windowId,bounds:{windowState:'minimized'}});
      await page.waitForTimeout(500);
      const {bounds}=await session.send('Browser.getWindowBounds',{windowId});
      console.log(bounds.windowState);
    });
    try{await page.waitForFunction(()=>channel.readyState===WebSocket.CLOSED,null,{timeout:42000})}
    catch{}
    rl.close();
  }finally{await context.close()}
}
process.stdin.once('data',data=>run(data.toString().trim()).catch(()=>{console.log('failure');process.exitCode=1}).finally(()=>process.exit()));
