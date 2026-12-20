// Données fermées uniquement. Ne jamais transmettre un objet Error ou un événement DOM.
let protection = null, simulation = null;
function scene(){
  return (pip?'floating-':'')+format;
}
function trace(op, step, result, error){
  if(!op)return;
  try {
    let type='', code='', frames='';
    if(error){
      const types=['Error','TypeError','RangeError','SyntaxError','QuotaExceededError','NotAllowedError',
        'SecurityError','AbortError','InvalidStateError','Mismatch'];
      type=types.includes(error.name)?error.name:'Unknown';
      code=([11,18,20,22].includes(error.code)?error.code:0).toString();
      const names=['flushDraft','eraseText','prepareClose','saveSession','restore','resumeDraft',
        'copyText','endTake','beginTake','detach','redock','setFormat','storeRow','archiveTake','listItems'];
      const stack=String(error.stack||new Error().stack).split('\n').slice(1,16).map(line=>
        line.match(/^\s+at (?:async )?(?:core_)?(\w+) \(/)?.[1]).filter(x=>names.includes(x));
      frames=Array.from(new Set(stack)).slice(0,5).join(',');
    }
    const data=['trace',op.id,op.view,op.action,step,result,type,code,frames];
    if(op.steps)op.steps.push(data);
    else window.chrome.webview.postMessage(data);
  }catch{} // Même si le pont est indisponible, laisser l'action s'exécuter.
}
function request(action){
  try {
    const op={id:crypto.randomUUID(),view:scene(),action};
    trace(op,'request','requested');
    return op;
  }catch{return null}
}
function watchErrors(win){
  win.addEventListener('error',e=>trace(request('runtime'),'finish','uncaught',e.error));
  win.addEventListener('unhandledrejection',e=>trace(request('runtime'),'finish','rejected',e.reason));
}
watchErrors(window);

function verifyRow(key,record){
  if(localStorage.getItem(key)!==JSON.stringify(record))
    throw Object.assign(new Error(),{name:'Mismatch'});
}
function flushDraft(keepState=false){
  if(writingTake||takeRecovery)return false;
  if(!dirty || !editor.value || (!pendingDraft && !keepState) || discarded)
    return core_flushDraft(keepState,null);
  const op=protection||request('draft');
  trace(op,'write','pending');
  const ok=core_flushDraft(keepState,op);
  if(!protection)trace(op,'finish',ok?'verified':discarded?'conflict':'failed');
  return ok;
}
function eraseText(){
  if(writingTake||!retryRecovery())return false;
  const op=request('erase'), before=editor.value;
  protection=op;
  try{
    const erased=core_eraseText();
    const protectedText=before===editor.value && !!before && !byId('copy').disabled;
    trace(op,'finish',erased?(!editor.value&&!mEditor.value?'cleared':'mismatch'):
      !before||recording?'refused':protectedText?'kept_copy_available':'mismatch');
    return erased;
  }finally{protection=null}
}
function prepareClose(id){
  cancelVoice();
  protection=id?{id,action:'close',view:scene(),steps:[]}:null;
  try{
    const ok=!unsavedTake&&voiceTake?.state!=='committing'&&!writingTake&&!takeRecovery&&core_prepareClose()&&!takeRecovery;
    trace(protection,'protect',ok?'verified':'refused');
    return id?{ok,steps:protection.steps}:ok;
  }finally{protection=null}
}
async function copyText(win,value){
  const op=request('copy');
  trace(op,'clipboard','pending');
  try{await win.navigator.clipboard.writeText(value);trace(op,'finish','accepted')}
  catch(e){trace(op,'finish','failed',e);throw e}
}
function restore(record){
  if(!record)return core_restore(record);
  const op=request('open');
  trace(op,'load','pending');
  core_restore(record);
  trace(op,'finish',current===record&&editor.value===record.text?'restored':'mismatch');
}
function beginTake(){
  if(recording||writingTake||!retryRecovery())return;
  clearTakeNotice();
  if(realVoice())return startVoice();
  simulation=request('take');
  core_beginTake();
  trace(simulation,'simulate',recording?'simulating':'mismatch');
}
function endTake(){
  if(!recording)return;
  if(realVoice())return stopVoice();
  const op=simulation;
  try{
    const {result,error,restored}=core_endTake();
    if(restored!==undefined)trace(op,'protect',restored?'verified':'refused');
    trace(op,'finish',result,error);
  }finally{simulation=null}
}
function setFormat(next){
  const crossing=(format==='mini'&&next==='slim')||(format==='slim'&&next==='mini');
  if(crossing&&voiceTake&&holdPointer!=null&&mMic.hasPointerCapture(holdPointer))
    return voiceNote('Relâche le micro avant de changer de format.');
  if(format!==next&&!crossing)cancelVoice();
  const op=request('format');
  core_setFormat(next,op);
  host(['scene',scene()]);
  if(crossing&&voiceTake){
    const fits=mini.classList.contains('slim')===(next==='slim')&&!mini.hidden&&mMic.offsetWidth>0;
    trace(voiceTake.op,'move',fits?next:'mismatch');
    drawPreview();
  }
  if(!pip || next==='studio' || op?.view==='floating-'+next)
    trace(op,'finish',format===next && mini.hidden===(next==='studio') &&
      (next==='studio'||mini.classList.contains('slim')===(next==='slim'))?'rendered':'mismatch');
}
