// Le nom mémorisé n'est jamais une preuve de disponibilité.
var engineName='whisper',chromeState='off',engineBar,engineChip,liveStudio,liveMini;
function sendVoice(action){
  host(['voice',voiceTake.op.id,action,voiceTake.engine,voiceTake.target.document.punct]);
}
function engineHint(){
  return {
    off:'Après relâchement',linking:'Connexion…',permission:'Autorise dans Chrome',
    grant:'Autorisation…',ready:'En direct',denied:'Accès refusé',missing:'Chrome indisponible',
    unavailable:'Liaison indisponible',disconnected:'Chrome déconnecté',uncertain:'Vérifie le micro'
  }[chromeState];
}
function paintEngines(){
  if(!engineBar)return;
  const remote=engineName==='chrome', streaming=remote&&!!voiceTake;
  for(const b of engineBar.querySelectorAll('button')){
    b.setAttribute('aria-pressed',String(b.dataset.engine===engineName));
    b.disabled=!!voiceTake;
  }
  engineChip.disabled=!!voiceTake;
  const name=remote?'Chrome':'Whisper';
  const unavailable=remote&&chromeState!=='ready';
  const hint=engineHint();
  const test=window.mdSpeech==='audio';
  engineChip.textContent=name+(unavailable?' · '+hint:!voiceTake?' ▾':'');
  engineChip.title='Choisir le moteur · '+name+' · '+hint;
  engineChip.setAttribute('aria-label',engineChip.title);
  byId('shortcut').dataset.source=(test?'Test · ':'')+name+' · '+hint;
  document.querySelector('.demoTitle>span:last-child').textContent=(test?'Test · ':'')+name;
  miniEl('miniState').textContent=(mode==='hold'?'Maintenir':'Bascule')+' · '+(test?'Test · ':'')+hint;
  if(unavailable&&!voiceTake){
    byId('status').textContent=hint;
    miniEl('miniStatus').textContent='Micro coupé';
  }
  mini.classList.toggle('streaming',streaming);
  byId('rail').classList.toggle('streaming',streaming);
  if(!streaming)drawPreview('','');
}
function drawPreview(stable,draft){
  for(const box of [liveStudio,liveMini]){
    if(!box)continue;
    box.hidden=!stable&&!draft;
    box.firstChild.textContent=stable+(draft&&stable?' ':'');
    box.lastChild.textContent=draft;
    if(box===liveMini&&box.clientWidth&&box.scrollWidth>box.clientWidth){
      // Garder les derniers mots entiers, sans altérer la prise complète.
      const last=(stable+' '+draft).trim().split(/\s+/).slice(-12);
      const pending=draft.trim()?draft.trim().split(/\s+/).length:0;
      do{
        const n=Math.max(0,last.length-pending);
        box.firstChild.textContent='… '+last.slice(0,n).join(' ')+(n&&pending?' ':'');
        box.lastChild.textContent=last.slice(n).join(' ');
        last.shift();
      }while(last.length&&box.scrollWidth>box.clientWidth);
    }
    box.scrollTop=box.scrollHeight;
    box.scrollLeft=box.scrollWidth;
  }
}
function engineOptions(note,options){
  const doc=(pip||window).document,dialog=doc.createElement('dialog');
  dialog.className='recoverVoice engineOptions';
  const caption=doc.createElement('span');
  caption.textContent=note;
  dialog.append(caption);
  for(const [text,fn] of options){
    const button=doc.createElement('button');
    button.textContent=text;
    button.onclick=()=>{dialog.close();dialog.remove();fn?.()};
    dialog.append(button);
  }
  dialog.oncancel=()=>dialog.remove();
  doc.body.append(dialog);
  dialog.showModal();
}
function selectEngine(next){
  if(voiceTake||repeatVoice){
    repeatVoice=null;
    render();
    return voiceNote(voiceTake?'Termine la prise en cours.':'Reprise annulée. Choisis à nouveau.');
  }
  if(chromeState==='uncertain')return voiceNote('Arrêt incertain. Ferme le compagnon puis relance Ma Dictée.');
  const choose=()=>host(['engine',next]);
  if(next==='chrome'){
    if(chromeState==='ready')return;
    if(engineName!=='chrome'){
      return engineOptions('Chrome peut envoyer la voix à distance. Internet peut être requis.',
        [['Annuler'],['Choisir Chrome',choose]]);
    }
  }
  choose();
}
function chooseFromMini(){
  if(voiceTake)return;
  const retry=engineName==='chrome'&&chromeState!=='ready';
  engineOptions('Moteur · '+engineHint(),[['Whisper',()=>selectEngine('whisper')],
    [retry?'Réessayer Chrome':'Chrome',()=>selectEngine('chrome')],['Fermer']]);
}
function initEngines(){
  engineBar=document.createElement('div');
  engineBar.className='pref enginePref';
  engineBar.innerHTML='<span>Moteur</span><div class="segments" role="group" aria-label="Moteur"><button data-engine="whisper">Whisper</button><button data-engine="chrome">Chrome</button></div>';
  for(const b of engineBar.querySelectorAll('button'))b.onclick=()=>selectEngine(b.dataset.engine);
  document.querySelector('.prefs').prepend(engineBar);
  engineChip=document.createElement('button');
  engineChip.id='engineChip';
  engineChip.onclick=chooseFromMini;
  mini.querySelector('.meter').append(engineChip);
  function preview(){
    const el=document.createElement('section');
    el.className='speechPreview';
    el.setAttribute('aria-label','Aperçu de dictée, hypothèse en italique');
    el.setAttribute('aria-live','polite');
    el.innerHTML='<span></span><i></i>';
    el.hidden=true;
    return el;
  }
  liveStudio=preview();liveMini=preview();
  byId('paper').after(liveStudio);
  miniEl('meter').after(liveMini);
  window.chrome.webview.addEventListener('message',({data})=>{
    if(data?.kind==='engines'){
      try{if(localStorage.getItem('md002a.engine')==='chrome')host(['engine','chrome'])}catch{}
    }
    if(data?.kind==='occupied')voiceNote('Libération en cours. Réessaie.');
    if(data?.kind!=='engine')return;
    chromeState=data.state;
    engineName=chromeState==='off'?'whisper':'chrome';
    try{localStorage.setItem('md002a.engine',engineName)}
    catch{voiceNote('Choix non mémorisé.')}
    render();
    if(['disconnected','denied','missing','unavailable'].includes(chromeState))
      voiceNote('Choisis Whisper ou réessaie Chrome.');
    if(chromeState==='uncertain')voiceNote('Arrêt incertain. Ferme Chrome dédié et relance Ma Dictée.');
  });
  paintEngines();
}
