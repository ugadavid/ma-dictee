// Ces calques ne sont jamais des entrées du document. La prise appartient à Studio.
var takeCount, feedback, stopFeedback, holdPointer;
function makePreview(field){
  const box=document.createElement('section'), back=document.createElement('button');
  box.hidden=back.hidden=true;
  box.className='speechPreview';
  box.setAttribute('aria-label','Aperçu de dictée, hypothèse en italique');
  box.innerHTML='<span></span><strong></strong><i></i><b></b><span></span>';
  back.className='toLive';
  back.textContent='↓ Direct';
  back.title='Revenir à la dictée en cours';
  field.after(box,back);
  box.back=back;
  box.field=field;
  box.addEventListener('scroll',()=>{
    if(!box.hidden && box.offsetWidth && Math.abs(box.scrollTop-box.expected)>1){
      box.manual=true;
      box.expected=box.scrollTop;
      back.hidden=false;
    }
  });
  back.onclick=()=>{
    box.manual=false;
    back.hidden=true;
    followPreview(box);
    if(!externalMode)(field===mEditor?mMic:mic).focus({preventScroll:true});
  };
  new ResizeObserver(()=>{if(!box.hidden)followPreview(box)}).observe(field);
  return box;
}
function followPreview(box){
  const field=box.field;
  if(!field.offsetWidth)return;
  box.style.top=field.offsetTop+'px';
  box.style.height=field.offsetHeight+'px';
  if(!box.manual){
    const bounds=box.getBoundingClientRect(),caret=box.children[3].getBoundingClientRect();
    const line=parseFloat(box.ownerDocument.defaultView.getComputedStyle(box).lineHeight);
    if(caret.top<bounds.top||caret.bottom>bounds.bottom-3)
      box.scrollTop+=caret.bottom-bounds.bottom+line*.35;
  }
  box.expected=box.scrollTop;
}
function hidePreview(box){
  if(!box||box.hidden)return;
  if(voiceTake&&box===liveMini)voiceTake.reading={manual:box.manual,scroll:box.manual?box.expected:box.scrollTop};
  box.hidden=box.back.hidden=true;
  box.field.classList.remove('previewing');
  for(const node of box.children)node.textContent='';
}
function countWords(n){return n+(n>1?' mots':' mot')}
function drawPreview(){
  const t=voiceTake,remote=t?.engine==='chrome';
  if(!takeCount)return;
  takeCount.hidden=!t;
  takeCount.textContent=remote?countWords(wordCount(t.preview||'')):'Après arrêt';
  if(t)byId('shortcut').dataset.source=(remote?'Chrome':'Whisper')+' · '+takeCount.textContent;
  const box=remote&&t.preview&&editRevision===t.target.revision?
    (format==='studio'?liveStudio:format==='mini'?liveMini:null):null;
  for(const other of [liveMini,liveStudio])if(other!==box)hidePreview(other);
  if(!box)return;
  const {text,start,end}=t.external?{text:"",start:0,end:0}:t.target.document;
  const plan=insertionPlan(text,t.replace?.start??start,t.replace?.end??end,t.preview);
  const pos=plan.fragment.indexOf(t.preview);
  const [left,confirmed,pending,caret,right]=box.children;
  const first=box.hidden;
  if(first){
    box.manual=box===liveMini&&!!t.reading?.manual;
    box.back.hidden=!box.manual;
    box.field.classList.add('previewing');
    box.hidden=false;
  }
  left.textContent=text.slice(0,plan.start)+plan.fragment.slice(0,pos);
  confirmed.textContent=t.stable+(t.stable&&t.draft?' ':'');
  pending.textContent=t.draft;
  right.textContent=plan.fragment.slice(pos+t.preview.length)+text.slice(plan.end);
  if(first)box.scrollTop=box===liveMini&&t.reading?t.reading.scroll:box.field.scrollTop;
  followPreview(box);
}
function clearFeedback(){
  stopFeedback?.();
  feedback=null;
}
function showFeedback(text,issue=false){
  clearFeedback();
  const token=feedback={text,issue};
  paintFeedback();
  if(!issue)stopFeedback=visibleTimeout(()=>{
    if(feedback!==token)return;
    feedback=null;
    render();
  },2500);
}
function paintFeedback(){
  const active=!voiceTake&&!!feedback;
  for(const node of [miniEl('miniStatus'),byId('status')]){
    node.classList.toggle('outcome',active);
    if(active)node.textContent=feedback.text;
  }
  miniEl('miniClock').hidden=active;
}
function confirmedAction(order,replace,selection,fragment){
  if(order)return {annule:'↶ Dictée annulée',mot:'✓ Dernier mot effacé',ligne:'✓ Ligne effacée',phrase:'✓ Phrase effacée'}[order];
  if(replace)return '✓ Reprise appliquée';
  if(selection)return '✓ Sélection remplacée';
  const n=wordCount(fragment);
  return !n?'✓ Ponctuation ajoutée':'✓ '+countWords(n)+(n>1?' ajoutés':' ajouté');
}
