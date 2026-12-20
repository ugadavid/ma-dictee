// Aucun profil existant. Ce pilote ne connaît que ses deux pages fictives ou
// la page d'accueil non connectée d'un navigateur lancé pour ce test.
const {chromium}=require('../obj/MD003b/browser/node_modules/playwright-core');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {randomUUID}=require('node:crypto');
const {pathToFileURL}=require('node:url');
const route=require('../app/chat/worker.js');
const code=fs.readFileSync(path.join(__dirname,'../app/chat/composer.js'),'utf8');
const before='Coucou ! On se retrouve à Lyon demain.';
const after=before.replace('Lyon','Grenoble');
const wait=ms=>new Promise(r=>setTimeout(r,ms));
async function start(guest=false){
  const output=path.resolve('obj/recette');
  fs.mkdirSync(output,{recursive:true});
  const context=await chromium.launchPersistentContext(fs.mkdtempSync(path.join(output,'essai-')),{
    executablePath:path.join(process.env.ProgramFiles,'Google/Chrome/Application/chrome.exe'),
    headless:false,chromiumSandbox:true,viewport:null,
    args:['--no-first-run','--no-default-browser-check',process.argv.includes('--large')?'--window-size=1440,940':'--window-size=980,820']
  });
  const a=context.pages()[0],b=await context.newPage();
  const home=pathToFileURL(path.join(__dirname,'composer.html')).href;
  try{
    await b.goto(home+'#deux');
    await a.bringToFront();
    await a.goto(guest?'https://chatgpt.com/':home,{waitUntil:'domcontentloaded',timeout:25000});
    const control=await context.browser().newBrowserCDPSession();
    const pid=(await control.send('SystemInfo.getProcessInfo')).processInfo.find(p=>p.type==='browser').id;
    const c=await context.newCDPSession(a);
    await c.send('Emulation.setFocusEmulationEnabled',{enabled:false});
    if(guest){
      await wait(2500);
      try{await a.locator('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]').waitFor({timeout:4500})}
      catch{console.log("Champ inaccessible");return {context,blocked:true}}
      // Pas de lecture du fil. Seulement le champ vierge d'une page d'accueil neuve.
      const ok=await a.evaluate(()=>{
        const f=document.querySelector('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]');
        if(location.origin!=='https://chatgpt.com'||location.pathname!=='/'||!f||!f.closest('form')||(f.value??f.textContent).trim())return false;
        f.focus();
        return document.activeElement===f;
      });
      if(!ok)return {context,blocked:true};
      await c.send('Input.insertText',{text:before});
      await wait(600);
    }
    await a.evaluate(()=>{
      window.testSubmissions=0;
      document.addEventListener('submit',e=>{window.testSubmissions++;e.preventDefault()},true);
    });
    const {frameTree}=await c.send('Page.getFrameTree');
    const {executionContextId:world}=await c.send('Page.createIsolatedWorld',{frameId:frameTree.frame.id,worldName:'MD003bBanc'});
    async function isolated(expression){
      const r=await c.send('Runtime.evaluate',{contextId:world,expression,awaitPromise:true,returnByValue:true});
      if(r.exceptionDetails)throw Error('Contexte non disponible');
      return r.result.value;
    }
    await isolated(code+'\n;globalThis.testMessage=messageEditor();true');
    const invoke=m=>isolated('testMessage('+JSON.stringify(m)+')');
    async function select(){
      await a.bringToFront();
      const ok=await a.evaluate(before=>{
        const f=document.querySelector('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]');
        if(!f||(f.value??f.textContent)!==before)return false;
        f.focus();
        if(f instanceof HTMLTextAreaElement){
          const pos=f.value.indexOf('Lyon');
          f.setSelectionRange(pos,pos+4,'backward');
          return true;
        }
        const n=f.querySelector('p')?.firstChild||f.firstChild;
        const pos=n?.textContent?.indexOf('Lyon');
        if(pos<0||n?.nodeType!==3)return false;
        getSelection().setBaseAndExtent(n,pos+4,n,pos);
        return f.closest('form')!==null;
      },before);
      await wait(240);
      return ok;
    }
    async function verify(expected,caret){
      const ok=await a.evaluate(({expected,caret,guest})=>{
        const f=document.querySelector('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]'),sel=getSelection();
        if(window.testSubmissions!==0)return false;
        if(f instanceof HTMLTextAreaElement)return f.value===expected&&f.selectionStart===caret&&f.selectionEnd===caret;
        if(!f||!sel.isCollapsed||!f.contains(sel.anchorNode))return false;
        const r=document.createRange();r.selectNodeContents(f);r.setEnd(sel.anchorNode,sel.anchorOffset);
        const text=Array.from(f.children,p=>p.textContent).join('\n')||f.textContent;
        return text===expected&&r.toString().length===caret&&
          (guest||document.getElementById('mirror').textContent===expected&&document.getElementById('count').textContent==='Soumissions · 0');
      },{expected,caret,guest});
      assert.ok(ok,'Résultat ou curseur inattendu');
    }
    async function next(){
      const pos=after.indexOf(' demain.');
      await verify(after,pos);
      if(guest)await a.locator('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]').screenshot({path:path.join(output,'guest.png')});
      await a.evaluate(()=>{const f=document.querySelector('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]');f.blur();f.focus()});
      await wait(250);
      await verify(after,pos);
      await c.send('Input.insertText',{text:' !'});
      await wait(200);
      await verify(after.replace(' demain.',' ! demain.'),pos+2);
      for(let i=0;i<2;i++){
        await a.evaluate(()=>document.execCommand('undo'));
        await wait(200);
        if(await a.evaluate(before=>[...document.querySelectorAll('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]')].some(f=>(f.value??f.textContent)===before),before))break;
      }
      assert.ok(await a.evaluate(before=>[...document.querySelectorAll('#prompt-textarea[contenteditable=true],textarea#mobile-composer-prompt[name=prompt]')].some(f=>(f.value??f.textContent)===before),before),'Undo');
    }
    return {context,pid,a,b,c,select,verify,next,invoke,isolated,output};
  }catch(e){await context.close();throw e}
}

