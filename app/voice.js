// État privé du document principal, partagé avec la même Capsule détachée.
var voiceTake, lastVoice, repeatVoice;
function realVoice(){return window.mdSpeech==='local'||window.mdSpeech==='audio'}
function voiceNote(message){
  if(format==='studio')tell(message);
  else flash(message,true);
}
function speechLabel(){return window.mdSpeech==='audio'?'Audio de test':'Dictée locale'}

function paintVoice(){
  if(!realVoice())return;
  const state=voiceTake?.state;
  const label={opening:'Ouverture…',listening:voiceTake?.replace?'Reprise en cours':'À l’écoute',
    closing:'Arrêt…',processing:'Transcription…'}[state];
  if(label)byId('status').textContent=miniEl('miniStatus').textContent=label;
  else if(repeatVoice)byId('status').textContent=miniEl('miniStatus').textContent='Reprise prête';
  if(state&&!recording)byId('shortcut').textContent='Micro en arrêt';
  if(state==='processing')byId('shortcut').textContent='Micro coupé';
  miniEl('miniState').textContent=(mode==='hold'?'Maintenir':'Bascule')+' · '+speechLabel();
  for(const button of [mic,mMic]){
    button.title=recording?'Terminer la dictée':state?'Transcription en cours':mode==='hold'?'Maintenir pour dicter':'Dicter en français';
    button.setAttribute('aria-label',button.title);
  }
  for(const box of [byId('rail'),mini])box.classList.toggle('live',state==='listening');
  paintEngines();
}

function protectGestures(win){
  if(!realVoice())return;
  win.document.documentElement.dataset.voice=window.mdSpeech;
  for(const type of ['pointerdown','click','keydown','keyup']){
    win.addEventListener(type,e=>{
      if(e.code!=='Space' && !e.target.closest?.('#mic,#miniMic'))return;
      if((!e.isTrusted&&window.mdSpeech==='local')||(e.detail>1&&!recording))e.stopImmediatePropagation();
    },true);
  }
  for(const name of ['pointercancel','lostpointercapture'])
    win.addEventListener(name,e=>{
      if(mode==='hold'&&recording&&e.target.closest?.('#mic,#miniMic'))cancelVoice();
    },true);
}

function voiceBlur(){
  if(!realVoice())return endTake();
  if(recording&&(!pip||mode==='hold'))cancelVoice();
}
function cancelVoice(){
  if(!realVoice())return;
  repeatVoice=null;
  if(!voiceTake)return;
  sendVoice('cancel');
  offerInterrupted();
  finishVoice('cancelled','Prise interrompue.');
}
function offerInterrupted(){
  const words=voiceTake.preview;
  if(!words)return;
  visibleTimeout(()=>{
    const offer=()=>recoverVoice(words,'Prise interrompue · aucun ordre exécuté');
    const diagnostic=byId('diagnostic');
    if(diagnostic.open)diagnostic.addEventListener('close',offer,{once:true});
    else offer();
  },150);
}
function startVoice(){
  if(voiceTake||byId('diagnostic').open)return;
  if(engineName==='chrome'&&chromeState!=='ready')return chooseFromMini();
  const op=request('take');
  if(!op)return voiceNote('Micro indisponible.');
  stop();
  const replace=repeatVoice&&validVoice()?lastVoice:null;
  repeatVoice=null;
  voiceTake={op,engine:engineName,state:'opening',target:takeState(),session:current,aliases:readAliases(),replace};
  recording=true;
  miniEl('miniToast').hidden=true;
  byId('clock').textContent='00:00';
  for(const box of [mini,byId('rail')])box.style.setProperty('--level','.09');
  render();
  sendVoice('start');
}
function stopVoice(){
  if(!voiceTake || !recording)return;
  recording=false;
  voiceTake.state='closing';
  render();
  sendVoice('stop');
}
function finishVoice(result,note,error){
  const op=voiceTake.op;
  voiceTake=null;
  recording=false;
  trace(op,'finish',result,error);
  render();
  if(note)voiceNote(note);
}

function validVoice(){
  return lastVoice && lastVoice.revision===editRevision && lastVoice.session===current &&
    lastVoice.after===editor.value && undoPoint===lastVoice.undo;
}

function recoverVoice(words,notice='Texte modifié · dictée à récupérer'){
  const owner=pip?.document||document;
  const dialog=owner.createElement('dialog');
  dialog.className='recoverVoice';
  const label=owner.createElement('span');
  label.textContent=notice;
  const copy=owner.createElement('button'),dismiss=owner.createElement('button');
  copy.textContent='Copier la dictée';
  dismiss.textContent='Ignorer';
  dismiss.onclick=()=>dialog.close();
  copy.onclick=async()=>{
    try{await copyText(pip||window,words);dialog.close();voiceNote('Dictée copiée.')}
    catch{label.textContent='Copie impossible · réessaie';}
  };
  dialog.oncancel=e=>e.preventDefault();
  dialog.onclose=()=>dialog.remove();
  dialog.append(label,copy,dismiss);
  owner.body.append(dialog);
  dialog.showModal();
}

