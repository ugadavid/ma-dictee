// Exécuter depuis la racine, uniquement avec les sons produits par Voix.ps1.
const { chromium }=require('../obj/MD002b/browser/node_modules/playwright-core');
const fs=require('node:fs'),path=require('node:path'),http=require('node:http');
const origin='http://127.0.0.1:48927';
const wav=path.resolve('obj/MD002b/samples/grenoble.wav');
const server=http.createServer((req,res)=>{
  if(req.method!=='GET'||req.url!=='/v13'||req.headers.host!=='127.0.0.1:48927')return res.writeHead(404).end();
  res.writeHead(200,{'Content-Type':'text/html; charset=utf-8','Cache-Control':'no-store'});
  res.end(fs.readFileSync(process.argv.includes('--track')?'tests/Track.html':'dictee-v13.html'));
});
async function run(){
  fs.accessSync(wav);
  await new Promise(resolve=>server.listen(48927,'127.0.0.1',resolve));
  const context=await chromium.launchPersistentContext(fs.mkdtempSync('obj/MD002b/v13-'),{
    executablePath:path.join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe'),
    headless:!process.argv.includes('--fenetre'),
    args:['--use-fake-device-for-media-stream','--use-file-for-fake-audio-capture='+wav+'%noloop','--no-first-run'],
    chromiumSandbox:true,ignoreDefaultArgs:['--disable-background-networking']
  });
  try{
    const page=context.pages()[0];
    await page.goto(origin+'/v13');
    await context.grantPermissions(['microphone'],{origin});
    if(process.argv.includes('--track')){
      await page.click('#go');
      await page.waitForTimeout(11000);
      console.log(await page.evaluate(()=>steps));
      await page.screenshot({path:'obj/MD002b/track.png',clip:{x:0,y:0,width:900,height:90}});
      return;
    }
    const hardware=await page.evaluate(async()=>{
      const inputs=(await navigator.mediaDevices.enumerateDevices()).filter(d=>d.kind==='audioinput');
      return {chrome:navigator.userAgent.match(/Chrome\/[\d.]+/)?.[0],constructorOK:!!Recognition,supportsAuto,
        permission:(await navigator.permissions.query({name:'microphone'})).state,
        dummy:inputs.some(d=>/fake/i.test(d.label))};
    });
    console.log(hardware);
    if(!hardware.dummy)throw Error('Périphérique fictif non confirmé');
    await page.selectOption('#micMode','switch');
    await page.evaluate(()=>{
      window.steps={};
      const stamp=key=>steps[key]??=Math.round(performance.now()-window.t0);
      toggle.addEventListener('pointerdown',()=>{
        if(window.t0){stamp('stop');return}
        window.t0=performance.now();
        setTimeout(()=>{
          if(!active)return;
          for(const name of ['start','audiostart','speechstart','audioend','end','error','result'])
            active.addEventListener(name,e=>{
              stamp(name);
              if(name==='error')steps.reason=e.error;
              if(name==='result'&&[...e.results].some(r=>r.isFinal))stamp('final');
            });
        },0);
      },true);
      new MutationObserver(()=>{if(pending.textContent)stamp('interim')}).observe(pending,{childList:true});
    });
    await page.click('#toggle');
    await page.waitForTimeout(9000);
    if(await page.evaluate(()=>!!active))await page.click('#toggle');
    await page.waitForFunction(()=>!active,null,{timeout:8500}).catch(()=>{});
    console.log(await page.evaluate(()=>({...steps,closed:!active,
      exact:normalizeOrder(transcript.value)==='les montagnes de grenoble sont couvertes de neige',
      nonempty:!!transcript.value})));
    await page.screenshot({path:'obj/MD002b/v13.png',clip:{x:0,y:0,width:1280,height:500}});
  } finally {await context.close()}
}
run().catch(e=>{console.error(e.name,e.message.split('\n')[0]);process.exitCode=1}).finally(()=>server.close());
