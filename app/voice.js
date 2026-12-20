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
  const label={aiming:'Vérification…',committing:'Relecture…',opening:'Ouverture…',listening:voiceTake?.replace?'Reprise en cours':'À l’écoute',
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
  win.addEventListener('keydown',e=>{
    if(e.key==='Escape'&&recording&&!win.document.querySelector('dialog[open]')){
      e.preventDefault();e.stopImmediatePropagation();cancelVoice();
    }
  },true);
  win.addEventListener('pointerdown',e=>{
    if(mode==='hold'&&e.button===0&&e.target.closest?.('#miniMic'))holdPointer=e.pointerId;
  },true);
  for(const name of ['pointerup','pointercancel','lostpointercapture'])
    win.addEventListener(name,e=>{if(holdPointer===e.pointerId)holdPointer=null},true);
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
  if(!voiceTake||voiceTake.state==='committing')return;
  if(voiceTake.state!=='aiming')sendVoice('cancel');
  offerInterrupted();
  finishVoice('cancelled','Prise interrompue.');
}
function offerInterrupted(){
  const words=voiceTake.preview;
  if(!words)return;
  visibleTimeout(()=>{
    const offer=()=>recoverVoice(words,'Prise interrompue · aucun ordre exécuté',!!externalMode);
    const diagnostic=byId('diagnostic');
    if(diagnostic.open)diagnostic.addEventListener('close',offer,{once:true});
    else offer();
  },150);
}
function startVoice(trigger){
  if(voiceTake||unsavedTake||byId('diagnostic').open)return;
  if(!window.mdKeyboard&&engineName==='chrome'&&chromeState!=='ready')return chooseFromMini();
  const op=request('take');
  if(!op)return voiceNote('Micro indisponible.');
  if(window.mdKeyboard){
    trace(op,'gesture',mode);
    host(['intent',op.id,engineName,trigger==='shortcut'?'shortcut':'button']);
    if(engineName==='chrome'&&chromeState!=='ready'){
      trace(op,'finish','unavailable');
      return chooseFromMini();
    }
  }
  clearFeedback();
  stop();
  const replace=!externalMode&&repeatVoice&&validVoice()?lastVoice:null;
  repeatVoice=null;
  voiceTake={op,external:externalMode,engine:engineName,state:externalMode?'aiming':'opening',target:takeState(),session:current,aliases:readAliases(),replace};
  recording=true;
  miniEl('miniToast').hidden=true;
  byId('clock').textContent='00:00';
  for(const box of [mini,byId('rail')])box.style.setProperty('--level','.09');
  render();
  if(!window.mdKeyboard)trace(op,'gesture',mode);
  if(externalMode)host(['aim',op.id]);else sendVoice('start');
}
function stopVoice(){
  if(!voiceTake || !recording)return;
  if(voiceTake.state==='aiming')return finishVoice('cancelled');
  recording=false;
  voiceTake.state='closing';
  render();
  sendVoice('stop');
}
function finishVoice(result,note,error){
  const {op,target}=voiceTake;
  voiceTake.deadline?.();
  if(voiceTake.external)host(['forget',op.id]);
  else if((result==='cancelled'||result==='silence'||result==='failed')&&
      editRevision===target.revision&&editor.value===target.document.text&&editor.value===mEditor.value){
    for(const [field,before] of [[editor,target.studio],[mEditor,target.mini]]){
      field.setSelectionRange(before.start,before.end,before.direction);
      field.scrollTop=before.scroll;
    }
  }
  voiceTake=null;
  recording=false;
  trace(op,'finish',result,error);
  render();
  if(note)voiceNote(note);
  if(result==='silence'||result==='cancelled')showFeedback(result==='silence'?'○ Aucune parole':'↶ Prise annulée');
  if(['stored_partial','failed','mismatch','conflict'].includes(result))
    showFeedback(result==='stored_partial'?'! Sauvegarde incomplète':result==='conflict'?'! Texte modifié':'! Prise non validée',true);
}

function validVoice(){
  return lastVoice && lastVoice.revision===editRevision && lastVoice.session===current &&
    lastVoice.after===editor.value && undoPoint===lastVoice.undo;
}

function recoverVoice(words,notice='Texte modifié · dictée à récupérer',outside=false){
  const owner=pip?.document||document;
  const dialog=owner.createElement('dialog');
  dialog.className='recoverVoice';
  const label=owner.createElement('span');
  label.textContent=notice;
  const copy=owner.createElement('button'),dismiss=owner.createElement('button');
  copy.textContent=outside?'Copier la prise':'Copier la dictée';
  dismiss.textContent=unsavedTake?'Réessayer':outside?'Fermer':'Ignorer';
  dismiss.onclick=()=>{
    if(unsavedTake){
      try{
        storeRow(takePrefix,unsavedTake,100);
        verifyRow(takePrefix+unsavedTake.id,unsavedTake);
        unsavedTake=null;
        showFeedback('Prise sauvegardée');
      }catch{label.textContent='Secours indisponible · copie la prise';return}
    }
    dialog.close();
  };
  copy.onclick=async()=>{
    try{await copyText(pip||window,words);if(outside)unsavedTake=null;dialog.close();voiceNote('Dictée copiée.')}
    catch{label.textContent='Copie impossible · réessaie';}
  };
  dialog.oncancel=e=>e.preventDefault();
  if(externalMode&&pip)host(['recover','show']);
  dialog.onclose=()=>{dialog.remove();if(externalMode)host(['recover','hide'])};
  dialog.append(label,copy,dismiss);
  owner.body.append(dialog);
  dialog.showModal();
}