function decideVoice(words){
  const {op,target,session,aliases,replace}=voiceTake;
  if(!words.trim())return finishVoice('silence','Aucune parole détectée.');
  const order=voiceOrder(words);
  trace(op,'decision',order?'command':'dictation');
  const phrase=order?'':frenchWords(words.trim(),aliases,target.document.punct==='spoken');
  const {text,start,end}=target.document;
  if(editRevision!==target.revision||session!==current||editor.value!==text||mEditor.value!==text){
    finishVoice('conflict','Texte modifié. Prise écartée.');
    recoverVoice(order?words:phrase);
    return;
  }
  let plan;
  if(order){
    if(['annule','reprise'].includes(order)&&!validVoice())
      return finishVoice('refused','Aucune dictée applicable.');
    if(order==='reprise'){
      repeatVoice=true;
      finishVoice('armed','Reprise prête. Dicte la correction.');
      if(mode==='switch'&&(pip||window).document.hasFocus()&&!document.querySelector('dialog[open]'))beginTake();
      return;
    }
    if(order==='annule'){
      plan={start:0,end:text.length,fragment:undoPoint.text,restore:undoPoint};
    }else{
      const [a,b]=voiceRange(text,start,order);
      if(a===b)return finishVoice('refused','Rien à effacer ici.');
      if(order==='ligne'&&!(text.slice(0,a)+text.slice(b)).trim())
        return finishVoice('refused','Ligne unique. Utilise Effacer.');
      plan={start:a,end:b,fragment:''};
    }
    if(dirty&&!flushDraft(true))return finishVoice('refused','Ordre refusé. Secours indisponible.');
  }else{
    plan=insertionPlan(text,replace?.start??start,replace?.end??end,phrase);
  }
  stop();
  simulation=op;
  let outcome;
  try{outcome=insertTake(phrase,{...plan,op,target,order})}
  finally{simulation=null}
  if(outcome.restored!==undefined){
    trace(op,'protect',outcome.restored?'verified':'refused');
    return finishVoice(outcome.result,null,outcome.error);
  }
  lastVoice=order?null:{session,revision:editRevision,after:outcome.expected,undo:undoPoint,start:plan.start,end:outcome.caret};
  finishVoice(outcome.result,outcome.result==='stored_partial'?'Sauvegarde incomplète. Copie ton texte.':
    order?(order==='annule'?'Dictée annulée.':'Effacé · ↶ pour restaurer'):null);
}

function receiveVoice(data){
  if(!voiceTake||data?.kind!=='voice'||data.id!==voiceTake.op.id)return;
  const {state,cause}=data, prior=voiceTake.state;
  if(state==='preview'&&voiceTake.engine==='chrome'&&['listening','closing'].includes(prior)){
    voiceTake.preview=(data.stable+' '+data.draft).trim();
    drawPreview(data.stable,data.draft);
    return;
  }
  if(state==='cancelled'){offerInterrupted();return finishVoice('cancelled','Prise interrompue.')}
  if(state==='autostop'&&recording){
    recording=false;voiceTake.state='closing';render();
    voiceNote('Fin automatique à 150 secondes.');
    return;
  }
  if(state==='error'){
    const message={
      model:'Modèle absent ou invalide. Relance Prepare-Models.ps1.',
      absent:'Aucun micro. Branche ou redirige une entrée Windows.',
      denied:'Autorise le micro pour les applis de bureau dans Windows.',
      open:'Micro indisponible. Vérifie les accès Windows.',
      lost:'Micro interrompu. Vérifie la connexion.',
      busy:'Micro occupé. Réessaie.',
      chrome:'Vérifie Chrome puis réessaie.',
      network:'Service vocal Chrome inaccessible.',
      disconnected:'Liaison Chrome interrompue.',
      incomplete:'Prise incomplète. Aucun ordre exécuté.',
      no_speech:'Aucune parole détectée.',
      limit:'Limite de 90 s. Prise écartée.',
      stop_timeout:'Arrêt non confirmé. Réessaie.',
      decode:'Transcription impossible. Réessaie.'
    }[cause]||'Délai dépassé. Réessaie.';
    log('error',message);
    finishVoice('failed',message);
    if(data.available)recoverVoice(data.available,'Prise incomplète · aucun ordre exécuté');
    return;
  }
  if((state==='meter'&&prior==='listening')||(state==='closing'&&prior==='closing')){
    const seconds=Math.floor(data.ms/1000);
    elapsed=seconds;
    byId('clock').textContent=miniEl('miniClock').textContent=
      String(Math.floor(seconds/60)).padStart(2,'0')+':'+String(seconds%60).padStart(2,'0');
    if(state==='meter')for(const box of [mini,byId('rail')])box.style.setProperty('--level',String(.09+.91*data.level/100));
  }else if(state==='listening'&&prior==='opening'){
    takeStart=Date.now();
    elapsed=0;
    voiceTake.state=state;
    render();
  }else if(state==='processing'&&prior==='closing'){
    voiceTake.state=state;
    render();
  }else if(state==='final'&&prior==='processing'){
    try{decideVoice(data.words)}
    catch(e){if(voiceTake)finishVoice('failed','Prise non vérifiée. Vérifie le texte.',e)}
  }
}

if(realVoice()){
  protectGestures(window);
  byId('shortcut').dataset.source=speechLabel();
  window.chrome.webview.addEventListener('message',e=>receiveVoice(e.data));
  window.addEventListener('pagehide',cancelVoice);
  document.querySelector('.demoTitle>span:last-child').textContent=speechLabel();
  document.querySelector('.audioTip').textContent='Lecteur simulé';
  byId('miniBack').title='Revenir au mini · '+speechLabel();
  byId('tryTake').onclick=null;
  for(const node of document.querySelectorAll('#help dd,#help p,#miniHelp p')){
    for(const child of node.childNodes)if(child.nodeType===3)child.textContent=child.textContent
      .replace('micro simulé','micro local')
      .replace(/La maquette simule.*silencieux\./,'Whisper traite sur ce PC après relâchement. Chrome affiche les mots en direct et peut envoyer la voix à distance. Le lecteur reste simulé.')
      .replace('Une prise d’au moins une seconde ajoute une phrase d’exemple.','Attends « À l’écoute », puis parle. Avec Whisper, relâche avant 90 secondes.')
      .replace('Le son reste simulé dans tous les formats.','Seul le lecteur est simulé.');
  }
  initEngines();
  render();
}
