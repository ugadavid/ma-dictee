// Seul le choix explicite du clavier vocal survit à la session. Jamais la cible.
function destinationSwitch(){
  const group=document.createElement('span');
  group.className='keyboardRoute';
  group.setAttribute('role','group');
  group.setAttribute('aria-label','Destination');
  for(const [route,label] of [['internal','Ma Dictée'],['external','Au curseur']]){
    const button=document.createElement('button');
    button.type='button';
    button.dataset.route=route;
    button.textContent=label;
    button.onclick=()=>destination(route);
    group.append(button);
  }
  return group;
}
var externalMode=false,destChip,destStudio,directKey,unsavedTake;
function paintDestination(){
  if(!destChip)return;
  const t=voiceTake;
  engineChip.textContent=engineName==='whisper'?'Whisper':'Chrome';
  for(const group of [destChip,destStudio]){
    for(const b of group.children){
      b.setAttribute('aria-pressed',String((b.dataset.route==='external')===externalMode));
      b.disabled=!!t;
    }
  }
  if(t?.lost)miniEl('miniStatus').textContent=byId('status').textContent='Cible changée';
  directKey.disabled=!externalMode||!!t;
  mEditor.classList.toggle('outside',!!t?.external);
}
function destination(next){
  if(voiceTake||unsavedTake||(next==='external')===externalMode)return;
  repeatVoice=null;
  clearFeedback();
  host(['destination',next]);
}
function initDestination(){
  directKey=document.createElement('select');
  directKey.id='directKey';
  for(const key of ['off','F8','F9','F10'])directKey.add(new Option(key==='off'?'Désactivé':'Ctrl + Alt + '+key,key));
  directKey.onchange=()=>host(['shortcut',directKey.value]);
  const settings=document.createElement('section');
  settings.className='directSettings';
  settings.innerHTML='<label for="directKey">Au curseur · raccourci global de bascule</label><small role="status"></small>';
  settings.querySelector('label').after(directKey);
  document.querySelector('#settings .scroll').append(settings);
  destStudio=destinationSwitch();
  destStudio.id='destStudio';
  byId('shortcut').after(destStudio);
  destChip=destinationSwitch();
  destChip.id='destChip';
  engineChip.after(destChip);
  mini.classList.add("withKeyboard");
  window.chrome.webview.addEventListener('message',({data:d})=>{
    const t=voiceTake, note=settings.querySelector('small');
    switch(d?.kind){
      case 'engines':
        try{
          if(localStorage.getItem('md003d.destination')==='external')destination('external');
        }catch{voiceNote('Destination non mémorisée.')}
        return;
      case 'destination':
        externalMode=!!d.external;
        if(!d.failed)try{
          localStorage.setItem('md003d.destination',externalMode?'external':'internal');
        }catch{voiceNote('Destination non mémorisée.')}
        directKey.value='off';
        note.textContent=externalMode?'':'Active Au curseur pour choisir un raccourci.';
        render();
        if(d.failed)showFeedback('! Au curseur indisponible',true);
        return;
      case 'shortcut':
        directKey.value=d.key;
        note.textContent=d.ok?'Réglage actif pour cette session.':'Raccourci indisponible. Choisis une autre touche.';
        return;
      case 'hotkey':
        if(!externalMode||holdPointer!=null||document.querySelector('dialog[open]')||pip?.document.querySelector('dialog[open]'))return;
        if(recording)stopVoice();else if(!t)startVoice('shortcut');
        return;
    }
    if(!t?.external||d?.id!==t.op.id)return;
    if(d.kind==='lost'){
      t.lost=true;
      if(mode==='hold'&&recording&&t.state==='listening')stopVoice();
      paintDestination();
    }
    if(d.kind==='aim'&&t.state==='aiming'){
      if(!d.ok){
        finishVoice('refused');
        const reason=({protected:'Champ protégé',readonly:'Lecture seule',changed:'Cible changée',
          unsafe:'Cible refusée',timeout:'Champ sans réponse'})[d.reason]||'Champ non confirmé';
        showFeedback(reason,true);
        return engineOptions(reason+' · micro coupé',[['Fermer']]);
      }
      t.aim=d;
      t.state='opening';
      render();
      sendVoice('start');
    }
    if(d.kind==='effect'&&t.state==='committing')externalEffect(t,d.result);
  });
}
function resolveExternal(order,phrase){
  const t=voiceTake,{aim,op}=t;
  if(order){
    finishVoice('refused');
    return showFeedback('Ordre indisponible ici',true);
  }
  let fragment;
  t.row={id:op.id,when:Date.now(),text:phrase,duration:elapsed,name:'Au curseur'};
  try{
    storeRow(takePrefix,t.row,100);
    verifyRow(takePrefix+op.id,t.row);
    trace(op,'archive','verified');
  }catch(error){
    trace(op,'archive','failed',error);
    return externalEffect(t,'storage');
  }
  if(/[\p{Cc}\u2028\u2029]/u.test(phrase)){
    trace(op,'protect','refused');
    return externalEffect(t,'unsupported');
  }
  const {left,right}=aim;
  fragment=insertionPlan(left+right,left.length,left.length,phrase).fragment;
  if(fragment.length>4096)return externalEffect(t,'length');
  t.state='committing';
  render();
  t.deadline=visibleTimeout(()=>{
    if(voiceTake===t&&t.state==='committing')externalEffect(t,'timeout');
  },130000);
  host(['insert',op.id,fragment,'0']);
}
function externalEffect(t,result){
  const ok=result==='verified',row=t.row;
  let saved=result!=='storage';
  if(row&&saved)try{verifyRow(takePrefix+row.id,row)}catch{saved=false}
  const message=!saved?(ok?'Inséré · secours en panne':'Secours en panne · vérifie la cible'):
    ok?(t.aim.selection?'Sélection remplacée':'Inséré'):
    ({
      interrupted:'Arrêt · vérifie la cible',timeout:'Résultat non confirmé',
      unknown:'Frappe transmise · à vérifier',lost:'Cible changée · prise conservée',
      unsupported:'Caractère non pris en charge',modifiers:'Touche encore enfoncée',
      length:'Prise trop longue',partial:'Frappe partielle',zero:'Aucun événement accepté',cancelled:'Frappe annulée',
      mismatch:'Résultat différent',unconfirmed:'Cible non confirmée'
    })[result]||'Frappe refusée';
  finishVoice(!saved?'stored_partial':ok?(row?'inserted':'applied'):result==='mismatch'?'mismatch':result==='unknown'?'failed':'refused');
  showFeedback(message,!ok||!saved);
  if(row&&(!ok||!saved)){
    if(!saved)unsavedTake=row;
    recoverVoice(row.text,result==='storage'?'Secours en panne · aucun envoi':
      ['mismatch','partial','timeout','interrupted'].includes(result)?'Vérifie le texte déjà écrit':message,true);
  }
}
