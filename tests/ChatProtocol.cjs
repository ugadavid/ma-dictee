// Événements chrome.* contrôlés. Aucun accès au navigateur installé.
'use strict';
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const assert=require('node:assert/strict');
const {randomUUID,createHash}=require('node:crypto');
const folder=path.join(__dirname,'../app/chat');
const manifest=require('../app/chat/manifest.json');
const key=createHash('sha256').update(Buffer.from(manifest.key,'base64')).digest('hex').slice(0,32)
  .replace(/./g,x=>String.fromCharCode(97+parseInt(x,16)));
assert.deepEqual(manifest.permissions,['nativeMessaging']);
assert.deepEqual(manifest.content_scripts.map(s=>s.matches),[['https://chatgpt.com/*']]);
for(const filename of ['ChatLink.cs','Chat.ps1'])
  assert.ok(fs.readFileSync(path.join(folder,'..',filename),'utf8').includes('chrome-extension://'+key+'/'));
const route=require('../app/chat/worker.js');
const event=()=>({addListener(fn){this.fire=fn}});
async function test(){
  const session=randomUUID().replaceAll('-',''),id=randomUUID();
  const make=(seq,op)=>({seq,session,id,op,until:Date.now()+1000});
  const hello=make(1,'hello');
  const r=route({});
  await r.run(hello);
  for(const bad of [hello,{...make(2,'ping'),until:Date.now()-1},{...make(2,'ping'),session:'0'.repeat(32)},
    make(2,'submit'),make(3,'ping'),{...make(2,'ping'),extra:'X'},make(2,'apply'),null,[]])
    await assert.rejects(r.run(bad));
  let applied=0,badge='',reply,connected=false;
  const link={onDisconnect:event(),onMessage:event(),disconnect(){connected=false},postMessage(m){reply=m}};
  const chrome={
    windows:{getLastFocused:async()=>({focused:true,id:22}),onFocusChanged:event()},
    action:{onClicked:event(),setBadgeText(m){badge=m.text}},
    runtime:{connectNative(name){assert.equal(name,'fr.mcskys.madictee.chat');connected=true;return link}},
    tabs:{onActivated:event(),onRemoved:event(),query:async()=>[{id:41}],sendMessage:async(tab,m,o)=>{
      assert.equal(tab,41);assert.equal(o.frameId,0);
      if(m.op==='apply')applied++;
      return {state:({aim:'armed',apply:'verified',forget:'idle'})[m.op]};
    }}
  };
  vm.runInNewContext(fs.readFileSync(path.join(folder,'worker.js'),'utf8'),{chrome});
  assert.equal(connected,false);
  chrome.action.onClicked.fire();
  let n=0;
  async function send(op,expected,extra={}){
    reply=null;
    await link.onMessage.fire({...make(++n,op),...extra});
    assert.equal(reply.seq,n);
    assert.equal(reply.session,session);
    assert.equal(reply.state,expected);
  }
  await send('hello','hello');
  assert.equal(badge,'ON');
  const phrase={fragment:'Essai'};
  for(const change of [chrome.tabs.onActivated,chrome.windows.onFocusChanged,chrome.tabs.onRemoved]){
    await send('aim','armed');
    change.fire();change.fire();
    await send('apply','lost',phrase);
  }
  await send('aim','armed');
  await send('apply','verified',phrase);
  await send('apply','lost',phrase);
  assert.equal(applied,1);
  await link.onMessage.fire(hello);
  assert.equal(connected,false);
  assert.equal(badge,'');
  console.log('OK manifeste, identité, session, séquence, délais, format, aller-retour, répétition et coupure');
}
test().catch(()=>{console.error('Échec du protocole');process.exitCode=1});
