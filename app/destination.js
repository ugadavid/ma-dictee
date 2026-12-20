// Cette préférence est volontairement limitée à la session déverrouillée.
var externalMode=false,fieldName='none',destChip,destStudio,directKey,unsavedTake;
function fieldLabel(name){
  return ({chat:'ChatGPT',click:'Clique dans le message',web:'Chrome dédié',edit:'Champ Windows',notepad:'Bloc-notes'})[name]||'Choisir un champ';
}
function paintDestination(){
  if(!destChip)return;
  const t=voiceTake, name=fieldLabel(t?.aim?.name||fieldName);
  const label=externalMode?(t?.lost?'Cible changée':name==='Clique dans le message'?'Choisir le message':'→ '+name):'Ma Dictée ▾';
  for(const button of [destChip,destStudio]){
    button.textContent=label;
    button.title=externalMode?'Au curseur · '+name+' · Revenir à Ma Dictée':'Destination · Ma Dictée · Choisir Au curseur';
    button.setAttribute('aria-label',button.title);
    button.disabled=!!t;
  }
  destChip.hidden=!!t;
  if(t?.external){
    miniEl('miniStatus').textContent=t.lost?'Cible changée':t.state==='listening'?'→ '+name:byId('status').textContent;
    miniEl('miniState').textContent=label;
  }
  directKey.disabled=!externalMode||!!t;
  mEditor.classList.toggle('outside',!!t?.external);
}
function destination(next){
  if(voiceTake||unsavedTake)return;
  repeatVoice=null;
  clearFeedback();
  host(['destination',next]);
}
function chooseDestination(){
  if(externalMode)return destination('internal');
  engineOptions('Destination · Ma Dictée',[
    ['Au curseur',()=>destination('external')],['Fermer']]);
}
function initDestination(){
  directKey=document.createElement('select');
  directKey.id='directKey';
  for(const key of ['off','F8','F9','F10'])directKey.add(new Option(key==='off'?'Désactivé':'Ctrl + Alt + '+key,key));
  directKey.onchange=()=>host(['shortcut',directKey.value]);
  const settings=document.createElement('section');
  settings.className='directSettings';
  settings.innerHTML='<label for="directKey">Au curseur · raccourci global de bascule</label><small role="status"></small><button>Ouvrir Chrome dédié</button><small>Fenêtre temporaire de test. Elle ferme avec Ma Dictée. Enregistre ton travail avant de quitter.</small>';
  settings.querySelector('label').after(directKey);
  settings.querySelector('button').onclick=()=>host(['browser']);
  document.querySelector('#settings .scroll').append(settings);
  destStudio=document.createElement('button');
  destStudio.id='destStudio';
  byId('shortcut').after(destStudio);
  destChip=document.createElement('button');
  destChip.id='destChip';
  engineChip.after(destChip);
  destStudio.onclick=destChip.onclick=chooseDestination;
  window.chrome.webview.addEventListener('message',({data:d})=>{
    const t=voiceTake, note=settings.querySelector('small');
    switch(d?.kind){
      case 'field':fieldName=d.name;paintDestination();return;
      case 'internal':
      case 'destination':
        externalMode=!!d.external;
        directKey.value='off';
        note.textContent=externalMode?'':'Active Au curseur pour choisir un raccourci.';
        if(!externalMode)fieldName='none';
        render();
        if(d.failed)showFeedback('! Au curseur indisponible',true);
        return;
      case 'browser':note.textContent=d.ok?'Chrome dédié ouvert.':'Chrome déjà ouvert ou indisponible.';return;
      case 'shortcut':
        directKey.value=d.key;
        note.textContent=d.ok?'Réglage actif pour cette session.':'Raccourci indisponible. Choisis une autre touche.';
        return;
      case 'hotkey':
        if(!externalMode||holdPointer!=null||document.querySelector('dialog[open]')||pip?.document.querySelector('dialog[open]'))return;
        if(recording)stopVoice();else if(!t)startVoice();
        return;
    }
    if(!t?.external||d?.id!==t.op.id)return;
    if(d.kind==='preparing'&&t.state==='aiming'){
      byId('status').textContent=miniEl('miniStatus').textContent='Préparation…';return;
    }
    if(d.kind==='lost'){
      t.lost=true;
      if(mode==='hold'&&recording&&t.state==='listening')stopVoice();
      paintDestination();
    }
    if(d.kind==='aim'&&t.state==='aiming'){
      if(!d.ok){
        finishVoice('refused');
        if(d.waiting){
          showFeedback('Liaison à vérifier',true);
          return engineOptions('Cible non confirmée · micro coupé',[['Diagnostic',showDiagnostic],['Fermer']]);
        }
        if(fieldName==='click'||fieldName==='chat'){
          showFeedback('Clique dans le message',true);
          return engineOptions('Clique dans le message · micro coupé',[['Ma Dictée',()=>destination('internal')],['Fermer']]);
        }
        showFeedback('! Choisir un champ',true);
        return engineOptions('Champ incompatible · micro coupé',[['Ma Dictée',()=>destination('internal')],['Fermer']]);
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
  let fragment='',erase=0;
  if(order){
    if(order==='mot'&&aim.previous&&!t.lost){
      const size=aim.previous.length;
      const [a,b]=lastUnit(aim.previous,size);
      if(b===size)erase=size-a;
    }
    if(!erase){
      finishVoice('refused');
      if(aim.name==='chat')return showFeedback('Ordre indisponible ici',true);
      return showFeedback(order==='mot'?'! Insertion non identifiable':'! Ordre interne uniquement',true);
    }
  }else{
    t.row={id:op.id,when:Date.now(),text:phrase,duration:elapsed,name:'Au curseur'};
    try{
      storeRow(takePrefix,t.row,100);
      verifyRow(takePrefix+op.id,t.row);
      trace(op,'archive','verified');
    }catch(error){
      trace(op,'archive','failed',error);
      return externalEffect(t,'storage');
    }
    const {left,right}=aim;
    fragment=insertionPlan(left+right,left.length,left.length,phrase).fragment;
    if(fragment.length>4096)return externalEffect(t,'refused');
  }
  t.state='committing';
  render();
  t.deadline=visibleTimeout(()=>{
    if(voiceTake===t&&t.state==='committing')externalEffect(t,'unknown');
  },4500);
  host(['insert',op.id,fragment,String(erase)]);
}
function externalEffect(t,result){
  const ok=result==='verified',row=t.row;
  let saved=result!=='storage';
  if(row&&saved)try{verifyRow(takePrefix+row.id,row)}catch{saved=false}
  const message=!saved?(ok?'Inséré · secours en panne':'Secours en panne · vérifie la cible'):
    ok?(t.aim.name==='chat'?'Inséré · ChatGPT':!row?'✓ Dernier mot effacé':t.aim.selection?'✓ Sélection remplacée':'Inséré · '+fieldLabel(t.aim.name)):
    ({lost:row?'Cible changée · prise conservée':'Cible changée · ordre refusé',
      refused:'Insertion refusée',mismatch:'Insertion incorrecte'})[result]||'Insertion à vérifier';
  finishVoice(!saved?'stored_partial':ok?(row?'inserted':'applied'):result==='mismatch'?'mismatch':result==='unknown'?'failed':'refused');
  showFeedback(message,!ok||!saved);
  if(row&&(!ok||!saved)){
    if(!saved)unsavedTake=row;
    recoverVoice(row.text,result==='storage'?'Secours en panne · aucun envoi':
      ['mismatch','unknown'].includes(result)?message+' · contrôle avant copie':message,true);
  }
}
