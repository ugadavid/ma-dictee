// Seul le document principal possède l'état. La fenêtre auxiliaire reste vide
// entre deux détachements et reçoit le nœud réel, y compris ses gestionnaires.
const host = command => window.chrome.webview.postMessage(command);
let panel = null;
const unpin = document.createElement('button');
unpin.id = 'unpin';
unpin.title = 'Rattacher au carnet';
unpin.setAttribute('aria-label', unpin.title);
unpin.innerHTML = byId('quitPalette').innerHTML;
unpin.onclick = () => redock();
handle.append(unpin);

function visibleTimeout(action, delay) {
  const owner = pip || window;
  const id = owner.setTimeout(action, delay);
  return () => owner.clearTimeout(id);
}

function moveMini(parent) {
  const scroll = mEditor.scrollTop;
  const {selectionStart, selectionEnd, selectionDirection} = mEditor;
  parent.append(mini);
  mEditor.setSelectionRange(selectionStart, selectionEnd, selectionDirection);
  mEditor.scrollTop = scroll;
}

function redock() {
  if (!pip || unsavedTake) return;
  cancelVoice();
  const op = request('dock');
  if (recording) endTake();
  if (pendingDraft) flushDraft();
  miniTimer?.();
  miniEl('miniToast').hidden = true;
  pip = drag = null;
  moveMini(dock);
  syncDetach();
  place();
  trace(op,'move','pending');
  host(['window',op?.id || '', 'dock']);
  host(['scene',scene()]);
}

function detach() {
  if (pip) return redock();
  cancelVoice();
  const op = request('detach');
  if (!panel || panel.closed) {
    panel = window.open('about:blank', '_blank');
    if (!panel || panel.closed) {
      trace(op,'finish','unavailable');
      return tell('Détachement indisponible.');
    }
    watchErrors(panel);
    panel.document.addEventListener('keydown',diagnosticKey,true);
    panel.document.addEventListener('keydown',helpKey,true);
    panel.document.documentElement.lang = 'fr';
    panel.document.head.append(document.querySelector('style').cloneNode(true));
    panel.document.body.className = 'popped';
    panel.document.addEventListener('keydown', miniKeys);
    panel.document.addEventListener('keyup', miniUp);
    panel.addEventListener('blur', voiceBlur);
    protectGestures(panel);
    panel.setInterval(() => { if (pip) updateClock(); }, 250);
  }
  pip = panel;
  paintTheme(panel.document, themeIndex);
  moveMini(panel.document.body);
  syncDetach();
  mRefresh();
  trace(op,'move','pending');
  host(['window',op?.id || '',format]);
  host(['scene',scene()]);
  if(!externalMode)mMic.focus({preventScroll:true});
  if(!realVoice())flash('Fenêtre détachée');
}

let grip;
handle.addEventListener('pointerdown', e => {
  if (!pip || e.button !== 0 || e.target.closest('button')) return;
  grip = [e.clientX, e.clientY];
  handle.setPointerCapture(e.pointerId);
});
// Garder le décalage initial même si plusieurs événements sont livrés ensemble.
handle.addEventListener('pointermove', e => {
  if (pip && grip && e.buttons === 1) host(grip);
});
handle.addEventListener('pointerup', () => { if (pip && grip) host(grip); });
handle.addEventListener('lostpointercapture', () => { grip = null; });
window.chrome.webview.addEventListener('message', e => {
  if (e.data === 'dock') redock();
  if (e.data === 'blur') voiceBlur();
  if (pip&&e.data?.kind==='panel'&&format===e.data.mode){
    if(!e.data.fits){
      mini.classList.add('slim');
      format='slim';
      host(['scene',scene()]);
      flash('Taille non vérifiée. Le micro reste accessible.',true);
    }
    if(voiceTake)drawPreview();
  }
});

function prepareClose() {
  endTake();
  return !dirty || (discarded && !saveFault) || flushDraft();
}
