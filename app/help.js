// L’aide est toujours dans la fenêtre principale, même depuis le flottant.
function helpKey(e){
  if(e.ctrlKey||e.altKey||e.metaKey||e.isComposing)return;
  const typing=e.target.isContentEditable||e.target.closest?.('input,textarea,select');
  if(e.key!=='F1'&&(e.key!=='?'||typing))return;
  e.preventDefault();
  e.stopImmediatePropagation();
  if(!e.repeat)openHelpPage(0);
}
function openHelpPage(index){
  if(voiceTake||recording||document.querySelector('dialog[open]')||pip?.document.querySelector('dialog[open]'))return;
  const dialog=byId('help'), active=pip?.document.activeElement||document.activeElement;
  const fields=[editor,mEditor,pad].map(f=>[f,f.selectionStart,f.selectionEnd,f.selectionDirection,f.scrollTop,f.scrollLeft]);
  const detached=!!pip;
  dialog.onclose=()=>{
    if(detached)host(['help','return']);
    active?.focus({preventScroll:true});
    for(const [f,a,b,d,y,x] of fields){
      f.setSelectionRange(a,b,d);
      f.scrollTop=y;f.scrollLeft=x;
    }
  };
  if(playing)pause();
  byId('sessionKey').textContent=directKey?.selectedOptions[0]?.textContent||'Désactivé';
  dialog.showModal();
  dialog.querySelectorAll('[role=tab]')[index].click();
  host(['help','show']);
}
(()=>{
  const dialog=byId('help'),tabs=[...dialog.querySelectorAll('[role=tab]')];
  for(const field of dialog.querySelectorAll('[data-info]'))
    field.textContent=window.mdEdition[field.dataset.info]||'non fourni';
  for(const details of dialog.querySelectorAll('[data-license]')){
    if(details.dataset.license==='Inno'&&!window.mdEdition.inno){details.hidden=true;continue}
    details.ontoggle=async()=>{
      if(!details.open||details.querySelector('pre'))return;
      const pre=details.appendChild(document.createElement('pre'));
      try{
        const response=await fetch(details.dataset.license+'.txt');
        if(!response.ok)throw Error();
        pre.textContent=await response.text();
      }catch{pre.textContent='Notice locale indisponible.'}
    };
  }
  for(const b of dialog.querySelectorAll('.helpDiagnostic'))b.onclick=showDiagnostic;
  for(const [button,index] of [['openHelp',0],['guide',0],['shortcuts',1]]){
    const b=byId(button);
    b.onmousedown=e=>e.preventDefault();
    b.onclick=()=>openHelpPage(index);
  }
  tabs.forEach(tab=>tab.onclick=()=>{
    for(const b of tabs){
      b.setAttribute('aria-selected',String(b===tab));
      b.tabIndex=b===tab?0:-1;
      byId(b.getAttribute('aria-controls')).hidden=b!==tab;
    }
    dialog.querySelector('.scroll').scrollTop=0;
    tab.focus({preventScroll:true});
  });
  document.addEventListener('keydown',helpKey,true);
  dialog.addEventListener('keydown',e=>{
    if(e.ctrlKey||e.altKey||e.metaKey||e.isComposing)return;
    const i=tabs.indexOf(e.target);
    if(e.key==='Escape'){e.preventDefault();e.stopPropagation();dialog.close();return}
    const digit=/^[1-4]$/.test(e.key)?e.key:/^Digit[1-4]$/.test(e.code)?e.code.slice(-1):null;
    const index=digit?Number(digit)-1:i<0?undefined:{
      ArrowLeft:(i+3)%4,ArrowRight:(i+1)%4,ArrowUp:(i+3)%4,ArrowDown:(i+1)%4,Home:0,End:3
    }[e.key];
    if(index!==undefined){e.preventDefault();e.stopPropagation();tabs[index].click()}
  });
  window.chrome.webview.addEventListener('message',({data})=>{
    if(dialog.open&&['shortcut','helpShortcut'].includes(data?.kind))
      byId('sessionKey').textContent=data.key==='off'?'Désactivé':'Ctrl + Alt + '+data.key;
  });
})();