async function fixed(guest){
  const t=await start(guest);
  try{
    if(t.blocked)throw Error('Composeur indisponible');
    const id=randomUUID();
    assert.ok(await t.select(),'Champ ou sélection');
    const send=(op,fragment)=>t.invoke({op,id,fragment,since:Date.now(),until:Date.now()+1200});
    assert.equal((await send('aim')).state,'armed');
    assert.equal((await send('apply','Grenoble')).state,'verified');
    console.log('Effet vérifié');
    assert.equal((await send('apply','Grenoble')).state,'lost');
    await t.next();
    if(guest){
      assert.ok(await t.select());
      const multi="L’été à Grenoble ❤️ <3\nenvoyer, appuie sur Entrée <b>";
      const expected=before.replace('Lyon',multi);
      const next=randomUUID();
      const step=op=>t.invoke({op,id:next,since:Date.now(),until:Date.now()+1200,fragment:op==='apply'?multi:undefined});
      assert.equal((await step('aim')).state,'armed');
      assert.equal((await step('apply')).state,'verified');
      await t.verify(expected,expected.indexOf(' demain.'));
      await t.a.locator('textarea#mobile-composer-prompt[name=prompt],#prompt-textarea[contenteditable=true]').screenshot({path:path.join(t.output,'guest-lines.png')});
      console.log('Deux lignes littérales vérifiées dans le composeur invité');
    }
    console.log('OK sélection, brouillon, refocus, saisie et annulation');
  }finally{await t.context.close()}
}
if(require.main===module)fixed(process.argv.includes('--guest')).catch(e=>{
  console.error(e.name,e.code||'',e instanceof assert.AssertionError?e.message.slice(0,120):'essai interrompu');process.exitCode=1;
});
else module.exports={start,before,after,wait,route};
