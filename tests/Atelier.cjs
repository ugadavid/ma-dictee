'use strict';
// Chrome est démarré avant Studio sur un profil neuf. Double du seul transport
// chrome.* de l'extension. Le code de routage, l'éditeur et les tubes sont réels.
const {start,before,wait,route}=require('./Compose.cjs');
const assert=require('node:assert/strict');
const path=require('node:path');
const {spawn}=require('node:child_process');
const readline=require('node:readline');
const exe=path.resolve('bin/Recette/release/Recette.exe');

function bridge(t){
  const child=spawn(exe,['--pipe-test',String(t.pid)],{windowsHide:true});
  const router=route({
    windows:{getLastFocused:async()=>({focused:true,id:1})},
    tabs:{query:async()=>[{id:await t.a.evaluate(()=>!document.hidden)?1:2}],
      sendMessage:async(tab,m)=>{if(tab!==1)throw Error();return t.invoke(m)}}
  });
  let bytes=Buffer.alloc(0);
  child.stdout.on('data',async data=>{
    bytes=Buffer.concat([bytes,data]);
    while(bytes.length>=4&&bytes.length>=4+bytes.readUInt32LE()){
      const n=bytes.readUInt32LE();
      const m=JSON.parse(bytes.subarray(4,n+4));
      bytes=bytes.subarray(n+4);
      try{
        const result=await router.run(m);
        const response=Buffer.from(JSON.stringify({seq:m.seq,session:m.session,...result}));
        const prefix=Buffer.alloc(4);
        prefix.writeUInt32LE(response.length);
        child.stdin.write(Buffer.concat([prefix,response]));
      }catch{child.stdin.end()}
    }
  });
  child.stdin.on('error',()=>{});
  return child;
}

async function run(phase){
  const guest=phase==='chatguest';
  const reverse=process.argv.includes('--after');
  let link,studio;
  if(reverse){
    studio=spawn(exe,['--'+phase]);
    // Attendre la demande de liaison de Studio, sans consommer son message.
    await new Promise((resolve,reject)=>{
      studio.stdout.once('readable',resolve);
      studio.once('exit',()=>reject(Error('Arrêt prématuré de Studio')));
    });
  }
  const t=await start(guest);
  try{
    if(t.blocked)throw Error('Composeur inaccessible');
    const page=t.a;
    const simple=async text=>assert.ok(await page.evaluate(text=>
      document.getElementById('prompt-textarea').textContent===text&&testSubmissions===0,text));
    async function reset(){
      await page.evaluate(before=>{
        const f=document.getElementById('prompt-textarea');
        window.testFault='';
        f.replaceChildren(Object.assign(document.createElement('p'),{textContent:before}));
        document.getElementById('mirror').textContent=before;
      },before);
      await t.isolated('document.execCommand=globalThis.originalEdit||document.execCommand;true');
      assert.ok(await t.select());
    }
    const actions={
      connect(){link=bridge(t)},
      async focus(){assert.ok(await t.select())},
      async next(){
        if(!guest)await page.screenshot({path:path.join(t.output,'brouillon.png')});
        await t.next();
      },
      reset,
      async lines(){
        const expected=before.replace('Lyon','L’été à Grenoble ❤️ <3\nenvoyer, appuie sur Entrée <b>');
        const caret=expected.indexOf(' demain.');
        await t.verify(expected,caret-1);
        await page.screenshot({path:path.join(t.output,'lignes.png')});
      },
      async localVoice(){
        const expected=before.replace('Lyon','Les montagnes de Grenoble sont couvertes de neige.');
        await t.verify(expected,expected.indexOf(' demain.'));
      },
      async unchanged(){
        await simple(before);
        assert.ok(await t.b.evaluate(before=>document.getElementById('prompt-textarea').textContent===before&&submits===0,before));
      },
      async tabs(){await t.b.bringToFront();await wait(250);await page.bringToFront();await wait(170)},
      async conversation(){await page.evaluate(()=>{history.pushState(null,'','#autre');history.pushState(null,'','#retour')})},
      async manual(){await t.c.send('Input.insertText',{text:'Nice'})},
      async intact(){await simple(before.replace('Lyon','Nice'))},
      async recreated(){await page.evaluate(()=>{const f=document.getElementById('prompt-textarea');const g=f.cloneNode(true);f.replaceWith(g);g.focus()})},
      async caret(){await page.evaluate(()=>getSelection().collapse(document.getElementById('prompt-textarea').firstChild.firstChild,0))},
      async silent(){await t.isolated('globalThis.originalEdit=document.execCommand;document.execCommand=()=>true;true')},
      async rollback(){await page.evaluate(()=>window.testFault='rollback')},
      async search(){await page.locator('input[type=search]').focus()},
      async closebrowser(){await t.context.close()},
      async cut(){link.stdin.end();await wait(350)}
    };
    studio??=spawn(exe,['--'+phase]);
    const exited=new Promise(resolve=>studio.on('exit',resolve));
    for await(const line of readline.createInterface({input:studio.stdout})){
      if(!Object.hasOwn(actions,line))throw Error('Commande de banc inattendue');
      try{
        await actions[line]();
        console.log('OK '+line);
        studio.stdin.write('ok\n');
      }catch(e){console.error('Échec '+line,e.name);studio.stdin.write('error\n')}
    }
    assert.equal(await exited,0);
  }finally{link?.stdin.end();studio?.stdin.end();await t.context.close()}
}
run(process.argv.includes('--guest')?'chatguest':process.argv.includes('--live')?'chatlive':'chat').catch(e=>{
  console.error('Échec banc',e.name);process.exitCode=1;
});
