'use strict';
// Aucune permission « tabs ». On demande seulement l'identité de l'onglet
// actif dans la fenêtre qui a la main, sans titre ni URL.
function routeChat(chrome){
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
       Object.keys(m).some(k=>!['seq','session','op','id','fragment','until'].includes(k))||
       !/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(m.id)||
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
      if(m.op==='aim')target={tab:tab.id,win:win.id,id:m.id};
      if(m.op!=='probe'&&(target?.id!==m.id||target.tab!==tab.id||target.win!==win.id))return {state:'lost'};
      const {op,id,fragment,until}=m;
      sent=op==='apply';
      const answer=await chrome.tabs.sendMessage(tab.id,{op,id,fragment,until},{frameId:0});
      if(generation!==mark||Date.now()>until)return {state:sent?'unknown':'lost'};
      return answer;
    }catch{return {state:sent?'unknown':m.op==='probe'?'other':'lost'}}
    finally{busy=false;if(m.op==='apply')clear()}
  }
  return {run,clear};
}

if(typeof module!=='undefined')module.exports=routeChat;
else {
  let port,router;
  function reset(){
    router?.clear();
    router=port=null;
    chrome.action.setBadgeText({text:''});
  }
  chrome.tabs.onActivated.addListener(()=>router?.clear());
  chrome.windows.onFocusChanged.addListener(()=>router?.clear());
  chrome.tabs.onRemoved.addListener(()=>router?.clear());
  chrome.action.onClicked.addListener(()=>{
    if(port){port.disconnect();reset();return}
    const link=chrome.runtime.connectNative('fr.mcskys.madictee.chat');
    port=link;
    router=routeChat(chrome);
    link.onDisconnect.addListener(()=>{
      void chrome.runtime.lastError;
      if(port===link)reset();
    });
    link.onMessage.addListener(async m=>{
      if(link!==port)return;
      try{
        const answer=await router.run(m);
        if(link!==port)return;
        link.postMessage({session:m.session,seq:m.seq,...answer});
        if(answer.state==='hello')chrome.action.setBadgeText({text:'ON'});
      }catch{if(port===link){link.disconnect();reset()}}
    });
  });
}
