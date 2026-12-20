'use strict';
// Aucune permission « tabs ». On demande seulement l'identité de l'onglet
// actif dans la fenêtre qui a la main, sans titre ni URL.
function routeChat(chrome, changed=()=>0){
  let target=null, generation=0, previous=0, session, busy=false;
  function clear(){
    generation++;
    const t=target;
    target=null;
    if(t)chrome.tabs.sendMessage(t.tab,{op:'forget',id:t.id},{frameId:0}).catch(()=>{});
  }
  async function run(m){
    if(!m||typeof m!=='object'||!Number.isSafeInteger(m.seq)||m.seq!==previous+1||
       !/^[0-9a-f]{32}$/.test(m.session)||session&&session!==m.session||busy||
       !Number.isSafeInteger(m.until)||m.until<Date.now()||m.until>Date.now()+3000||
       !['hello','ping','probe','check','aim','apply','forget'].includes(m.op)||
       Object.keys(m).some(k=>!['seq','session','op','id','fragment','until','since'].includes(k))||
       !/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(m.id)||
       (m.op==='aim'?(!Number.isSafeInteger(m.since)||m.since>Date.now()||Date.now()-m.since>3000):m.since!==undefined)||
       (m.op==='apply'?typeof m.fragment!=='string'||!m.fragment.length||m.fragment.length>4096:m.fragment!==undefined)||
       (m.seq===1)!==(m.op==='hello'))throw new Error();
    previous=m.seq;
    session=m.session;
    if(m.op==='ping')return {state:'ready'};
    if(m.op==='hello')return {state:'hello'};
    if(m.op==='forget'){clear();return {state:'idle'}}
    if(m.op==='aim')clear();
    busy=true;
    const mark=generation;
    let sent=false;
    try{
      const win=await chrome.windows.getLastFocused();
      if(!win.focused)return {state:'lost'};
      const [tab]=await chrome.tabs.query({windowId:win.id,active:true});
      if(!tab||generation!==mark||Date.now()>m.until)return {state:'lost'};
      if(m.op==='aim'&&changed()>m.since)return {state:'lost'};
      if(m.op==='aim')target={tab:tab.id,win:win.id,id:m.id};
      if(m.op!=='probe'&&(target?.id!==m.id||target.tab!==tab.id||target.win!==win.id))return {state:'lost'};
      const {op,id,fragment,until,since}=m;
      sent=op==='apply';
      const answer=await chrome.tabs.sendMessage(tab.id,{op,id,fragment,until,since},{frameId:0});
      if(generation!==mark||Date.now()>until)return {state:sent?'unknown':'lost'};
      return answer;
    }catch{return {state:sent?'unknown':m.op==='probe'?'other':'lost'}}
    finally{busy=false;if(m.op==='apply')clear()}
  }
  return {run,clear};
}

if(typeof module!=='undefined')module.exports=routeChat;
else {
  let link,router,changed=0,retry,deadline;
  function reset(port){
    if(port!==link)return;
    clearTimeout(deadline);
    router.clear();
    link=router=null;
  }
  function connect(again=true){
    if(link)return;
    clearTimeout(retry);
    const port=chrome.runtime.connectNative('fr.mcskys.madictee.chat032');
    let ready=false;
    link=port;
    router=routeChat(chrome,()=>changed);
    deadline=setTimeout(()=>{
      if(link===port){reset(port);port.disconnect()}
    },3200);
    port.onDisconnect.addListener(()=>{
      void chrome.runtime.lastError;
      if(port!==link)return;
      reset(port);
      // Une seule reprise après rupture ou concurrence avec l'ouverture.
      // Sans déclaration HKCU, ces demandes ne lancent aucun processus.
      if(ready||again)retry=setTimeout(()=>connect(false),450);
    });
    port.onMessage.addListener(async m=>{
      if(link!==port)return;
      try{
        const answer=await router.run(m);
        if(link!==port)return;
        port.postMessage({session:m.session,seq:m.seq,...answer});
        if(answer.state==='hello'){ready=true;clearTimeout(deadline)}
      }catch{if(port===link){reset(port);port.disconnect()}}
    });
  }
  async function active(){
    if(link)return;
    try{
      const win=await chrome.windows.getLastFocused();
      if(!win.focused)return;
      const [tab]=await chrome.tabs.query({windowId:win.id,active:true});
      if(tab&&(await chrome.tabs.sendMessage(tab.id,{op:'present'},{frameId:0}))?.state==='here')connect();
    }catch{ /* Aucun script de cette extension dans cet onglet. */ }
  }
  function change(){
    changed=Date.now();
    router?.clear();
    void active();
  }
  chrome.tabs.onActivated.addListener(change);
  chrome.windows.onFocusChanged.addListener(change);
  chrome.tabs.onRemoved.addListener(()=>router?.clear());
  chrome.runtime.onStartup.addListener(active);
  chrome.runtime.onMessage.addListener((message,sender)=>{
    if(message==='available'&&sender.id===chrome.runtime.id&&sender.frameId===0&&
       sender.origin==='https://chatgpt.com'&&sender.tab?.active)connect();
  });
}
