'use strict';
if (window === top && location.origin === 'https://chatgpt.com') {
  const composer = messageEditor();
  // Le signal de disponibilité ne transporte ni contenu ni commande.
  const here=()=>!document.hidden&&document.hasFocus();
  function wake(){
    if(here()&&chrome.runtime?.id)chrome.runtime.sendMessage('available').catch(()=>{});
  }
  chrome.runtime.onMessage.addListener((message, sender, reply) => {
    if (sender.id !== chrome.runtime.id || sender.tab) return;
    if(message?.op==='present'){reply({state:here()?'here':'away'});return}
    composer(message).then(reply, () => reply({state:'unknown'}));
    return true;
  });
  for(const name of ['pageshow','visibilitychange','focus','pointerup'])
    window.addEventListener(name,wake,true);
  wake();
}
