function diagnosticKey(e){
  if(e.ctrlKey && !e.shiftKey && !e.altKey && e.key.toLowerCase()==='d'){
    e.preventDefault();
    e.stopImmediatePropagation();
    if(!e.repeat)showDiagnostic();
  }
}
function showDiagnostic(){
  cancelVoice();
  if(!byId('diagnostic').open)host(['diagnostic',scene()]);
}
(()=>{
  const dialog=byId('diagnostic'), dots=handle.querySelector('.dots');
  const get=id=>byId('dx'+id);
  let snapshot, previousFocus, selections, bench, dragStart, timer, technical='';
  document.addEventListener('keydown',diagnosticKey,true);
  dots.tabIndex=0;
  dots.setAttribute('role','button');
  dots.title='Diagnostic (Ctrl+D) · Glisser pour déplacer';
  dots.setAttribute('aria-label',dots.title);
  dots.onkeydown=e=>{
    if(e.key==='Enter'||e.key===' '){e.preventDefault();e.stopPropagation();showDiagnostic()}
  };
  handle.addEventListener('pointerdown',e=>{
    dragStart=e.button===0 && (e.target.closest('.dots') || format==='slim' && e.target===handle)
      ? [e.screenX,e.screenY] : null;
  });
  const cancel=()=>{dragStart=null;timer?.()};
  handle.addEventListener('pointermove',e=>{
    if(dragStart && Math.hypot(e.screenX-dragStart[0],e.screenY-dragStart[1])>4)cancel();
  });
  handle.addEventListener('pointercancel',cancel);
  handle.addEventListener('dblclick',cancel);
  handle.addEventListener('pointerup',()=>{
    if(dragStart){cancel();timer=visibleTimeout(showDiagnostic,360)}
  });
  for(const id of ['journal','help','miniHelp']){
    const b=document.createElement('button');
    b.className='outline dxEntry';
    b.textContent='Diagnostic · Ctrl+D';
    b.onclick=showDiagnostic;
    if(id==='journal')byId(id).querySelector('header').insertBefore(b,byId('wipe'));
    else byId(id).querySelector('.scroll').prepend(b);
  }
  const badge=get('Badge'), studioBadge=badge.cloneNode();
  studioBadge.id='dxStudioBadge';
  document.querySelector('.demoBar').after(badge);
  byId('studioStatus').closest('.meta').before(studioBadge);
  studioBadge.onclick=badge.onclick=showDiagnostic;
  let acknowledged=false;
  get('Close').innerHTML=byId('quitPalette').innerHTML;
  get('Close').onclick=()=>dialog.close();
  function page(id){
    for(const name of ['Home','Form','Journal'])get(name).hidden=id!==name;
    get('Footer').hidden=id==='Home';
    get('Send').hidden=!bench||id!=='Form';
    get('Back').textContent=id==='Form'?'Annuler':'Retour';
    get('Status').textContent='';
    get('Body').scrollTop=0;
  }
  function forget(){
    snapshot=null;
    get('Actual').value=get('Expected').value=get('Preview').textContent='';
    get('Include').checked=true;
    host(['forget']);
  }
  dialog.onclose=()=>{
    acknowledged=true;
    if(get('Warning').hidden)badge.hidden=studioBadge.hidden=true;
    forget();
    for(const [field,start,end,direction,scroll] of selections||[]){
      field.setSelectionRange(start,end,direction);
      field.scrollTop=scroll;
    }
    previousFocus?.focus({preventScroll:true});
    host(['return']);
  };
  get('Back').onclick=()=>{forget();page('Home');get('Report').focus()};
  get('Extension').onclick=()=>host(['extension']);
  get('Folder').onclick=()=>host(['folder']);
  get('Read').onclick=()=>host(['journal']);
  get('Report').onclick=()=>host(['freeze',scene()]);
  function preview(){
    if(!snapshot)return;
    const facts=get('Include').checked?snapshot.facts:[];
    get('Interval').textContent='Instant figé à '+new Date(snapshot.frozenAt).toLocaleTimeString('fr-FR')+
      ' · '+(facts.length?facts.length+' événements':'aucune trace jointe')+(snapshot.incomplete?' · historique incomplet':'');
    get('Preview').textContent=JSON.stringify({...snapshot,facts,expected:get('Expected').value,actual:get('Actual').value},null,2);
  }
  for(const field of ['Expected','Actual','Include'])get(field).oninput=preview;
  get('Send').onclick=()=>{
    if(!snapshot||get('Send').disabled)return;
    preview();
    get('Send').disabled=true;
    host(['confirm',get('Preview').textContent]);
  };
  get('Copy').onclick=async()=>{
    try{
      await navigator.clipboard.writeText(snapshot?get('Preview').textContent:technical);
      get('Status').textContent='Diagnostic copié.';
    }catch{get('Status').textContent='Copie indisponible. Sélectionne le détail puis utilise Ctrl+C.'}
    get('Status').scrollIntoView();
  };
  function renderList(items){
    get('List').replaceChildren();
    for(const item of items){
      const row=document.createElement('div');
      row.textContent=item.state+' · '+(item.origin==='human'?'Manuel':'Automatique')+' · '+item.id.slice(0,8);
      if(item.receipt)row.append(' · '+item.receipt);
      else {
        row.append(document.createElement('br'));
        for(const [cmd,label] of [['retry','Réessayer'],['delete','Supprimer']]){
          const button=document.createElement('button');
          button.textContent=label;
          button.onclick=()=>host([cmd,item.id]);
          row.append(button);
        }
      }
      get('List').append(row);
    }
  }
  window.chrome.webview.addEventListener('message',({data:d})=>{
    if(!d?.kind)return;
    if(d.kind==='status'||d.kind==='show'){
      const alert=d.degraded?'Mode dégradé · journal en mémoire':d.gap?'Traces incomplètes':'';
      get('Warning').textContent=(alert?alert+'. Copie le diagnostic avant de quitter. ':'')+d.queueWarning;
      get('Warning').hidden=!alert&&!d.queueWarning;
      get('Previous').textContent=d.previous;
      get('Previous').hidden=!d.previous;
      badge.hidden=studioBadge.hidden=!alert&&(!d.previous||acknowledged);
      badge.textContent=studioBadge.textContent='Diagnostic · '+(alert||'Fin non attestée');
      dots.toggleAttribute('data-alert',!badge.hidden);
      renderList(d.items);
      if(d.kind==='status')return;
      bench=d.bench;
      if(realVoice()&&d.destination){
        const {enabled,examined,connected,registration}=d.destination;
        if(d.destination.keyboard){
          get('Where').hidden=false;
          get('Route').textContent=enabled?'Au curseur · clavier Unicode Windows':'Ma Dictée · document interne';
          get('Link').textContent=enabled?(examined==='none'?'Place le curseur dans un champ éditable.':
            examined==='editable'?'Dernier départ dans un champ éditable. Vérifie le résultat dans la cible.':
            'Dernier champ refusé. Vérifie le focus et les droits de saisie.'):'Choisis Au curseur pour écrire ailleurs.';
          get('Guide').hidden=true;
        }else{
        const routes={
          chat:'ChatGPT · message actif · édition du brouillon',
          click:'ChatGPT · clique dans le message',
          chrome:connected?'Chrome · champ non reconnu. Clique dans le message ChatGPT.':
            'Chrome · reviens dans ton message ChatGPT.',
          textotheque:'Textothèque · corps du document non identifié. Utilise la copie volontaire.',
          notepad:'Bloc-notes · texte · remplacement de la sélection',
          edit:'Champ Windows · remplacement de la sélection',
          web:'Chrome dédié · champ du banc · édition locale'
        };
        get('Where').hidden=false;
        get('Route').textContent=enabled?'Dernière cible · '+(routes[examined]||'Champ non reconnu. Place le curseur dans un message.'):'Ma Dictée · document interne. Choisis Au curseur pour écrire ailleurs.';
        const status={verified:'Déclaration Windows vérifiée',conflict:'Autre déclaration préservée',
          mismatch:'Déclaration Windows non confirmée à la relecture',failed:'Déclaration Windows inaccessible',missing:'Exécutable introuvable'};
        get('Link').textContent=[status[registration],'Extension ChatGPT '+(connected?'reliée':'sans réponse'),'aucun envoi du message'].filter(Boolean).join(' · ');
        get('Guide').hidden=connected||!enabled||registration!=='verified';
        }
      }
      const views={'floating-slim':'Capsule flottante','floating-mini':'Mini flottant',studio:'Studio',mini:'Mini',slim:'Capsule'};
      get('Meta').textContent='Ma Dictée '+d.version+' · '+views[d.view]+' · '+d.environment;
      get('Path').textContent=d.path;
      get('Target').textContent=get('Channel').textContent=bench?'Banc de test local · 127.0.0.1':'My Tickets non connecté';
      get('Policy').textContent=bench?
        'Données fictives uniquement. Envoi local après confirmation, ou automatique pour les pannes critiques et anomalies répétées. Aucun ticket réel.':
        'Aucun envoi. Copie ton signalement pour le déposer toi-même.';
      previousFocus=(pip||window).document.activeElement;
      selections=[editor,mEditor,pad].map(f=>[f,f.selectionStart,f.selectionEnd,f.selectionDirection,f.scrollTop]);
      page('Home');
      dialog.showModal();
      get('Report').focus();
    }
    if(d.kind==='snapshot'){
      snapshot=d.report;
      page('Form');
      preview();
      get('Send').disabled=false;
      get('Expected').focus();
    }
    if(d.kind==='journal'){
      page('Journal');
      const list=get('Events');
      technical=d.facts.map(f=>JSON.stringify(f)).join('\n');
      list.replaceChildren();
      for(const f of d.facts.reverse()){
        const row=document.createElement('div'), detail=document.createElement('details');
        if(f.level!=='info')row.className='dxWarn';
        row.textContent=f.utc.slice(11,19)+' UTC · '+f.view+' · '+f.action+' / '+f.step+' → '+f.observed+' · '+f.durationMs+' ms';
        const summary=document.createElement('summary'), pre=document.createElement('pre');
        summary.textContent=f.operation.slice(0,8)+' · '+(f.cause==='none'?f.component:f.cause)+(f.group?' × '+f.group.occurrences:'');
        pre.textContent=JSON.stringify(f,null,2);
        detail.append(summary,pre);row.append(detail);list.append(row);
      }
      get('Back').focus();
    }
    if(d.kind==='notice'){
      if(d.queued){forget();page('Home');get('Report').focus()}
      get('Send').disabled=false;
      get('Status').textContent=d.text;
      get('Status').scrollIntoView();
    }
  });
})();
