// Le nom mémorisé n'est jamais une preuve de disponibilité.
var engineName='whisper',chromeState='off',engineBar,engineChip,liveStudio,liveMini;
function sendVoice(action){
  host(['voice',voiceTake.op.id,action,voiceTake.engine,voiceTake.target.document.punct]);
}
function engineHint(){
  return {
    first:'Activer Chrome',off:'Après relâchement',linking:'Connexion…',permission:'Autorise dans Chrome',
    grant:'Autorisation…',ready:'En direct',denied:'Vérifie l’accès micro',absent:'Micro absent',service:'Service indisponible',site:'Site refusé',missing:'Chrome indisponible',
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
  drawPreview();
  paintFeedback();
  paintDestination();
  byId('recallChrome').hidden=!remote;
  byId('recallChrome').disabled=!!voiceTake;
}
function recallChrome(){
  if(voiceTake)return;
  if(['first','disconnected','missing','unavailable'].includes(chromeState))return selectEngine('chrome');
  host(['companion']);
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
  if(format==='slim'&&options.length===4)dialog.classList.add('compactMenu');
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
    if(engineName!=='chrome'||chromeState==='first'){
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
    [retry?'Réessayer Chrome':'Chrome',()=>selectEngine('chrome')],...(engineName==='chrome'?[['Afficher le compagnon Chrome',recallChrome]]:[]),['Fermer']]);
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
  takeCount=document.createElement('span');
  takeCount.id='takeCount';
  takeCount.hidden=true;
  engineChip.after(takeCount);
  liveStudio=makePreview(editor);
  liveMini=makePreview(mEditor);
  const recall=document.createElement('button');
  recall.id='recallChrome';
  recall.textContent='Afficher le compagnon Chrome';
  recall.onclick=recallChrome;
  document.querySelector('#settings .scroll').append(recall);
  window.chrome.webview.addEventListener('message',({data})=>{
    if(data?.kind==='engines'){
      let saved;
      try{saved=localStorage.getItem('md002a.engine')}catch{}
      if(saved==='chrome')host(['engine','chrome']);
      else if(saved!=='whisper'&&window.mdSpeech==='local'){
        engineName='chrome';
        chromeState='first';
        render();
        if(!data.chromeAvailable)engineOptions('Chrome absent · utiliser Whisper sur ce PC ?',
          [['Whisper',()=>selectEngine('whisper')],['Fermer']]);
      }
    }
    if(data?.kind==='companion'){
      if(data.state==='manual')voiceNote('Fenêtre non vérifiée. Réduis Chrome à la main.');
      if(data.state==='missing')voiceNote('Compagnon introuvable. Réessaie Chrome.');
      return;
    }
    if(data?.kind==='occupied')voiceNote('Libération en cours. Réessaie.');
    if(data?.kind!=='engine')return;
    if(chromeState!==data.state&&['ready','off','linking'].includes(data.state))clearFeedback();
    chromeState=data.state;
    engineName=chromeState==='off'?'whisper':'chrome';
    try{localStorage.setItem('md002a.engine',engineName)}
    catch{voiceNote('Choix non mémorisé.')}
    render();
    if(chromeState==='disconnected')showFeedback('! Connexion interrompue',true);
    if(chromeState==='missing')return engineOptions('Chrome indisponible · utiliser Whisper sur ce PC ?',[['Whisper',()=>selectEngine('whisper')],['Fermer']]);
    if(['disconnected','denied','unavailable'].includes(chromeState))
      voiceNote('Choisis Whisper ou réessaie Chrome.');
    if(chromeState==='uncertain')voiceNote('Arrêt incertain. Ferme Chrome dédié et relance Ma Dictée.');
  });
  initDestination();
  paintEngines();
}
