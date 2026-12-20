'use strict';
const {chromium}=require('./node_modules/playwright-core');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const readline=require('node:readline');

// Exécuté dans un monde isolé du seul onglet ouvert à la demande.
// Aucune recherche dans les autres pages, ni au travers des cadres.
function fieldCommand(request){
  const failed=result=>({result});
  const field=document.activeElement;
  const rich=field?.isContentEditable;
  const single=field instanceof HTMLInputElement;
  if(!document.hasFocus()||document.hidden||!field||
      !(single||rich||field instanceof HTMLTextAreaElement)||
      single&&field.type!=='text'||field.disabled||field.readOnly||
      field.closest('[aria-readonly=true],[aria-disabled=true],[aria-hidden=true],[inert]')||
      field.matches('[autocomplete]:not([autocomplete=off]):not([autocomplete=on])')||
      field.form?.querySelector('input[type=password]')||
      getComputedStyle(field).webkitTextSecurity!=='none'||!field.getClientRects().length)return failed('lost');

  function snapshot(){
    if(!document.hasFocus()||document.hidden||field!==document.activeElement||!field.isConnected)return null;
    let a,b,direction,text;
    if(rich){
      const s=getSelection();
      if(s.rangeCount!==1)return null;
      const r=s.getRangeAt(0);
      if(!field.contains(r.startContainer)||!field.contains(r.endContainer))return null;
      const before=r.cloneRange();
      before.selectNodeContents(field);
      before.setEnd(r.startContainer,r.startOffset);
      a=before.toString().length;
      b=a+r.toString().length;
      direction=s.direction;
      text=field.textContent;
    }else{
      a=field.selectionStart;b=field.selectionEnd;direction=field.selectionDirection;
      text=field.value;
    }
    if(!Number.isInteger(a)||b-a>4096)return null;
    return {a,b,direction,size:text.length,left:text.slice(Math.max(0,a-40),a),right:text.slice(b,b+40),selected:text.slice(a,b)};
  }
  const now=snapshot(),prior=globalThis.mdPoint;
  if(!now)return failed('lost');
  const same=prior?.field===field&&prior.valid&&prior.state===JSON.stringify(now);
  function pin(receipt){
    prior?.events.abort();
    const events=new AbortController();
    const saved=globalThis.mdPoint={field,events,id:request.id,valid:true,state:JSON.stringify(snapshot()),receipt};
    const invalidate=()=>{saved.valid=false;events.abort();if(globalThis.mdPoint===saved)delete globalThis.mdPoint};
    const expiry=setTimeout(invalidate,210000);
    events.signal.addEventListener('abort',()=>clearTimeout(expiry));
    for(const name of ['blur','pagehide','visibilitychange','focusout','input','beforeinput','selectionchange','compositionstart'])
      window.addEventListener(name,invalidate,{capture:true,signal:events.signal});
  }
  if(request.op==='aim'){
    const previous=same&&prior.receipt&&!rich&&now.a===now.b&&field.value.slice(now.a-prior.receipt.length,now.a)===prior.receipt;
    pin(false);
    return {start:now.a,end:now.b,left:now.left.slice(-1),right:now.right.slice(0,1),previous:!!previous};
  }
  if(!same||prior.id!==request.id||prior.receipt)return failed('lost');
  prior.events.abort();
  prior.valid=false;
  const {fragment,erase}=request;
  if(single&&fragment.includes('\n')||rich&&(erase||fragment.includes('\n'))||erase>now.a)return failed('refused');
  const from=now.a-erase, caret=from+fragment.length;
  const left=erase?field.value.slice(Math.max(0,from-40),from):now.left;
  if(rich){
    // L'édition native préserve la mise en forme du reste de l'éditeur.
    if(!document.execCommand('insertText',false,fragment))return failed('unknown');
  }else{
    if(field.maxLength>=0&&now.size-(now.b-from)+fragment.length>field.maxLength)return failed('refused');
    field.setRangeText(fragment,from,now.b,'end');
    field.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:erase?'deleteContentBackward':'insertText',data:fragment}));
  }
  function verify(){
    const after=snapshot();
    if(!after)return 'unknown';
    const value=rich?field.textContent:field.value;
    return after.a===caret&&after.b===caret&&value.length===now.size-(now.b-from)+fragment.length&&
      value.slice(from,caret)===fragment&&value.slice(Math.max(0,from-40),from)===left&&after.right===now.right?
      'verified':'mismatch';
  }
  const result=verify();
  if(result!=='verified')return failed(result);
  return new Promise(resolve=>setTimeout(()=>{
    const result=verify();
    if(result==='verified'&&!erase)pin(fragment);
    resolve({result});
  },90));
}

async function start(test){
  let browser,page,session,world;
  const io=readline.createInterface({input:process.stdin});
  async function handle(message){
    if(message.op==='open'&&!browser){
      browser=await chromium.launch({executablePath:path.join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe'),
        headless:false,chromiumSandbox:true,ignoreDefaultArgs:['--disable-background-networking']});
      const control=await browser.newBrowserCDPSession();
      const info=await control.send('SystemInfo.getProcessInfo');
      const pid=info.processInfo.find(p=>p.type==='browser').id;
      await control.detach();
      const context=await browser.newContext({viewport:null});
      page=await context.newPage();
      page.on('close',()=>io.close());
      await page.goto(pathToFileURL(path.join(__dirname,'champs.html')).href);
      session=await page.context().newCDPSession(page);
      // Playwright peut émuler le focus en arrière-plan. Exiger la visibilité
      // réelle et un seul onglet dans ce contexte dédié.
      await session.send('Emulation.setFocusEmulationEnabled',{enabled:false});
      page.context().on('page',()=>{void handle({op:'forget'}).catch(()=>{})});
      page.on('framenavigated',frame=>{if(frame===page.mainFrame())world=null});
      return {pid};
    }
    if(test&&message.op==='test')return test(page,message);
    if(message.op==='forget'){
      const id=world;
      world=null;
      if(id)await session.send('Runtime.evaluate',{contextId:id,
        expression:'globalThis.mdPoint?.events.abort();delete globalThis.mdPoint'});
      return {};
    }
    if(page.context().pages().length!==1)return {result:'lost'};
    if(message.op==='aim'){
      const {frameTree}=await session.send('Page.getFrameTree');
      const {executionContextId}=await session.send('Page.createIsolatedWorld',
        {frameId:frameTree.frame.id,worldName:'MaDictee'});
      world=executionContextId;
    }
    if(!world||!['aim','apply'].includes(message.op))return {result:'lost'};
    const reply=await session.send('Runtime.evaluate',{contextId:world,
      expression:'('+fieldCommand.toString()+')('+JSON.stringify(message)+')',returnByValue:true,awaitPromise:true});
    return reply.result.value||{result:'unknown'};
  }
  try{
    for await(const line of io){
      let response;
      try{response=await handle(JSON.parse(line))}catch{response={result:'unknown'}}
      process.stdout.write(JSON.stringify(response)+'\n');
    }
  }finally{await browser?.close()}
}
if(require.main===module)start().catch(()=>process.exitCode=1);
else module.exports=start;