function decideVoice(words){
  const {op,target,session,aliases,replace}=voiceTake;
  if(!words.trim())return finishVoice('silence','Aucune parole détectée.');
  const blocked=window.mdKeyboard&&voiceTake.external&&/[\p{Cc}\u2028\u2029]/u.test(words);
  const order=blocked?null:voiceOrder(words);
  trace(op,'decision',order?'command':'dictation');
  const phrase=blocked?words:order?'':frenchWords(words.trim(),aliases,target.document.punct==='spoken');
  if(voiceTake.external)return resolveExternal(order,phrase);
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
      finishVoice('armed');
      if(mode==='switch'&&(pip||window).document.hasFocus()&&!document.querySelector('dialog[open]'))beginTake();
      return;
    }
    if(order==='annule'){
      plan={start:0,end:text.length,fragment:undoPoint.text,restore:undoPoint};
    }else{
      if(order==='mot'&&start!==end)return finishVoice('refused','Sélection active. Place le curseur.');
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
  const layer=format==='studio'?liveStudio:liveMini;
  const scroll=!layer.hidden?layer.scrollTop:null;
  let outcome;
  try{outcome=insertTake(phrase,{...plan,op,target,order})}
  finally{simulation=null}
  if(outcome.restored!==undefined){
    trace(op,'protect',outcome.restored?'verified':'refused');
    return finishVoice(outcome.result,null,outcome.error);
  }
  lastVoice=order?null:{session,revision:editRevision,after:outcome.expected,undo:undoPoint,start:plan.start,end:outcome.caret};
  if(!order&&scroll!=null)layer.field.scrollTop=scroll;
  const partial=outcome.result==='stored_partial';
  finishVoice(outcome.result,partial?'Sauvegarde incomplète. Copie ton texte.':null);
  if(!partial)showFeedback(confirmedAction(order,replace,start!==end,plan.fragment));
}

function receiveVoice(data){
  if(!voiceTake||data?.kind!=='voice'||data.id!==voiceTake.op.id)return;
  const {state,cause}=data, prior=voiceTake.state;
  if(state==='preview'&&voiceTake.engine==='chrome'&&['listening','closing'].includes(prior)){
    voiceTake.preview=(data.stable+' '+data.draft).trim();
    voiceTake.stable=data.stable;
    voiceTake.draft=data.draft;
    drawPreview();
    return;
  }
  if(prior==='committing')return;
  if(state==='cancelled'){offerInterrupted();return finishVoice('cancelled','Prise interrompue.')}
  if(state==='autostop'&&recording){
    recording=false;voiceTake.state='closing';render();
    voiceNote('Fin automatique à 150 secondes.');
    return;
  }
  if(state==='error'){
    const message={
      target:'Cible changée. Micro coupé.',
      model:'Modèle absent ou invalide. Relance Prepare-Models.ps1.',
      absent:'Aucun micro. Branche ou redirige une entrée Windows.',
      denied:voiceTake.engine==='chrome'?'Vérifie les accès du site Chrome et de Windows.':'Autorise le micro pour les applis de bureau dans Windows.',
      site:'Micro bloqué pour ce site Chrome.',
      service:'Service de dictée Chrome indisponible.',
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
    finishVoice(cause==='no_speech'?'silence':'failed',message);
    if(cause==='site')showFeedback('! Accès refusé dans Chrome',true);
    if(cause==='absent')showFeedback('! Aucun micro',true);
    if(cause==='denied'||cause==='open')showFeedback('! Vérifie les accès micro',true);
    if(cause==='service')showFeedback('! Service indisponible',true);
    if(cause==='network'||cause==='disconnected')showFeedback('! Connexion interrompue',true);
    if(data.available)recoverVoice(data.available,'Prise incomplète · aucun ordre exécuté',!!externalMode);
    return;
  }
  if((state==='meter'&&prior==='listening')||(state==='closing'&&prior==='closing')){
    const seconds=Math.floor(data.ms/1000);
    elapsed=seconds;
    byId('clock').textContent=miniEl('miniClock').textContent=
      String(Math.floor(seconds/60)).padStart(2,'0')+':'+String(seconds%60).padStart(2,'0');
    if(state==='meter')for(const box of [mini,byId('rail')])box.style.setProperty('--level',String(data.level==null ? .09 : .09+.91*data.level/100));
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
