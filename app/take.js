// État éphémère, jamais envoyé au diagnostic. La temporisation du secours
// antérieur reste armée pendant toute l'opération synchrone.
let editRevision = 0, writingTake = false, takeRecovery = null;

function documentEdited() {
  editRevision++;
  lastVoice=repeatVoice=null;
  takeRecovery = null;
}

function takeState() {
  const view = field => ({
    start:field.selectionStart, end:field.selectionEnd,
    direction:field.selectionDirection, scroll:field.scrollTop
  });
  return {
    document:capture(), studio:view(editor), mini:view(mEditor), revision:editRevision,
    undoPoint, dirty, activeDraft, pendingDraft, discarded, saveFault, draftTimer
  };
}

function unchangedState(before) {
  return editRevision===before.revision && dirty===before.dirty && undoPoint===before.undoPoint &&
    pendingDraft===before.pendingDraft && activeDraft===before.activeDraft &&
    discarded===before.discarded && saveFault===before.saveFault && draftTimer===before.draftTimer;
}

function restoreTake(before) {
  const text=before.document.text;
  const fields=[[editor,before.studio],[mEditor,before.mini]];
  try {
    for(const [field,state] of fields) {
      if(!unchangedState(before))return false;
      if(field.value!==text)field.value=text;
      field.setSelectionRange(state.start,state.end,state.direction);
      field.scrollTop=state.scroll;
    }
    return unchangedState(before) && fields.every(([field,state])=>
      field.value===text && field.selectionStart===state.start && field.selectionEnd===state.end &&
      field.selectionDirection===state.direction && field.scrollTop===state.scroll);
  } catch {
    return false;
  }
}

function takeNotice(message) {
  log('error',message);
  if(format==='studio')tell(message);
  else flash(message,true);
}

function retryRecovery() {
  if(!takeRecovery)return true;
  if(!restoreTake(takeRecovery)) {
    takeNotice('Restauration non vérifiée. Copie ton texte.');
    return false;
  }
  takeRecovery=null;
  if(pendingDraft)queueDraft();
  render();
  return true;
}

function clearTakeNotice() {
  const toast=byId('toast');
  if(toast.textContent.match(/^(Insertion impossible|Insertion interrompue|Restauration non vérifiée)/))
    toast.hidden=true;
  const miniToast=miniEl('miniToast');
  if(miniToast.classList.contains('takeWarning'))miniToast.hidden=true;
}

function insertTake(phrase,plan=null) {
  const before=takeState();
  const {text}=before.document;
  const {start,end}=plan??before.document;
  const left=text.slice(0,start), right=text.slice(end);
  const prefix=left && !/\s$/.test(left)?' ':'';
  const suffix=/^[\p{L}\d]/u.test(right)?' ':'';
  const fragment=plan?.fragment??(prefix+phrase+suffix);
  const expected=left+fragment+right;
  const caret=start+fragment.length;
  const restore=plan?.restore;
  const correctText=field=>field.value===expected && field.selectionStart===caret && field.selectionEnd===caret;
  const correct=field=>restore ?
    field.value===expected && field.selectionStart===restore.start && field.selectionEnd===restore.end &&
    field.selectionDirection===restore.editContext.direction : correctText(field);

  let accepted=false, failed=false, error;
  writingTake=true;
  try {
    editor.setRangeText(fragment,start,end,'end');
    if(unchangedState(before) && correctText(editor)) {
      if(caret===expected.length)editor.scrollTop=editor.scrollHeight;
      mRefresh();
      // Un remplacement identique ne déclenche pas la synchronisation du texte.
      if(mEditor.value===expected && expected===text)mEditor.setSelectionRange(caret,caret);
      if(restore)restoreEditContext(restore);
      accepted=unchangedState(before) && correct(editor) && correct(mEditor);
    }
  } catch(e) {
    failed=true;
    error=e;
  } finally {
    writingTake=false;
  }

  if(!accepted) {
    const restored=restoreTake(before);
    const edited=editRevision!==before.revision;
    if(!restored && !edited)takeRecovery=before;
    render();
    takeNotice(restored?'Insertion impossible. Ton texte a été conservé.':
      edited?'Insertion interrompue. Le texte a changé.':'Restauration non vérifiée. Copie ton texte.');
    return {result:failed?'failed':'mismatch',error,restored};
  }

  if(plan)trace(plan.op,'verify','verified');
  else orderNumber++;
  const initial=plan?.target??before;
  undoPoint=restore?null:{...initial.document,editContext:{
    direction:(format==='studio'?initial.studio:initial.mini).direction, miniScroll:initial.mini.scroll
  }};
  log(plan?.order?'order':'text',plan?.order?'Ordre appliqué':plan?'Dictée ajoutée':'Phrase d’exemple ajoutée');
  changed();
  const archived=plan?.order||archiveTake(phrase);
  const protectedText=flushDraft();
  if(plan)trace(plan.op,'protect',protectedText?'verified':'refused');
  if(plan&&(!archived||!protectedText))return {result:'stored_partial',expected,caret};
  return {result:plan?.order?'applied':'inserted',expected,caret};
}
